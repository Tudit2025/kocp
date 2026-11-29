"""Assemble Unity-rendered validation frames; contains no animation or rig solver."""
from pathlib import Path
import json
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent
report = json.loads((ROOT / "TacticalFixesValidation.json").read_text(encoding="utf-8-sig"))
labels = ["错步抵肩准备", "窄脚道步行", "面向目标横移", "跑步腾空", "射击后坐力", "方向性受击", "半跪静息", "换弹",
          "后退步行", "突然反向", "跑动转向", "半跪起步 / 蹲行"]
font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 23)
small = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
sources = ROOT / ".review-work" / "frames"


def sheet(indices):
    canvas = Image.new("RGB", (1440, 90 + ((len(report["clips"]) + 3) // 4) * 515), "#152028")
    draw = ImageDraw.Draw(canvas)
    draw.text((24, 15), "程序化战术动画 · Unity 实际骨骼与武器", font=font, fill="#e6eee8")
    draw.text((24, 51), "按实测骨长预测抬脚：支撑脚及时释放、离地后随身体收脚、连续落地与转向", font=small, fill="#afc1b6")
    for n, (clip, label, index) in enumerate(zip(report["clips"], labels, indices)):
        x, y = (n % 4) * 360, 90 + (n // 4) * 515
        with Image.open(sources / clip / f"{index:03}.png") as sample:
            canvas.paste(sample, (x, y))
        draw.text((x + 18, y + 483), label, font=font, fill="#e6eee8")
    return canvas


sheet([0, 19, 10, 15, 6, 6, 10, 17, 19, 18, 22, 15]).save(ROOT / "TacticalFixesReview.png")
frames = []
for i in range(report["frames"]):
    frame = sheet([i] * len(report["clips"]))
    frame = frame.resize((1080, round(frame.height * .75)), Image.Resampling.LANCZOS)
    frames.append(frame.quantize(colors=192))
frames[0].save(ROOT / "TacticalFixesReview.gif", save_all=True, append_images=frames[1:],
               duration=round(1000 / report["fps"]), loop=0, optimize=False, disposal=2)
print("Wrote TacticalFixesReview.png and TacticalFixesReview.gif")

hand_sheet = Image.new("RGB", (1080, 355), "#152028")
draw = ImageDraw.Draw(hand_sheet)
for index, (curl, label) in enumerate([(0, "张开 · 0"), (55, "半握 · 0.55"), (100, "最大握曲 · 1")]):
    with Image.open(ROOT / ".review-work" / f"HandCurl{curl}.png") as sample:
        hand_sheet.paste(sample, (index * 360, 55))
    draw.text((index * 360 + 18, 15), label, font=font, fill="#e6eee8")
hand_sheet.save(ROOT / "HandCurlReview.png")

if "footBalanceComparisonFrame" in report:
    comparison = Image.new("RGB", (720, 550), "#152028")
    draw = ImageDraw.Draw(comparison)
    index = report["footBalanceComparisonFrame"]
    for x, clip, label in [(0, "BalanceBefore", "脚位反馈关闭"), (360, "Strafe", "脚位反馈开启")]:
        with Image.open(sources / clip / f"{index:03}.png") as sample:
            comparison.paste(sample, (x, 70))
        draw.text((x + 18, 12), label, font=font, fill="#e6eee8")
    draw.text((18, 43), f"同一横移动作 / 躯干侧倾变化 {report['maximumFootBalanceDifferenceDegrees']:.1f}°", font=small, fill="#afc1b6")
    comparison.save(ROOT / "FootBalanceComparison.png")

if "peakWeaponRecoilMeters" in report:
    recoil_frames = []
    for index in range(report["frames"]):
        comparison = Image.new("RGB", (720, 550), "#152028")
        draw = ImageDraw.Draw(comparison)
        for x, clip, label in [(0, "RecoilBefore", "后坐力 ×1"), (360, "Fire", "后坐力 ×1.5")]:
            with Image.open(sources / clip / f"{index:03}.png") as sample:
                comparison.paste(sample, (x, 70))
            draw.text((x + 18, 12), label, font=font, fill="#e6eee8")
        draw.text((18, 43), "同一射击序列：武器位移、枪口抬升与躯干反应同步增强", font=small, fill="#afc1b6")
        if index == 6:
            comparison.save(ROOT / "RecoilComparison.png")
        recoil_frames.append(comparison.quantize(colors=192))
    recoil_frames[0].save(ROOT / "RecoilComparison.gif", save_all=True, append_images=recoil_frames[1:],
                          duration=round(1000 / report["fps"]), loop=0, optimize=False, disposal=2)

before = ROOT / ".review-work" / "ReadyBeforeLean.png"
if before.exists():
    comparison = Image.new("RGB", (720, 540), "#152028")
    draw = ImageDraw.Draw(comparison)
    for x, path, label in [
        (0, before, "调整前"),
        (360, sources / "Ready" / "000.png", "30° 前倾 · 更低的站姿"),
    ]:
        with Image.open(path) as sample:
            comparison.paste(sample, (x, 60))
        draw.text((x + 18, 17), label, font=font, fill="#e6eee8")
    comparison.save(ROOT / "TacticalLeanComparison.png")
