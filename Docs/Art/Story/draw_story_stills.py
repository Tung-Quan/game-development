"""Draw the flat Đại Ca story stills used by the intro and the results screens.

Run from the repository root:  python3 Docs/Art/Story/draw_story_stills.py
Writes PNGs into Assets/HelmetHustle/Resources/Story/. Everything is drawn from shapes here (no external art),
so the stills are original team work and need no licence entry. Text stays out of the images; the UI draws it.
"""
import math
import os
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join("Assets", "HelmetHustle", "Resources", "Story")
SS = 2  # supersampling factor for smooth edges

# GDD 1.6 palette (Hustle.uss) plus a few scene colours.
INK = (43, 47, 54)
PAGE = (227, 231, 238)
ORANGE = (242, 140, 40)
ORANGE_DARK = (217, 118, 26)
YELLOW = (242, 194, 48)
GREEN = (63, 174, 90)
RED = (217, 71, 59)
BLUE = (63, 127, 214)
NAVY = (31, 58, 110)
SKIN = (224, 172, 128)
SKIN_DARK = (196, 140, 98)
GOLD = (230, 180, 34)
WALL = (246, 226, 170)
SHADOW = (0, 0, 0, 60)


class Canvas:
    def __init__(self, w, h, bg):
        self.w, self.h = w, h
        self.img = Image.new("RGB", (w * SS, h * SS), bg)
        self.d = ImageDraw.Draw(self.img, "RGBA")

    def _s(self, pts):
        return [(x * SS, y * SS) for x, y in pts]

    def rect(self, x0, y0, x1, y1, fill, r=0, outline=None, width=0):
        box = [x0 * SS, y0 * SS, x1 * SS, y1 * SS]
        if r:
            self.d.rounded_rectangle(box, r * SS, fill=fill, outline=outline, width=width * SS)
        else:
            self.d.rectangle(box, fill=fill, outline=outline, width=width * SS)

    def ellipse(self, cx, cy, rx, ry, fill, outline=None, width=0):
        self.d.ellipse([(cx - rx) * SS, (cy - ry) * SS, (cx + rx) * SS, (cy + ry) * SS], fill=fill, outline=outline, width=width * SS)

    def poly(self, pts, fill, outline=None, width=0):
        self.d.polygon(self._s(pts), fill=fill, outline=outline, width=width * SS if outline else 0)

    def line(self, pts, fill, width):
        self.d.line(self._s(pts), fill=fill, width=width * SS, joint="curve")

    def save(self, name):
        os.makedirs(OUT, exist_ok=True)
        out = self.img.resize((self.w, self.h), Image.LANCZOS).convert("RGB")
        path = os.path.join(OUT, name)
        out.save(path, optimize=True)
        print("wrote", path, out.size)


