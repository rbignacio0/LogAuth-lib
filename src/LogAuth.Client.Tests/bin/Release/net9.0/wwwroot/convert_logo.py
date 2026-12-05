from pathlib import Path

from PIL import Image

template_dir = Path(__file__).resolve().parent
src_path = template_dir.parent / 'docs' / 'specs' / 'img.company-logo.jfif'
assets_dir = template_dir / 'assets'

img = Image.open(src_path)
print(f'Original: {img.size}, {img.mode}')

if img.mode != 'RGB':
    img = img.convert('RGB')

assets_dir.mkdir(parents=True, exist_ok=True)

# 1. Create login logo (PNG) - resize to 200x200 maintaining aspect ratio
logo_size = (200, 200)
logo_img = img.copy()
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
    fav = img.copy()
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
apple_icon = img.copy()
apple_icon.thumbnail((180, 180), Image.Resampling.LANCZOS)
apple_canvas = Image.new('RGBA', (180, 180), (0, 0, 0, 0))
paste_x = (180 - apple_icon.width) // 2
paste_y = (180 - apple_icon.height) // 2
apple_canvas.paste(apple_icon, (paste_x, paste_y))
apple_canvas.save(assets_dir / 'apple-touch-icon.png', 'PNG')
print('Created apple-touch-icon.png (180x180)')

print('Done!')