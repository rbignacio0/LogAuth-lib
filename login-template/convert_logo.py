from pathlib import Path

from PIL import Image
import numpy as np

template_dir = Path(__file__).resolve().parent
src_path = template_dir.parent / 'docs' / 'specs' / 'img.company-logo.jfif'
assets_dir = template_dir / 'assets'

img = Image.open(src_path)
print(f'Original: {img.size}, {img.mode}')

if img.mode != 'RGB':
    img = img.convert('RGB')

assets_dir.mkdir(parents=True, exist_ok=True)

# Derive the foreground bounds from the blue shield instead of a fixed polygon.
pixels = np.asarray(img).astype(np.int16)
r = pixels[:, :, 0]
g = pixels[:, :, 1]
b = pixels[:, :, 2]
blue_pixels = (b > r + 25) & (b > g + 12) & (b > 90)
foreground_y, foreground_x = np.where(blue_pixels)
if foreground_x.size == 0:
    raise RuntimeError('Could not locate the blue logo foreground')

padding = 48
left = max(0, int(foreground_x.min()) - padding)
top = max(0, int(foreground_y.min()) - padding)
right = min(img.width, int(foreground_x.max()) + 1 + padding)
bottom = min(img.height, int(foreground_y.max()) + 1 + padding)

channel_range = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)
light_neutral_pixels = (channel_range < 28) & ((r.astype(np.int16) + g.astype(np.int16) + b.astype(np.int16)) > 700)
foreground_bounds = np.zeros((img.height, img.width), dtype=bool)
foreground_bounds[top:bottom, left:right] = True
logo_pixels = foreground_bounds & (blue_pixels | light_neutral_pixels)
alpha_mask = Image.fromarray(logo_pixels.astype(np.uint8) * 255, 'L')
transparent_img = img.convert('RGBA')
transparent_img.putalpha(alpha_mask)
transparent_img = transparent_img.crop((left, top, right, bottom))
print(f'Source foreground bounds: ({left}, {top}, {right}, {bottom})')

# 1. Create login logo (PNG) - resize to 200x200 maintaining aspect ratio
logo_size = (200, 200)
logo_img = transparent_img.copy()
logo_img.thumbnail(logo_size, Image.Resampling.LANCZOS)

# Create a square canvas with transparency
logo_canvas = Image.new('RGBA', logo_size, (0, 0, 0, 0))
paste_x = (logo_size[0] - logo_img.width) // 2
paste_y = (logo_size[1] - logo_img.height) // 2
logo_canvas.paste(logo_img, (paste_x, paste_y))
logo_canvas.save(assets_dir / 'company-logo.png', 'PNG')
print(f'Created company-logo.png: {logo_canvas.size}')

# 2. Create favicon.ico with multiple sizes
favicon_sizes = [(16, 16), (32, 32), (48, 48), (64, 64)]
favicon_images = []
for size in favicon_sizes:
    fav = transparent_img.copy()
    fav.thumbnail(size, Image.Resampling.LANCZOS)
    fav_canvas = Image.new('RGBA', size, (0, 0, 0, 0))
    paste_x = (size[0] - fav.width) // 2
    paste_y = (size[1] - fav.height) // 2
    fav_canvas.paste(fav, (paste_x, paste_y))
    favicon_images.append(fav_canvas)

# Save as ICO
favicon_path = assets_dir / 'favicon.ico'
favicon_images[0].save(favicon_path, format='ICO', sizes=[(im.width, im.height) for im in favicon_images], append_images=favicon_images[1:])
print(f'Created favicon.ico with sizes: {[im.size for im in favicon_images]}')

# 3. Also create a 32x32 PNG for favicon.png (modern browsers)
favicon_32 = favicon_images[1]  # 32x32
favicon_32.save(assets_dir / 'favicon.png', 'PNG')
print('Created favicon.png (32x32)')

# 4. Create a 180x180 apple-touch-icon
apple_icon = transparent_img.copy()
apple_icon.thumbnail((180, 180), Image.Resampling.LANCZOS)
apple_canvas = Image.new('RGBA', (180, 180), (0, 0, 0, 0))
paste_x = (180 - apple_icon.width) // 2
paste_y = (180 - apple_icon.height) // 2
apple_canvas.paste(apple_icon, (paste_x, paste_y))
apple_canvas.save(assets_dir / 'apple-touch-icon.png', 'PNG')
print('Created apple-touch-icon.png (180x180)')

print('Done!')