def dai_ca(c, cx, base, scale=1.0, phone=False, envelope=False):
    """Đại Ca: big round boss in a loud red flower shirt, sunglasses, moustache and a gold chain."""
    s = scale
    # body (shirt)
    c.ellipse(cx, base - 95 * s, 92 * s, 110 * s, RED)
    for i, (dx, dy) in enumerate([(-50, -150), (30, -120), (-20, -70), (55, -60), (-60, -30), (10, -15), (60, -170)]):
        c.ellipse(cx + dx * s, base + dy * s, 11 * s, 11 * s, YELLOW)
        c.ellipse(cx + dx * s, base + dy * s, 4 * s, 4 * s, ORANGE_DARK)
    # open collar + chain
    c.poly([(cx - 30 * s, base - 200 * s), (cx + 30 * s, base - 200 * s), (cx, base - 150 * s)], SKIN)
    c.line([(cx - 34 * s, base - 196 * s), (cx - 12 * s, base - 158 * s), (cx, base - 152 * s), (cx + 12 * s, base - 158 * s), (cx + 34 * s, base - 196 * s)], GOLD, int(7 * s))
    c.ellipse(cx, base - 148 * s, 9 * s, 9 * s, GOLD)
    # head
    hy = base - 255 * s
    c.ellipse(cx, hy, 62 * s, 66 * s, SKIN)
    c.ellipse(cx - 60 * s, hy + 4 * s, 12 * s, 17 * s, SKIN_DARK)
    c.ellipse(cx + 60 * s, hy + 4 * s, 12 * s, 17 * s, SKIN_DARK)
    # slicked hair
    c.d.chord([(cx - 64 * s) * SS, (hy - 72 * s) * SS, (cx + 64 * s) * SS, (hy + 10 * s) * SS], 180, 360, fill=INK)
    c.poly([(cx - 64 * s, hy - 30 * s), (cx - 20 * s, hy - 48 * s), (cx - 50 * s, hy - 10 * s)], INK)
    # sunglasses
    c.rect(cx - 52 * s, hy - 14 * s, cx - 6 * s, hy + 14 * s, INK, r=int(10 * s))
    c.rect(cx + 6 * s, hy - 14 * s, cx + 52 * s, hy + 14 * s, INK, r=int(10 * s))
    c.rect(cx - 8 * s, hy - 8 * s, cx + 8 * s, hy - 2 * s, INK)
    c.line([(cx - 44 * s, hy - 8 * s), (cx - 30 * s, hy - 8 * s)], (255, 255, 255, 140), int(4 * s))
    c.line([(cx + 14 * s, hy - 8 * s), (cx + 28 * s, hy - 8 * s)], (255, 255, 255, 140), int(4 * s))
    # moustache and a stern mouth
    c.poly([(cx - 34 * s, hy + 34 * s), (cx, hy + 24 * s), (cx + 34 * s, hy + 34 * s), (cx + 20 * s, hy + 40 * s), (cx, hy + 34 * s), (cx - 20 * s, hy + 40 * s)], INK)
    c.line([(cx - 14 * s, hy + 50 * s), (cx + 14 * s, hy + 50 * s)], SKIN_DARK, int(4 * s))
    if phone:
        # right arm raised to the ear, holding a phone
        c.line([(cx + 70 * s, base - 160 * s), (cx + 100 * s, base - 230 * s), (cx + 66 * s, hy + 8 * s)], RED, int(34 * s))
        c.ellipse(cx + 66 * s, hy + 12 * s, 18 * s, 18 * s, SKIN)
        c.rect(cx + 50 * s, hy - 30 * s, cx + 72 * s, hy + 22 * s, INK, r=int(5 * s))
    if envelope:
        # left arm forward with a fat cash envelope and the Item List
        c.line([(cx - 70 * s, base - 150 * s), (cx - 130 * s, base - 120 * s)], RED, int(34 * s))
        c.ellipse(cx - 140 * s, base - 120 * s, 18 * s, 18 * s, SKIN)
        c.rect(cx - 200 * s, base - 150 * s, cx - 130 * s, base - 105 * s, (250, 236, 200), r=int(4 * s), outline=INK, width=max(1, int(2 * s)))
        c.poly([(cx - 200 * s, base - 150 * s), (cx - 165 * s, base - 125 * s), (cx - 130 * s, base - 150 * s)], (236, 214, 160), outline=INK, width=max(1, int(2 * s)))
        c.rect(cx - 175 * s, base - 140 * s, cx - 155 * s, base - 128 * s, GREEN)
        # right hand holds the list up
        c.line([(cx + 70 * s, base - 150 * s), (cx + 120 * s, base - 210 * s)], RED, int(34 * s))
        c.ellipse(cx + 124 * s, base - 216 * s, 18 * s, 18 * s, SKIN)
        c.rect(cx + 110 * s, base - 300 * s, cx + 180 * s, base - 215 * s, (255, 255, 255), outline=INK, width=max(1, int(2 * s)))
        for i in range(4):
            y = base - 285 * s + i * 18 * s
            c.rect(cx + 120 * s, y, cx + 130 * s, y + 8 * s, GREEN if i < 3 else PAGE)
            c.line([(cx + 136 * s, y + 4 * s), (cx + 170 * s, y + 4 * s)], INK, max(1, int(3 * s)))


