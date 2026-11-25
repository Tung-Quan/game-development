"""Draw the flat HUD icon set used by the UI Toolkit screens.

Run from the repository root:  ~/.venvs/hh/bin/python Docs/Art/Icons/draw_icons.py
Writes one 128x128 PNG per icon into Assets/HelmetHustle/UI/Icons/ and a contact sheet
Docs/Art/Icons/icon-sheet.png for review. Everything is drawn from shapes here (no external
art), so the icons are original team work and need no licence entry.
Requires rsvg-convert (brew install librsvg) and Pillow for the sheet.
"""
import math
import os
import subprocess
from PIL import Image, ImageDraw, ImageFont

OUT = os.path.join("Assets", "HelmetHustle", "UI", "Icons")
SHEET = os.path.join("Docs", "Art", "Icons", "icon-sheet.png")
TMP = os.path.join("Docs", "Art", "Icons", ".svg")

# GDD 1.6 palette (the colour tokens at the top of Hustle.uss).
INK = "#2B2F36"
INK_SOFT = "#5B6068"
MUTED = "#6B7280"
PAGE = "#E3E7EE"
CARD = "#FFFFFF"
LINE_SOFT = "#B8BEC6"
ORANGE = "#F28C28"
ORANGE_DARK = "#D9761A"
YELLOW = "#F2C230"
GREEN = "#3FAE5A"
RED = "#D9473B"
TIER_COMMON = "#B8BEC6"
TIER_UNCOMMON = "#5BB85B"
TIER_RARE = "#3F7FD6"
TIER_EPIC = "#E6B422"
BLUE_SOFT = "#DCE6F2"
SILVER = "#A9B0B8"
BRONZE = "#D08A4E"

W = 7  # outline width at 128 px, per the flat icon style


def svg(body):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">'
            f'<g stroke="{INK}" stroke-width="{W}" stroke-linejoin="round" stroke-linecap="round">'
            f'{body}</g></svg>')


def timer():
    return ('<rect x="52" y="8" width="24" height="14" rx="5" fill="' + INK + '"/>'
            '<rect x="90" y="20" width="16" height="12" rx="5" fill="' + INK + '" transform="rotate(35 98 26)"/>'
            f'<circle cx="64" cy="72" r="44" fill="{CARD}"/>'
            f'<line x1="64" y1="72" x2="64" y2="42" stroke="{ORANGE}" stroke-width="10"/>'
            f'<line x1="64" y1="72" x2="86" y2="80" stroke="{ORANGE}" stroke-width="10"/>'
            f'<circle cx="64" cy="72" r="6" fill="{ORANGE_DARK}" stroke="none"/>')


def helmet():
    return ('<path d="M 22 80 A 42 42 0 0 1 106 80 L 106 88 Q 106 96 98 96 L 30 96 Q 22 96 22 88 Z" fill="' + TIER_RARE + '"/>'
            f'<rect x="30" y="72" width="68" height="10" rx="4" fill="{INK}"/>'
            f'<rect x="56" y="34" width="16" height="20" rx="4" fill="{CARD}"/>')


def raincoat():
    return ('<path d="M 46 52 A 18 18 0 0 1 82 52 Z" fill="' + YELLOW + '"/>'
            f'<circle cx="64" cy="46" r="12" fill="{PAGE}"/>'
            '<path d="M 46 52 L 82 52 L 98 104 Q 64 118 30 104 Z" fill="' + YELLOW + '"/>'
            f'<line x1="64" y1="56" x2="64" y2="100" stroke-width="5"/>')


def mirror():
    pts = []
    for i in range(8):
        a = math.pi / 8 + i * math.pi / 4
        pts.append(f"{64 + 44 * math.cos(a):.1f},{64 + 44 * math.sin(a):.1f}")
    inner = []
    for i in range(8):
        a = math.pi / 8 + i * math.pi / 4
        inner.append(f"{64 + 30 * math.cos(a):.1f},{64 + 30 * math.sin(a):.1f}")
    return (f'<polygon points="{" ".join(pts)}" fill="{TIER_COMMON}"/>'
            f'<polygon points="{" ".join(inner)}" fill="{BLUE_SOFT}" stroke="none"/>'
            f'<line x1="50" y1="78" x2="72" y2="50" stroke="{CARD}" stroke-width="8"/>')


