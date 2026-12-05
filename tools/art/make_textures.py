# Procedural textures for the 2.5D play line (blocks, ground detail) and the HUD icons. Run: python3 -P tools/art/make_textures.py
import numpy as np, os
from PIL import Image, ImageDraw, ImageFilter, ImageFont
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets/Resources/Side/Textures")
rng = np.random.default_rng(7)
S = 256

def noise(n, scale, octaves=4):
    out = np.zeros((n, n))
    for o in range(octaves):
        f = scale * 2 ** o
        g = rng.random((int(f) + 2, int(f) + 2))
        g[-1, :] = g[0, :]; g[:, -1] = g[:, 0]
        x = np.linspace(0, f, n, endpoint=False)
        xi = x.astype(int); xf = x - xi; xf = xf * xf * (3 - 2 * xf)
        a = g[np.ix_(xi, xi)]; b = g[np.ix_(xi + 1, xi)]; c = g[np.ix_(xi, xi + 1)]; d = g[np.ix_(xi + 1, xi + 1)]
        X, Y = np.meshgrid(xf, xf, indexing="ij")
        out += ((a * (1 - X) + b * X) * (1 - Y) + (c * (1 - X) + d * X) * Y) / 2 ** o
    return out / out.max()

def save(name, arr):
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name + ".png")); print("tex", name)

def col(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float)

def bevel_frame(img, w=18, light=1.25, dark=.65):
    a = img.copy(); n = a.shape[0]
    y, x = np.mgrid[0:n, 0:n]
    d = np.minimum.reduce([x, y, n - 1 - x, n - 1 - y]).astype(float)
    k = np.clip(1 - d / w, 0, 1)
    top_left = (x + y) < n
    shade = np.where(top_left, 1 + (light - 1) * k, 1 - (1 - dark) * k)
    return a * shade[..., None]

def brick():
    base = col("c8643a"); mortar = col("e8c9a0")
    n = noise(S, 6) * .25 + .85
    img = np.ones((S, S, 3)) * base * n[..., None]
    rows = 4; h = S // rows
    y, x = np.mgrid[0:S, 0:S]
    for r in range(rows):
        off = (h if r % 2 else 0)
        yy = y - r * h; inrow = (yy >= 0) & (yy < h)
        xx = (x + off) % (S // 2)
        edge = np.minimum.reduce([yy, h - 1 - yy, xx, S // 2 - 1 - xx]).astype(float)
        m = inrow & (edge < 5)
        img[m] = mortar * (n[m][:, None] * .9)
        k = inrow & (edge >= 5) & (edge < 12)
        hl = (yy < 12) | (xx < 12)
        img[k & hl] *= 1.15; img[k & ~hl] *= .82
        tint = .9 + .2 * rng.random()
        img[inrow & (edge >= 5)] *= tint
    save("Brick", bevel_frame(img, 10, 1.1, .8))

def question(name, face, mark, dark):
    n = noise(S, 5) * .12 + .94
    y, x = np.mgrid[0:S, 0:S]
    g = (1.1 - y / S * .3)
    img = np.ones((S, S, 3)) * col(face) * (n * g)[..., None]
    img = bevel_frame(img, 26, 1.3, .62)
    im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(im)
    for cx, cy in [(30, 30), (S - 30, 30), (30, S - 30), (S - 30, S - 30)]:
        d.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], fill=tuple(col(dark).astype(int)))
        d.ellipse([cx - 6, cy - 8, cx + 4, cy + 1], fill=(255, 245, 200))
    if mark:
        font = ImageFont.truetype(os.path.join(ROOT, "Assets/Fonts/Rubik.ttf"), 170)
        for dx, dy, c in [(8, 10, tuple(col(dark).astype(int))), (0, 0, (255, 255, 255))]:
            d.text((S / 2 + dx, S / 2 + dy - 8), mark, font=font, fill=c, anchor="mm", stroke_width=6, stroke_fill=c)
    im.save(os.path.join(OUT, name + ".png")); print("tex", name)

def used():
    n = noise(S, 5) * .2 + .85
    img = np.ones((S, S, 3)) * col("a0784e") * n[..., None]
    img = bevel_frame(img, 22, 1.15, .7)
    im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(im)
    for cx, cy in [(30, 30), (S - 30, 30), (30, S - 30), (S - 30, S - 30)]:
        d.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], fill=(110, 80, 50))
    im.save(os.path.join(OUT, "Used.png")); print("tex Used")