def thief(c, cx, base, shirt, s=1.0, backpack=None, goggles=False, lean=0):
    """A crew member: hoodie, cap, backpack. `backpack` is the bag colour and size factor."""
    if backpack:
        colour, size = backpack
        c.rect(cx - 52 * s * size, base - 175 * s, cx + 10 * s, base - 70 * s, colour, r=int(18 * s))
    # legs
    c.rect(cx - 30 * s, base - 70 * s, cx - 6 * s, base, INK, r=int(6 * s))
    c.rect(cx + 6 * s, base - 70 * s, cx + 30 * s, base, INK, r=int(6 * s))
    # torso
    c.rect(cx - 40 * s + lean, base - 170 * s, cx + 40 * s + lean, base - 62 * s, shirt, r=int(20 * s))
    # head + cap
    hy = base - 205 * s
    c.ellipse(cx + lean, hy, 32 * s, 34 * s, SKIN)
    c.d.chord([(cx - 34 * s + lean) * SS, (hy - 40 * s) * SS, (cx + 34 * s + lean) * SS, (hy + 6 * s) * SS], 180, 360, fill=INK)
    c.rect(cx + lean, hy - 18 * s, cx + 46 * s + lean, hy - 10 * s, INK, r=int(4 * s))
    if goggles:
        c.rect(cx - 26 * s + lean, hy - 10 * s, cx + 26 * s + lean, hy + 6 * s, YELLOW, r=int(6 * s), outline=INK, width=max(1, int(2 * s)))
    else:
        c.ellipse(cx - 11 * s + lean, hy - 2 * s, 4 * s, 5 * s, INK)
        c.ellipse(cx + 11 * s + lean, hy - 2 * s, 4 * s, 5 * s, INK)
    c.line([(cx - 8 * s + lean, hy + 16 * s), (cx + 8 * s + lean, hy + 18 * s)], SKIN_DARK, max(1, int(3 * s)))


def motorbike(c, x, base, body, s=1.0):
    c.ellipse(x - 52 * s, base - 22 * s, 22 * s, 22 * s, INK)
    c.ellipse(x + 52 * s, base - 22 * s, 22 * s, 22 * s, INK)
    c.ellipse(x - 52 * s, base - 22 * s, 9 * s, 9 * s, (150, 150, 150))
    c.ellipse(x + 52 * s, base - 22 * s, 9 * s, 9 * s, (150, 150, 150))
    c.poly([(x - 70 * s, base - 40 * s), (x - 20 * s, base - 72 * s), (x + 40 * s, base - 70 * s), (x + 70 * s, base - 40 * s), (x + 20 * s, base - 30 * s)], body)
    c.rect(x - 40 * s, base - 84 * s, x + 10 * s, base - 70 * s, INK, r=int(6 * s))
    # front shield, headlight and handlebar of a scooter
    c.poly([(x + 30 * s, base - 70 * s), (x + 58 * s, base - 120 * s), (x + 74 * s, base - 116 * s), (x + 66 * s, base - 40 * s)], body)
    c.ellipse(x + 72 * s, base - 104 * s, 7 * s, 9 * s, YELLOW)
    c.line([(x + 44 * s, base - 124 * s), (x + 76 * s, base - 128 * s)], INK, int(6 * s))


def stool(c, x, base, colour, s=1.0):
    c.poly([(x - 26 * s, base - 46 * s), (x + 26 * s, base - 46 * s), (x + 20 * s, base), (x - 20 * s, base)], colour)
    c.rect(x - 30 * s, base - 54 * s, x + 30 * s, base - 44 * s, colour, r=int(4 * s))


def iced_coffee(c, x, base, s=1.0):
    c.poly([(x - 14 * s, base - 50 * s), (x + 14 * s, base - 50 * s), (x + 10 * s, base), (x - 10 * s, base)], (255, 255, 255, 170))
    c.poly([(x - 12 * s, base - 30 * s), (x + 12 * s, base - 30 * s), (x + 10 * s, base - 2 * s), (x - 10 * s, base - 2 * s)], (120, 72, 40))
    c.rect(x - 10 * s, base - 46 * s, x - 2 * s, base - 38 * s, (220, 240, 255))
    c.rect(x + 2 * s, base - 42 * s, x + 10 * s, base - 34 * s, (220, 240, 255))
    c.line([(x + 4 * s, base - 50 * s), (x + 12 * s, base - 70 * s)], RED, int(4 * s))