def cash():
    return (f'<rect x="16" y="42" width="96" height="48" rx="8" fill="{GREEN}"/>'
            f'<circle cx="64" cy="66" r="16" fill="{PAGE}"/>'
            f'<line x1="32" y1="54" x2="44" y2="54" stroke="{CARD}" stroke-width="6"/>'
            f'<line x1="84" y1="78" x2="96" y2="78" stroke="{CARD}" stroke-width="6"/>')


def lockpick():
    return (f'<rect x="18" y="88" width="34" height="20" rx="8" fill="{ORANGE}" transform="rotate(-45 35 98)"/>'
            f'<line x1="44" y1="84" x2="88" y2="40" stroke="{LINE_SOFT}" stroke-width="10"/>'
            f'<line x1="44" y1="84" x2="88" y2="40" stroke-width="6"/>'
            '<path d="M 88 40 L 100 34 L 104 44" fill="none"/>')


def wrench():
    return ('<path d="M 26 46 A 27 27 0 1 1 62 18" fill="none" stroke-width="18"/>'
            '<path d="M 26 46 A 27 27 0 1 1 62 18" fill="none" stroke="' + LINE_SOFT + '" stroke-width="8"/>'
            f'<line x1="56" y1="56" x2="102" y2="102" stroke-width="22"/>'
            f'<line x1="56" y1="56" x2="102" y2="102" stroke="{LINE_SOFT}" stroke-width="12"/>')


def stamina():
    return (f'<polygon points="72,14 36,70 58,70 50,114 94,54 70,54 88,14" fill="{YELLOW}"/>')


def backpack():
    return (f'<rect x="34" y="40" width="60" height="72" rx="14" fill="{TIER_RARE}"/>'
            f'<rect x="46" y="30" width="36" height="18" rx="7" fill="{TIER_RARE}"/>'
            f'<rect x="46" y="66" width="36" height="26" rx="7" fill="{BLUE_SOFT}"/>'
            f'<line x1="48" y1="52" x2="80" y2="52" stroke-width="5"/>')


def carried():
    return ('<path d="M 52 44 Q 64 24 76 44 Z" fill="' + YELLOW + '"/>'
            f'<circle cx="64" cy="82" r="34" fill="{YELLOW}"/>'
            '<path d="M 44 66 Q 64 78 84 66" fill="none" stroke-width="5"/>')


def secured():
    return ('<path d="M 64 14 L 106 32 L 106 62 C 106 90 86 108 64 116 C 42 108 22 90 22 62 L 22 32 Z" fill="' + GREEN + '"/>'
            f'<polyline points="44,64 58,80 88,46" fill="none" stroke="{CARD}" stroke-width="12"/>')


def deposit():
    return (f'<rect x="26" y="52" width="76" height="58" rx="8" fill="{ORANGE}"/>'
            f'<line x1="26" y1="70" x2="102" y2="70" stroke-width="5"/>'
            f'<line x1="64" y1="14" x2="64" y2="44" stroke="{GREEN}" stroke-width="12"/>'
            f'<polygon points="48,38 64,56 80,38" fill="{GREEN}"/>')


def shop():
    return ('<path d="M 22 40 L 106 40 L 100 22 L 28 22 Z" fill="' + ORANGE + '"/>'
            '<path d="M 22 40 Q 32 54 42 40 Q 52 54 64 40 Q 76 54 86 40 Q 96 54 106 40" fill="none"/>'
            f'<rect x="30" y="54" width="68" height="56" fill="{CARD}"/>'
            f'<rect x="52" y="76" width="24" height="34" fill="{TIER_RARE}"/>')