def crumble():
    n = noise(S, 7) * .35 + .7
    img = np.ones((S, S, 3)) * col("c9a46a") * n[..., None]
    im = Image.fromarray(np.clip(bevel_frame(img, 14, 1.2, .7), 0, 255).astype(np.uint8)); d = ImageDraw.Draw(im)
    for _ in range(7):
        x0, y0 = rng.integers(20, S - 20, 2); pts = [(int(x0), int(y0))]
        for _ in range(5): pts.append((int(pts[-1][0] + rng.integers(-35, 35)), int(pts[-1][1] + rng.integers(-35, 35))))
        d.line(pts, fill=(90, 62, 36), width=5)
    im.save(os.path.join(OUT, "Crumble.png")); print("tex Crumble")

def stone():
    n = noise(S, 4) * .3 + .75
    img = np.ones((S, S, 3)) * col("a8a8b2") * n[..., None]
    y, x = np.mgrid[0:S, 0:S]
    seams = ((y % 128) < 4) | ((((x + (y // 128) * 64) % 128) < 4))
    img[seams] *= .6
    save("Stone", img)

def planks():
    n = noise(S, 3) * .2 + .85
    y, x = np.mgrid[0:S, 0:S]
    grain = (np.sin(y / 3.0 + noise(S, 8) * 6) * .06 + 1)
    img = np.ones((S, S, 3)) * col("b9844e") * (n * grain)[..., None]
    img[(y % 64) < 4] *= .55
    save("Planks", img)

def earth():
    # soil for the ground's front: warm brown with darker strata, pebbles and a few roots
    n = noise(S, 4) * .5 + noise(S, 12, 2) * .5
    y = np.mgrid[0:S, 0:S][0]
    strata = np.sin(y / S * np.pi * 6 + noise(S, 3) * 4) * .06
    base = col("8a5a34"); dark = col("5e3a20")
    img = base[None, None, :] * (.78 + .32 * n + strata)[..., None]
    img = img * .85 + dark * .15
    im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(im)
    for _ in range(70):
        x, yy = rng.integers(0, S, 2); r = int(rng.integers(3, 10)); c = rng.integers(0, 3)
        fill = [(150, 120, 95), (120, 96, 80), (176, 150, 120)][c]
        d.ellipse([x - r, yy - r * .7, x + r, yy + r * .7], fill=fill)
        d.ellipse([x - r * .5, yy - r * .6, x + r * .2, yy - r * .1], fill=tuple(min(255, v + 35) for v in fill))
    for _ in range(6):
        x0, y0 = rng.integers(0, S, 2); pts = [(int(x0), int(y0))]
        for _ in range(6): pts.append((pts[-1][0] + int(rng.integers(-18, 18)), pts[-1][1] + int(rng.integers(6, 22))))
        d.line(pts, fill=(70, 44, 26), width=3)
    im = im.filter(ImageFilter.GaussianBlur(.8))
    tile = np.array(im).astype(float)
    # make it tile: blend with its half-shifted copy near the edges
    sh = np.roll(np.roll(tile, S // 2, 0), S // 2, 1)
    yy, xx = np.mgrid[0:S, 0:S]; w = np.minimum(np.minimum(xx, S - 1 - xx), np.minimum(yy, S - 1 - yy)) / 24.0
    w = np.clip(w, 0, 1)[..., None]
    save("Earth", tile * w + sh * (1 - w))

def moss():
    # thick moss: deep green with lighter clumps and tiny bright tips (the reference's mossy ground)
    n1 = noise(S, 6); n2 = noise(S, 18, 2); n3 = noise(S, 40, 1)
    clumps = np.clip((n1 - .35) * 2.2, 0, 1)
    dark = col("2f6a17"); mid = col("4f9a22"); light = col("8cc63a")
    img = dark * (1 - clumps[..., None]) + mid * clumps[..., None]
    img = img * (.85 + .3 * n2[..., None])
    tips = (n3 > .78)[..., None]
    img = np.where(tips, light * (.9 + .2 * n2[..., None]), img)
    save("Moss", img)

def icon(name, draw, size=256):
    im = Image.new("RGBA", (size * 2, size * 2), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    draw(d, size * 2)
    im = im.resize((size, size), Image.LANCZOS)
    im.save(os.path.join(OUT, name + ".png")); print("tex", name)

def coin_icon(d, s, face=(255, 200, 40), rim=(220, 140, 10), mark=True, shine=True):
    c = s / 2; r = s * .46
    d.ellipse([c - r, c - r + 6, c + r, c + r + 6], fill=(150, 80, 0, 255))
    d.ellipse([c - r, c - r, c + r, c + r], fill=rim + (255,))
    r2 = r * .82
    d.ellipse([c - r2, c - r2, c + r2, c + r2], fill=face + (255,))
    if mark:
        d.rounded_rectangle([c - r * .14, c - r * .5, c + r * .14, c + r * .5], radius=int(r * .1), fill=rim + (255,))
    if shine: d.ellipse([c - r * .62, c - r * .7, c - r * .1, c - r * .35], fill=(255, 250, 210, 200))

def star_points(c, r1, r2, n=5, rot=-90):
    import math
    return [(c[0] + (r1 if i % 2 == 0 else r2) * math.cos(math.radians(rot + i * 180 / n)), c[1] + (r1 if i % 2 == 0 else r2) * math.sin(math.radians(rot + i * 180 / n))) for i in range(2 * n)]

def special_icon(d, s, on=True):
    c = s / 2
    if on:
        coin_icon(d, s, (255, 205, 45), (225, 145, 15), mark=False)
        d.polygon(star_points((c, c + 4), s * .26, s * .11), fill=(205, 120, 5, 255))
        d.polygon(star_points((c, c), s * .26, s * .11), fill=(255, 236, 120, 255))
    else:
        coin_icon(d, s, (120, 124, 132), (90, 94, 102), mark=False, shine=False)
        d.polygon(star_points((c, c), s * .25, s * .105), fill=(100, 104, 112, 255))

def heart_icon(d, s):
    import math
    pts = []
    for i in range(200):
        t = i / 200 * 2 * math.pi
        x = 16 * math.sin(t) ** 3; y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((s / 2 + x * s / 38, s / 2 - y * s / 38 - s * .02))
    d.polygon([(x, y + 8) for x, y in pts], fill=(140, 10, 25, 255))
    d.polygon(pts, fill=(235, 40, 55, 255))
    d.ellipse([s * .26, s * .27, s * .42, s * .4], fill=(255, 160, 165, 220))

def blob():
    y, x = np.mgrid[0:128, 0:128]; r = np.hypot(x - 63.5, y - 63.5) / 64
    a = np.clip(1 - r, 0, 1) ** 1.6 * 150
    img = np.zeros((128, 128, 4)); img[..., 3] = a; img[..., :3] = 20
    Image.fromarray(img.astype(np.uint8)).save(os.path.join(OUT, "Blob.png")); print("tex Blob")

def glow():
    y, x = np.mgrid[0:128, 0:128]; r = np.hypot(x - 63.5, y - 63.5) / 64
    ring = np.exp(-((r - .7) / .12) ** 2) + np.clip(1 - r, 0, 1) ** 3 * .5
    img = np.zeros((128, 128, 4)); img[..., 3] = np.clip(ring, 0, 1) * 255; img[..., 0] = 255; img[..., 1] = 240; img[..., 2] = 170
    Image.fromarray(img.astype(np.uint8)).save(os.path.join(OUT, "Glow.png")); print("tex Glow")

brick(); used(); crumble(); stone(); planks(); earth(); moss()
question("Question", "ffbf1f", "?", "b8670a")
question("GrowBlock", "4fc3f7", "!", "1c6e9e")
question("ShieldBlock", "64e0c8", "+", "1d8a77")
icon("UI_Coin", coin_icon)
icon("UI_Special", lambda d, s: special_icon(d, s, True))
icon("UI_SpecialEmpty", lambda d, s: special_icon(d, s, False))
icon("UI_Heart", heart_icon)
blob(); glow()
