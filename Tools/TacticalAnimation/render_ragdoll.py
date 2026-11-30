"""Assemble actual Unity physics captures; never synthesizes character poses."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / ".ragdoll-review"
FONT = "C:/Windows/Fonts/msyh.ttc"
title = ImageFont.truetype(FONT, 22)
small = ImageFont.truetype(FONT, 16)
frames = []
labels = ["站立失能", "半跪失能", "奔跑失能"]
for index in range(60):
    canvas = Image.new("RGB", (1170, 440), "#17232b")
    draw = ImageDraw.Draw(canvas)
    draw.text((14, 10), "Ragdoll · 当前姿势接管 → 重力倒地", font=title, fill="#e6efed")
    for mode, label in enumerate(labels):
        panel = Image.open(SOURCE / f"{mode}_{index:03d}.png").convert("RGB")
        panel = panel.resize((390, 345), Image.Resampling.LANCZOS)
        canvas.paste(panel, (mode * 390, 78))
        draw.text((mode * 390 + 14, 48), label, font=small, fill="#a4ceca")
    frames.append(canvas)
frames[24].save(ROOT / "RagdollReview.png")
frames[0].save(ROOT / "RagdollReview.gif", save_all=True, append_images=frames[1:],
               duration=83, loop=0, optimize=True)
print("Created RagdollReview.png / RagdollReview.gif")
