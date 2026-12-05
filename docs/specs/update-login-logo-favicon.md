# Update Login Logo & Favicon from JFIF Source

## Purpose

Replace the existing SVG-based company logo and favicon with assets derived from the provided JFIF image (`docs/specs/img.company-logo.jfif`).

## Source Image

- **Path**: `docs/specs/img.company-logo.jfif` (resolved relative to the repository)
- **Dimensions**: 1024 × 1024 px
- **Format**: JPEG (JFIF)
- **Mode**: RGB

## Generated Assets

| File                                         | Format | Dimensions        | Purpose                         |
| -------------------------------------------- | ------ | ----------------- | ------------------------------- |
| `login-template/assets/company-logo.png`     | PNG    | 200 × 200         | Login page header logo          |
| `login-template/assets/favicon.ico`          | ICO    | 16, 32, 48, 64 px | Legacy browser favicon          |
| `login-template/assets/favicon.png`          | PNG    | 32 × 32           | Modern browser favicon fallback |
| `login-template/assets/apple-touch-icon.png` | PNG    | 180 × 180         | iOS home screen icon            |

All PNG images use the blue shield-with-key logo with a transparent image background. The ICO uses transparency for legacy browser favicon sizes.

## Conversion Script

- **Path**: `login-template/convert_logo.py`
- **Tool**: Python Pillow (PIL)
- **Process**:
  1. Opens source JFIF, converts to RGB
  2. Generates PNG logo with transparent canvas (centered)
  3. Generates multi-size ICO favicon
  4. Generates 32×32 PNG favicon fallback
  5. Generates 180×180 apple-touch-icon PNG

## HTML Changes (`login-template/index.html`)

### Favicon (replaced line 8)

**Before:**

```html
<link rel="icon" href="assets/company-logo.svg" type="image/svg+xml" />
```

**After:**

```html
<link rel="icon" href="assets/favicon.ico" sizes="any" />
<link rel="icon" href="assets/favicon.png" sizes="32x32" type="image/png" />
<link rel="apple-touch-icon" href="assets/apple-touch-icon.png" />
```

### Logo (replaced line 15)

**Before:**

```html
<img
  src="assets/company-logo.svg"
  alt="LogAuth logo"
  class="company-logo"
  onerror="this.style.display='none'"
/>
```

**After:**

```html
<img
  src="assets/company-logo.png"
  alt="LogAuth logo"
  class="company-logo"
  onerror="this.style.display='none'"
/>
```

## Edge Cases

- If `company-logo.png` fails to load, `onerror` hides the logo (existing behavior preserved).
- Favicon `.ico` ensures compatibility with older browsers; PNG + apple-touch-icon cover modern platforms.
- Transparent PNG and ICO backgrounds maintain design consistency across light/dark themes.
- The conversion script derives foreground bounds from the JFIF shield, removes the backdrop, and crops to the foreground before resizing so left/right edges are not clipped.
- Original `company-logo.svg` is kept as an unused fallback asset.

## File Map

```
docs/specs/
├── img.company-logo.jfif        ← source image
└── update-login-logo-favicon.md ← this spec

login-template/
├── assets/
│   ├── company-logo.png         ← NEW (login logo)
│   ├── favicon.ico              ← NEW (legacy favicon)
│   ├── favicon.png              ← NEW (modern favicon)
│   ├── apple-touch-icon.png     ← NEW (iOS icon)
│   ├── company-logo.svg         ← KEEP (unused fallback)
│   ├── google-icon.svg
│   └── facebook-icon.svg
├── convert_logo.py              ← NEW (conversion script)
└── index.html                   ← MODIFY (favicon + logo references)
```

## Verification

- Conversion script ran successfully, producing all four output files.
- `index.html` updated to reference new assets.
- Images verified readable with correct formats.