def cafe():
    """Frame 1: a sidewalk café; Đại Ca takes a customer's call."""
    c = Canvas(960, 540, (255, 214, 150))
    # shophouse wall, shutters and an awning
    c.rect(0, 0, 960, 330, WALL)
    for x in range(40, 960, 230):
        c.rect(x, 60, x + 180, 330, (196, 200, 206))
        for y in range(70, 330, 16):
            c.line([(x, y), (x + 180, y)], (170, 176, 184), 2)
    for i in range(12):
        c.poly([(i * 80, 20), (i * 80 + 80, 20), (i * 80 + 80, 70), (i * 80, 70)], ORANGE if i % 2 == 0 else (255, 255, 255))
    c.poly([(0, 70), (960, 70), (960, 84), (0, 84)], ORANGE_DARK)
    # pavement and kerb
    c.rect(0, 330, 960, 540, (205, 198, 186))
    for x in range(0, 960, 80):
        c.line([(x, 330), (x - 40, 540)], (188, 180, 168), 2)
    c.rect(0, 500, 960, 540, (150, 150, 150))
    # parked motorbike behind
    motorbike(c, 800, 470, BLUE, 1.1)
    # low café table and stools
    c.rect(330, 400, 560, 418, (90, 130, 200), r=4)
    c.rect(360, 418, 372, 480, (70, 100, 160))
    c.rect(518, 418, 530, 480, (70, 100, 160))
    iced_coffee(c, 400, 400)
    iced_coffee(c, 500, 400)
    stool(c, 620, 500, BLUE)
    stool(c, 260, 500, RED)
    # Đại Ca on the stool, phone to ear
    dai_ca(c, 250, 480, 0.82, phone=True)
    # speech burst marks for the ringing phone
    for a in (-30, 0, 30):
        r = math.radians(a)
        x0, y0 = 345 + 40 * math.cos(r), 230 + 40 * math.sin(r)
        x1, y1 = 345 + 70 * math.cos(r), 230 + 70 * math.sin(r)
        c.line([(x0, y0), (x1, y1)], INK, 5)
    c.save("intro_cafe.png")


def crew():
    """Frame 2: Đại Ca hands the crew the Item List and the Cash envelope."""
    c = Canvas(960, 540, (247, 236, 214))
    c.rect(0, 0, 960, 300, WALL)
    for x in range(0, 960, 120):
        c.rect(x + 20, 40, x + 100, 180, (196, 200, 206))
    c.rect(0, 300, 960, 540, (205, 198, 186))
    c.ellipse(300, 505, 150, 18, SHADOW)
    for x in (560, 690, 830):
        c.ellipse(x, 505, 60, 12, SHADOW)
    dai_ca(c, 300, 500, 1.0, envelope=True)
    thief(c, 560, 505, ORANGE, 1.0, backpack=((120, 70, 30), 1.0), lean=4)             # Runner
    thief(c, 690, 505, GREEN, 1.0, backpack=((60, 60, 60), 1.0), goggles=True)       # Technician
    thief(c, 830, 505, BLUE, 1.25, backpack=(NAVY, 1.7))                              # Carrier
    # excited marks above the crew
    for x in (560, 690, 830):
        c.line([(x - 10, 250), (x - 18, 226)], INK, 4)
        c.line([(x + 10, 250), (x + 18, 226)], INK, 4)
    c.save("intro_crew.png")


def portrait():
    """Square Đại Ca portrait for briefing, results and victory boxes."""
    c = Canvas(256, 256, (255, 214, 150))
    c.ellipse(128, 128, 122, 122, ORANGE)
    dai_ca(c, 128, 340, 0.78)
    c.save("daica_portrait.png")


def campus_fallback():
    """Frame 3 fallback (the Editor renders the real campus over it): a parking row in the evening sun."""
    c = Canvas(960, 540, (150, 196, 235))
    c.rect(0, 0, 960, 200, (150, 196, 235))
    c.rect(0, 120, 960, 260, WALL)
    c.rect(0, 120, 960, 140, RED)
    for x in range(30, 960, 90):
        c.rect(x, 160, x + 50, 230, (170, 200, 230))
    c.rect(0, 260, 960, 540, (110, 112, 116))
    c.rect(0, 300, 960, 312, YELLOW)
    colours = [RED, BLUE, (240, 240, 240), INK, (120, 40, 50), (40, 110, 120)]
    for i, x in enumerate(range(80, 960, 150)):
        motorbike(c, x, 440, colours[i % len(colours)], 1.0)
    c.save("intro_campus.png")


if __name__ == "__main__":
    cafe()
    crew()
    portrait()
    if not os.path.exists(os.path.join(OUT, "intro_campus.png")):
        campus_fallback()
