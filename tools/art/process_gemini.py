"""Gemini art -> game textures.
Magenta (#FF00FF) keyed to real alpha (soft edges, magenta spill removed), then every parallax layer made
horizontally seamless with a cross-fade of its two ends (a mirrored blend when the ends differ too much).
Usage: python3 -P tools/art/process_gemini.py   (reads Assets/Art/Gemini/Source, writes Assets/Resources/Side/Textures/*.png, loaded at runtime)"""
import os, sys
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
SRC = os.path.join(ROOT, 'Assets/Art/Gemini/Source'); OUT = os.path.join(ROOT, 'Assets/Resources/Side/Textures')

def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

def key(img):
    a = np.asarray(img.convert('RGB')).astype(np.float32) / 255
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    m = np.minimum(r, b) - g                          # 1 for pure magenta, < 0 for greens, greys, sky blues
    alpha = 1 - smooth(.10, .42, m)
    # specks: open/close the matte a little so JPEG noise in the magenta doesn't leave dots or holes
    A = Image.fromarray((alpha * 255).astype(np.uint8))
    A = A.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))     # remove isolated opaque dots
    A = A.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MinFilter(3))     # fill pinholes
    A = A.filter(ImageFilter.MinFilter(3))                                      # pull the edge in 1 px (fringe lives there)
    A = A.filter(ImageFilter.GaussianBlur(.9))                                  # soft edge
    alpha = np.asarray(A).astype(np.float32) / 255
    # un-mix the magenta background from semi-transparent pixels, then suppress what's left of the spill
    M = np.array([1, 0, 1], np.float32)
    k = np.clip(alpha, .08, 1)[..., None]
    rgb = np.clip((a - (1 - k) * M) / k, 0, 1)
    excess = np.clip(np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1], 0, 1)
    edge = (alpha < .995)
    for ch in (0, 2): rgb[..., ch] = np.where(edge, rgb[..., ch] - excess, rgb[..., ch])
    # colour of fully transparent pixels: bleed the neighbours' colour in, so bilinear filtering never shows magenta
    rgba = np.dstack([rgb, alpha])
    bled = bleed(rgba)
    return bled

def bleed(rgba, steps=24):
    rgb = rgba[..., :3].copy(); a = rgba[..., 3]
    known = a > .5
    acc = rgb * known[..., None]; w = known.astype(np.float32)
    for _ in range(steps):
        if known.all(): break
        sh = [np.roll(acc, s, axis=ax) for ax in (0, 1) for s in (1, -1)]
        sw = [np.roll(w, s, axis=ax) for ax in (0, 1) for s in (1, -1)]
        sa = sum(sh); ws = sum(sw)
        new = (~known) & (ws > 0)
        rgb[new] = sa[new] / ws[new][:, None]
        acc[new] = rgb[new]; w[new] = 1; known = known | new
    return np.dstack([rgb, a])

def seam_error(x):
    l, r = x[:, :3, :3].mean(1), x[:, -3:, :3].mean(1)
    return float(np.abs(l - r).mean())

def seamless(x, frac=.16):
    """Cross-fade the right end over the left end. Output is narrower by the overlap and tiles with no seam."""
    h, w, _ = x.shape; ov = int(w * frac)
    t = smooth(0, 1, np.linspace(0, 1, ov))[None, :, None]
    out = x[:, :w - ov].copy()
    head, tail = x[:, :ov], x[:, w - ov:]
    if x.shape[2] == 4:      # blend premultiplied so a transparent end doesn't darken the other
        pa = lambda y: np.dstack([y[..., :3] * y[..., 3:], y[..., 3:]])
        bl = pa(tail) * (1 - t) + pa(head) * t
        a = bl[..., 3:]; out[:, :ov] = np.dstack([bl[..., :3] / np.clip(a, 1e-4, 1), a])
    else:
        out[:, :ov] = tail * (1 - t) + head * t
    return out