def protected():
    return ('<path d="M 24 62 A 40 40 0 0 1 104 62 Z" fill="' + GREEN + '"/>'
            f'<line x1="64" y1="62" x2="64" y2="98"/>'
            '<path d="M 64 98 Q 64 110 54 106" fill="none"/>'
            f'<line x1="44" y1="62" x2="44" y2="36" stroke-width="5"/>'
            f'<line x1="84" y1="62" x2="84" y2="36" stroke-width="5"/>')


def check():
    return (f'<circle cx="64" cy="64" r="44" fill="{GREEN}"/>'
            f'<polyline points="42,66 58,82 90,44" fill="none" stroke="{CARD}" stroke-width="14"/>')


def sunny():
    rays = []
    for i in range(8):
        a = i * math.pi / 4
        x0, y0 = 64 + 38 * math.cos(a), 64 + 38 * math.sin(a)
        x1, y1 = 64 + 50 * math.cos(a), 64 + 50 * math.sin(a)
        rays.append(f'<line x1="{x0:.0f}" y1="{y0:.0f}" x2="{x1:.0f}" y2="{y1:.0f}" stroke="{YELLOW}" stroke-width="10"/>')
    return (f'<circle cx="64" cy="64" r="26" fill="{YELLOW}"/>' + "".join(rays))


def rainy():
    return ('<path d="M 36 78 A 20 20 0 0 1 40 40 A 26 26 0 0 1 92 44 A 18 18 0 0 1 96 78 Z" fill="' + LINE_SOFT + '"/>'
            f'<line x1="44" y1="90" x2="38" y2="106" stroke="{TIER_RARE}" stroke-width="8"/>'
            f'<line x1="66" y1="90" x2="60" y2="106" stroke="{TIER_RARE}" stroke-width="8"/>'
            f'<line x1="88" y1="90" x2="82" y2="106" stroke="{TIER_RARE}" stroke-width="8"/>')


def runner():
    return (f'<circle cx="80" cy="28" r="12" fill="{ORANGE}"/>'
            f'<polyline points="66,46 58,72 34,90" fill="none" stroke="{ORANGE}" stroke-width="12"/>'
            f'<polyline points="58,72 80,88 96,106" fill="none" stroke="{ORANGE}" stroke-width="12"/>'
            f'<polyline points="66,46 92,60 104,50" fill="none" stroke="{ORANGE}" stroke-width="12"/>'
            f'<polyline points="66,46 44,58 30,48" fill="none" stroke="{ORANGE}" stroke-width="12"/>')


def technician():
    teeth = "".join(
        f'<rect x="58" y="18" width="12" height="14" rx="3" fill="{LINE_SOFT}" transform="rotate({i * 45} 64 64)"/>'
        for i in range(8))
    return (teeth + f'<circle cx="64" cy="64" r="30" fill="{LINE_SOFT}"/>'
            f'<circle cx="64" cy="64" r="12" fill="{PAGE}"/>')


def carrier():
    return (f'<rect x="44" y="10" width="40" height="30" rx="6" fill="{TIER_EPIC}"/>'
            f'<circle cx="64" cy="52" r="11" fill="{GREEN}"/>'
            f'<line x1="64" y1="64" x2="64" y2="96" stroke="{GREEN}" stroke-width="12"/>'
            f'<polyline points="64,74 46,88 46,104" fill="none" stroke="{GREEN}" stroke-width="11"/>'
            f'<polyline points="64,74 82,88 82,104" fill="none" stroke="{GREEN}" stroke-width="11"/>')


def ready():
    return ('<path d="M 74 40 L 74 24 Q 74 14 82 14 Q 88 14 88 24 L 88 44 L 104 52 Q 112 56 110 66 L 104 96 Q 102 108 90 108 L 52 108 Q 40 108 40 96 L 40 62 Q 40 52 50 52 L 66 52 Q 74 52 74 40 Z" fill="' + GREEN + '"/>')


