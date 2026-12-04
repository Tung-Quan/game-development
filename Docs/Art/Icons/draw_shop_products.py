"""Draw the two Shop product thumbnails (Lockpick, Wrench) for the Shop product cards.

Run from the repository root:  python Docs/Art/Icons/draw_shop_products.py
Writes 256x256 RGBA PNGs to Assets/HelmetHustle/UI/Products/product_lockpick.png and product_wrench.png.
The project has no 3D tool models, so these are drawn here from flat shapes in the same
low-poly, dark-outline style as draw_icons.py (original team art, no licence entry needed).
Only Pillow is required; shapes are drawn at 4x and downsampled for clean edges.
"""
import math
import os
from PIL import Image, ImageDraw

OUT = os.path.join("Assets", "HelmetHustle", "UI", "Products")
S = 4                      # supersampling factor
SIZE = 256

OUTLINE = (43, 47, 54, 255)        # --ink
STEEL = (178, 190, 206, 255)       # light blue-grey steel
STEEL_DARK = (122, 134, 150, 255)
GRIP = (74, 79, 87, 255)
GRIP_MARK = (190, 196, 204, 255)
SHADOW = (0, 0, 0, 70)
OUT_W = 7                          # outline width at 256 px


def p(x, y):
    return (x * S, y * S)


def capsule(d, a, b, width, fill, outline=OUTLINE, ow=OUT_W):
    """Thick line with round caps, drawn as outline pass then fill pass."""
    for w, c in ((width + 2 * ow, outline), (width, fill)):
        if c is None:
            continue
        d.line([p(*a), p(*b)], fill=c, width=int(w * S))
        r = w * S / 2
        for x, y in (a, b):
            d.ellipse([x * S - r, y * S - r, x * S + r, y * S + r], fill=c)


def rotated_rect(cx, cy, length, width, angle):
    ca, sa = math.cos(angle), math.sin(angle)
    hl, hw = length / 2, width / 2
    pts = []
    for lx, ly in ((-hl, -hw), (hl, -hw), (hl, hw), (-hl, hw)):
        pts.append(p(cx + lx * ca - ly * sa, cy + lx * sa + ly * ca))
    return pts


def shadow(img):
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(layer).ellipse([p(34, 196)[0], p(34, 196)[1], p(222, 222)[0], p(222, 222)[1]], fill=SHADOW)
    return Image.alpha_composite(layer, img)


def lockpick():
    img = Image.new("RGBA", (SIZE * S, SIZE * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Tension wrench: a long flat bar, lower-left to upper-right, bent at both ends.
    capsule(d, (40, 150), (196, 186), 9, STEEL)
    capsule(d, (196, 186), (200, 172), 9, STEEL)
    capsule(d, (40, 150), (36, 162), 9, STEEL)
    # Pick: a gripped handle at lower left and a thin shaft rising to a hooked tip.
    a, b = (58, 190), (112, 150)
    angle = math.atan2(b[1] - a[1], b[0] - a[0])
    capsule(d, (112, 150), (196, 88), 9, STEEL)
    capsule(d, (196, 88), (204, 60), 9, STEEL)
    capsule(d, (204, 60), (216, 66), 9, STEEL)
    handle = rotated_rect((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 82, 30, angle)
    d.polygon(handle, fill=OUTLINE)
    inner = rotated_rect((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 82 - 2 * OUT_W, 30 - 2 * OUT_W, angle)
    d.polygon(inner, fill=GRIP)
    for i in range(4):
        t = .25 + i * .15
        cx, cy = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
        d.polygon(rotated_rect(cx, cy, 3.5, 13, angle), fill=GRIP_MARK)
    return shadow(img).resize((SIZE, SIZE), Image.LANCZOS)


def wrench():
    img = Image.new("RGBA", (SIZE * S, SIZE * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    ring, jaw = (186, 66), (66, 176)
    # Outline pass for every part, then fill pass, so parts merge into one silhouette.
    capsule(d, jaw, ring, 26, None)
    for (cx, cy), r in ((ring, 30), (jaw, 38)):
        R = (r + OUT_W) * S
        d.ellipse([cx * S - R, cy * S - R, cx * S + R, cy * S + R], fill=OUTLINE)
    d.line([p(*jaw), p(*ring)], fill=OUTLINE, width=int((26 + 2 * OUT_W) * S))
    for (cx, cy), r in ((ring, 30), (jaw, 38)):
        R = r * S
        d.ellipse([cx * S - R, cy * S - R, cx * S + R, cy * S + R], fill=STEEL)
    d.line([p(*jaw), p(*ring)], fill=STEEL, width=int(26 * S))
    # Groove along the shaft.
    capsule(d, (92, 152), (160, 90), 5, STEEL_DARK, ow=0)
    # Ring end: hexagonal bolt hole.
    hole = [p(ring[0] + 13 * math.cos(k * math.pi / 3 + math.pi / 6), ring[1] + 13 * math.sin(k * math.pi / 3 + math.pi / 6)) for k in range(6)]
    hole_out = [p(ring[0] + (13 + OUT_W) * math.cos(k * math.pi / 3 + math.pi / 6), ring[1] + (13 + OUT_W) * math.sin(k * math.pi / 3 + math.pi / 6)) for k in range(6)]
    d.polygon(hole_out, fill=OUTLINE)
    d.polygon(hole, fill=(0, 0, 0, 0))
    # Open jaw: a notch cut out of the lower-left end, pointing away from the shaft.
    ang = math.atan2(jaw[1] - ring[1], jaw[0] - ring[0])
    def notch(width, depth):
        ca, sa = math.cos(ang), math.sin(ang)
        base = (jaw[0] - ca * (38 - depth), jaw[1] - sa * (38 - depth))
        pts = []
        for lx, ly in ((0, -width / 2), (60, -width / 2 - 6), (60, width / 2 + 6), (0, width / 2)):
            pts.append(p(base[0] + lx * ca - ly * sa, base[1] + lx * sa + ly * ca))
        return pts
    # The notch outline is clipped to the jaw so it never sticks out past the silhouette.
    edge = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(edge).polygon(notch(24 + 2 * OUT_W, 38 + OUT_W), fill=OUTLINE)
    clip = Image.new("L", img.size, 0)
    R = (38 + OUT_W) * S
    ImageDraw.Draw(clip).ellipse([jaw[0] * S - R, jaw[1] * S - R, jaw[0] * S + R, jaw[1] * S + R], fill=255)
    edge.putalpha(Image.composite(edge.getchannel("A"), clip, clip))
    img.alpha_composite(edge)
    d = ImageDraw.Draw(img)
    d.polygon(notch(24, 38), fill=(0, 0, 0, 0))
    return shadow(img).resize((SIZE, SIZE), Image.LANCZOS)


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, draw in (("product_lockpick", lockpick), ("product_wrench", wrench)):
        path = os.path.join(OUT, name + ".png")
        draw().save(path)
        print("wrote", path)


if __name__ == "__main__":
    main()