def seam_cut(x, frac=.22, feather=5):
    """Image-quilting join: the right end overlaps the left end, and a minimum-error vertical cut through the
    overlap decides which end shows where (feathered a few pixels), so nothing is half-blended into a ghost."""
    from scipy.ndimage import gaussian_filter
    h, w, ch = x.shape; ov = int(w * frac)
    head, tail = x[:, :ov], x[:, w - ov:]
    pre = (lambda y: y[..., :3] * y[..., 3:]) if ch == 4 else (lambda y: y)
    err = np.abs(pre(head) - pre(tail)).sum(2)
    if ch == 4: err += 2 * np.abs(head[..., 3] - tail[..., 3])
    err = gaussian_filter(err, 1.5)
    margin = int(ov * .15)                        # keep the cut away from the overlap's ends
    err[:, :margin] += 1e3; err[:, ov - margin:] += 1e3
    cost = err.copy(); back = np.zeros((h, ov), np.int32)
    for y in range(1, h):
        prev = cost[y - 1]
        cand = np.stack([np.roll(prev, 1), prev, np.roll(prev, -1)]); cand[0, 0] = cand[2, -1] = np.inf
        k = cand.argmin(0); back[y] = k - 1; cost[y] += cand[k, np.arange(ov)]
    path = np.zeros(h, np.int32); path[-1] = int(cost[-1].argmin())
    for y in range(h - 1, 0, -1): path[y - 1] = path[y] + back[y, path[y]]
    mask = (np.arange(ov)[None, :] >= path[:, None]).astype(np.float32)    # 0: tail (left of the cut), 1: head
    mask = np.clip(gaussian_filter(mask, feather), 0, 1)[..., None]
    out = x[:, :w - ov].copy()
    if ch == 4:
        pa = lambda y: np.dstack([y[..., :3] * y[..., 3:], y[..., 3:]])
        bl = pa(tail) * (1 - mask) + pa(head) * mask
        a = bl[..., 3:]; out[:, :ov] = np.dstack([bl[..., :3] / np.clip(a, 1e-4, 1), a])
    else:
        out[:, :ov] = tail * (1 - mask) + head * mask
    return out, float(err[np.arange(h), path].mean())

def mirrored(x):
    """Fallback: the layer followed by its mirror image tiles perfectly (used when the ends differ a lot)."""
    return np.concatenate([x, x[:, ::-1]], axis=1)

def save(x, name):
    x = np.clip(x, 0, 1)
    mode = 'RGBA' if x.shape[2] == 4 else 'RGB'
    Image.fromarray((x * 255 + .5).astype(np.uint8), mode).save(os.path.join(OUT, name), optimize=True)
    print('wrote', name, x.shape[1], 'x', x.shape[0])

def load(name): return np.asarray(Image.open(os.path.join(SRC, name)).convert('RGB')).astype(np.float32) / 255

os.makedirs(OUT, exist_ok=True)
layers = {
    'Sky': load('layer_sky.jpg'),
    'MagicSky': load('layer_magic_sky.jpg'),
    'Mountains': key(Image.open(os.path.join(SRC, 'layer_mountains_key.jpg'))),
    'Forest': key(Image.open(os.path.join(SRC, 'layer_forest_key.jpg'))),
    'Foreground': key(Image.open(os.path.join(SRC, 'layer_foreground_key.jpg'))),
}
for name, x in layers.items():
    y, cut_err = seam_cut(x, feather={'Sky': 45, 'MagicSky': 35, 'Mountains': 8, 'Forest': 14, 'Foreground': 6}[name])
    if cut_err > .35: y = mirrored(x)              # no good cut exists: mirrored blend instead
    print(f'{name}: ends differ {seam_error(x):.3f}; cut error {cut_err:.3f} -> {"mirror" if cut_err > .35 else "seam cut"}; join now {seam_error(np.concatenate([y[:, -4:], y[:, :4]], 1)):.3f}')
    save(y, f'Layer_{name}.png')
# full-screen backdrops (no tiling)
for name, src in [('Title', 'bg_title.jpg'), ('WorldMap', 'bg_worldmap.jpg')]:
    save(load(src), f'BG_{name}.png')