def podium():
    return (f'<rect x="12" y="64" width="30" height="46" fill="{SILVER}"/>'
            f'<rect x="49" y="38" width="30" height="72" fill="{TIER_EPIC}"/>'
            f'<rect x="86" y="76" width="30" height="34" fill="{BRONZE}"/>')


def alarm():
    return ('<path d="M 36 80 A 28 28 0 0 1 92 80 Z" fill="' + RED + '"/>'
            f'<rect x="28" y="80" width="72" height="14" rx="5" fill="{INK_SOFT}"/>'
            f'<line x1="64" y1="10" x2="64" y2="30" stroke="{RED}" stroke-width="9"/>'
            f'<line x1="24" y1="24" x2="38" y2="40" stroke="{RED}" stroke-width="9"/>'
            f'<line x1="104" y1="24" x2="90" y2="40" stroke="{RED}" stroke-width="9"/>')


def warning():
    return ('<path d="M 64 18 L 114 104 L 14 104 Z" fill="' + YELLOW + '"/>'
            f'<line x1="64" y1="48" x2="64" y2="76" stroke-width="12"/>'
            f'<circle cx="64" cy="92" r="6" fill="{INK}" stroke="none"/>')


ICONS = {
    "timer": timer, "helmet": helmet, "raincoat": raincoat, "mirror": mirror,
    "cash": cash, "lockpick": lockpick, "wrench": wrench, "stamina": stamina,
    "backpack": backpack, "carried": carried, "secured": secured, "deposit": deposit,
    "shop": shop, "protected": protected, "check": check, "sunny": sunny,
    "rainy": rainy, "runner": runner, "technician": technician, "carrier": carrier,
    "ready": ready, "podium": podium, "alarm": alarm, "warning": warning,
}


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(TMP, exist_ok=True)
    for name, draw in ICONS.items():
        svg_path = os.path.join(TMP, name + ".svg")
        png_path = os.path.join(OUT, name + ".png")
        with open(svg_path, "w") as f:
            f.write(svg(draw()))
        subprocess.run(["rsvg-convert", "-w", "128", "-h", "128", svg_path, "-o", png_path], check=True)
        print("wrote", png_path)

    # Contact sheet: each row shows the icon at 128 and 24 px on the HUD panel colour and on dark.
    light, dark = (242, 244, 247), (43, 47, 54)
    row_h, name_w, cell = 148, 150, 140
    sheet = Image.new("RGB", (name_w + cell * 2 + 70 * 2, row_h * len(ICONS) + 60), (255, 255, 255))
    d = ImageDraw.Draw(sheet)
    font = ImageFont.load_default()
    head = ["name", "128 light", "24 light", "128 dark", "24 dark"]
    xs = [0, name_w, name_w + cell, name_w + cell + 70, name_w + cell * 2 + 70]
    for x, t in zip(xs, head):
        d.text((x + 14, 24), t, fill=(90, 96, 104), font=font)
    for r, name in enumerate(ICONS):
        y = 60 + r * row_h
        d.rectangle([name_w, y, name_w + cell + 70, y + row_h - 8], fill=light)
        d.rectangle([name_w + cell + 70, y, name_w + cell * 2 + 140, y + row_h - 8], fill=dark)
        d.text((14, y + 60), name, fill=(43, 47, 54), font=font)
        im = Image.open(os.path.join(OUT, name + ".png"))
        sheet.paste(im, (name_w + 6, y + 6), im)
        sheet.paste(im.resize((24, 24), Image.LANCZOS), (name_w + cell + 23, y + 62), im.resize((24, 24), Image.LANCZOS))
        sheet.paste(im, (name_w + cell + 76, y + 6), im)
        sheet.paste(im.resize((24, 24), Image.LANCZOS), (name_w + cell * 2 + 93, y + 62), im.resize((24, 24), Image.LANCZOS))
    sheet.save(SHEET)
    print("wrote", SHEET, sheet.size)


if __name__ == "__main__":
    main()
