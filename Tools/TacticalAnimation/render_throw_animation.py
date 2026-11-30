"""Contact sheet and GIF from actual Unity bones and projectile simulation."""
from pathlib import Path
import json
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / ".throw-review"
font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 22)
small = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 16)
labels = ["站立投掷", "半跪投掷", "移动投掷", "持枪投掷 · 另一手留枪"]
releases = [json.loads((SOURCE / f"{clip}.json").read_text())["releaseFrame"] for clip in range(4)]
frames = []
for frame in range(48):
    canvas = Image.new("RGB", (840, 948), "#17232b")
    draw = ImageDraw.Draw(canvas)
    draw.text((16, 14), "投掷动作预览 · 真实骨骼与物理弹体", font=font, fill="#ecf1ed")
    for clip, label in enumerate(labels):
        x, y = (clip % 2) * 420, 62 + (clip // 2) * 443
        draw.text((x + 12, y + 6), label, font=small, fill="#a9cfc6")
        if frame == releases[clip]:
            draw.text((x + 340, y + 6), "脱手", font=small, fill="#ffcf70")
        canvas.paste(Image.open(SOURCE / f"{clip}_{frame:03d}.png").convert("RGB"), (x, y + 36))
    frames.append(canvas)
frames[18].save(ROOT / "ThrowAnimationReview.png")
frames[0].save(ROOT / "ThrowAnimationReview.gif", save_all=True, append_images=frames[1:], duration=33, loop=0, optimize=True)
print("Created ThrowAnimationReview.gif / ThrowAnimationReview.png")
