"""Local chroma extraction, flat palette and consistent HUD outlines."""

import numpy as np
from PIL import Image, ImageColor
from scipy import ndimage


PALETTE = "#16A66A,#087E8B,#2864DC,#FF713D,#FFD447,#173E43,#FFFFFF"


def finish_icon(image, width=512, height=256, padding=24, stroke=2,
                key_color="#FF00FF", key_tolerance=55, key_softness=45,
                flatten=True, palette=PALETTE):
    if width <= 2 * (padding + stroke) or height <= 2 * (padding + stroke):
        raise ValueError("Canvas must be larger than twice padding + outline width.")
    rgb = np.asarray(image.convert("RGB"), dtype=np.float32)
    key = np.asarray(ImageColor.getrgb(key_color), dtype=np.float32)
    distance = np.linalg.norm(rgb - key, axis=2)
    alpha = np.clip((distance - key_tolerance) / max(1, key_softness), 0, 1)

    # Reject a wrong background rather than exporting a solid rectangular HUD.
    edges = np.concatenate((alpha[0], alpha[-1], alpha[:, 0], alpha[:, -1]))
    if np.mean(edges < 0.1) < 0.90:
        raise ValueError("Background is not the selected key color. Inspect the cached raw image; "
                         "adjust key_color/tolerance or regenerate with a uniform magenta background.")

    labels, count = ndimage.label(alpha > 0.5)
    if count == 0:
        raise ValueError("No foreground detected. Check the key color and raw image.")
    sizes = np.bincount(labels.ravel())
    sizes[0] = 0
    # Keep meaningful disconnected parts, remove isolated single-pixel noise.
    keep = sizes >= max(4, sizes.max() * 0.00015)
    keep[0] = False
    support = ndimage.binary_dilation(keep[labels], iterations=2)
    alpha *= support
    bounds = Image.fromarray(np.uint8(alpha * 255)).getbbox()
    if bounds is None:
        raise ValueError("Foreground became empty after cleaning.")

    # Remove key-color contamination in partially covered edge pixels.
    clean = (rgb - (1 - alpha[..., None]) * key) / np.maximum(alpha[..., None], 0.01)
    clean = np.clip(clean, 0, 255)
    if flatten:
        colors = np.array([ImageColor.getrgb(c.strip()) for c in palette.split(',')],
                          dtype=np.float32)
        if len(colors) < 2 or len(colors) > 32:
            raise ValueError("Palette must contain 2 to 32 comma-separated hex colors.")
        pixels = clean.reshape(-1, 3)
        # A row at a time bounds memory even for large API responses.
        mapped = np.empty_like(pixels)
        for start in range(0, len(pixels), 32768):
            chunk = pixels[start:start + 32768]
            nearest = np.argmin(np.sum((chunk[:, None] - colors) ** 2, axis=2), axis=1)
            mapped[start:start + len(chunk)] = colors[nearest]
        clean = mapped.reshape(clean.shape)

    rgba = Image.fromarray(np.uint8(np.dstack((clean, alpha * 255)))).crop(bounds)
    # Work at 4x so the final narrow outline has smooth, rounded corners.
    supersample = 4
    usable_w, usable_h = width - 2 * (padding + stroke), height - 2 * (padding + stroke)
    scale = min(usable_w / rgba.width, usable_h / rgba.height)
    target = (max(1, round(rgba.width * scale * supersample)),
              max(1, round(rgba.height * scale * supersample)))
    rgba = rgba.resize(target, Image.Resampling.LANCZOS)
    canvas = Image.new('RGBA', (width * supersample, height * supersample))
    canvas.alpha_composite(rgba, ((canvas.width - rgba.width) // 2,
                                 (canvas.height - rgba.height) // 2))
    if stroke:
        silhouette = np.asarray(canvas.getchannel('A')) > 127
        distance_outside = ndimage.distance_transform_edt(~silhouette)
        border = np.uint8(np.clip(stroke * supersample + 0.5 - distance_outside, 0, 1) * 255)
        outline = Image.new('RGBA', canvas.size, 'white')
        outline.putalpha(Image.fromarray(border))
        outline.alpha_composite(canvas)
        canvas = outline
    canvas = canvas.resize((width, height), Image.Resampling.LANCZOS)
    # Fully transparent pixels carry zero RGB to avoid color bleed in engines.
    result = np.array(canvas)
    result[result[:, :, 3] == 0, :3] = 0
    canvas = Image.fromarray(result)
    preview = Image.new('RGBA', canvas.size, '#163D35')
    preview.alpha_composite(canvas)
    return canvas, preview.convert('RGB')
