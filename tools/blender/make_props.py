# Builds the static props (no rig), one FBX each in Assets/Art/Chars/: MagicFlower, SpecialCoin, Coin, BigStar.
# Usage: ~/work/_tools/blender/blender -b --factory-startup --python-exit-code 1 -P tools/blender/make_props.py [-- norender]
# Each object is named as its file, origin at the centre of its bounding box, front faces -Y.
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(__file__))
import importlib, toylib; importlib.reload(toylib)
from toylib import *

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
TAU = 2 * math.pi


def lathe(name, profile, mats, seg=48, mat_idx=None):
    """Surface of revolution around the Y axis. profile: list of (r, y) from front pole to back pole.
    mat_idx(i) -> material index for the band between profile points i and i+1."""
    bm = bmesh.new(); rings = []
    for r, y in profile:
        if r < 1e-6: rings.append(bm.verts.new((0, y, 0)))
        else: rings.append([bm.verts.new((r * math.cos(TAU * k / seg), y, r * math.sin(TAU * k / seg))) for k in range(seg)])
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        mi = mat_idx(i) if mat_idx else 0
        for k in range(seg):
            k2 = (k + 1) % seg
            if isinstance(a, list) and isinstance(b, list): f = bm.faces.new((a[k], b[k], b[k2], a[k2]))
            elif isinstance(a, list): f = bm.faces.new((a[k], b, a[k2]))
            else: f = bm.faces.new((a, b[k], b[k2]))
            f.material_index = mi
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return new_obj(name, bm, mats)


def star_slab(name, r_out, r_in, depth, mats, y0, sign, puff=0.0, rings=3, walls=True):
    """Extruded 5-point star in the XZ plane, front face at y0 bulging towards sign*Y (pillowy if puff>0)."""
    bm = bmesh.new()
    outline = []
    for i in range(10):
        a = math.pi / 2 + i * math.pi / 5
        r = r_out if i % 2 == 0 else r_in
        outline.append((r * math.cos(a), r * math.sin(a)))
    # subdivide outline edges for smoother puff
    pts = []
    for i in range(10):
        a, b = outline[i], outline[(i + 1) % 10]
        for t in (0, .5):
            pts.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    N = len(pts)
    layers = []
    for j in range(rings, 0, -1):
        s = j / rings
        h = depth + puff * (1 - s ** 2) ** .5 if puff else depth
        layers.append([bm.verts.new((x * s, y0 + sign * h, z * s)) for x, z in pts])
    c = bm.verts.new((0, y0 + sign * (depth + puff), 0))
    for A, B in zip(layers, layers[1:]):
        for k in range(N): bm.faces.new((A[k], A[(k + 1) % N], B[(k + 1) % N], B[k]))
    for k in range(N): bm.faces.new((layers[-1][k], layers[-1][(k + 1) % N], c))
    if walls:
        back = [bm.verts.new((x, y0 - sign * .002, z)) for x, z in pts]
        o = layers[0]
        for k in range(N): bm.faces.new((back[k], back[(k + 1) % N], o[(k + 1) % N], o[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return new_obj(name, bm, mats)


def center_origin(o):
    vs = [o.matrix_world @ v.co for v in o.data.vertices]
    mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    c = (mn + mx) / 2
    o.data.transform(Matrix.Translation(-c)); o.location = (0, 0, 0)
    print('PROP %-12s dims=(%.3f %.3f %.3f) tris=%d mats=%s' % (o.name, *(mx - mn), tris(o), [m.name for m in o.data.materials]))
    return mx - mn


def done(o, fname, size):
    dims = center_origin(o)
    if 'norender' not in ARGS:
        cam, _ = setup_render(512)
        o.location = (0, 0, .55)
        shoot(cam, os.path.join(PREV_DIR, fname.lower() + '.png'), (0, 0, .55), max(dims) * 3.0, az=-25, el=10)
        o.location = (0, 0, 0)
        cleanup_render()
    export_fbx(os.path.join(OUT_DIR, fname + '.fbx'), [o], anim=False)


# ------------------------------------------------------------------------------------------------------- MagicFlower
def magic_flower():
    reset()
    M_STEM = mat('Stem', '3fbf55', rough=.4, coat=.3)
    M_LEAF = mat('Leaf', '4fd65e', rough=.4, coat=.3)
    M_P1 = mat('PetalMagenta', 'ff3fb4', rough=.3, coat=.5, emit=.6)
    M_P2 = mat('PetalViolet', 'b05cff', rough=.3, coat=.5, emit=.6)
    M_P3 = mat('PetalTurquoise', '2ee6d6', rough=.3, coat=.5, emit=.6)
    M_C = mat('FlowerCenter', 'ffd93b', rough=.3, coat=.4, emit=.8)
    M_D = mat('Dark', '3a2410', rough=.3)
    M_HI = mat('Highlight', 'ffffff', rough=.2, coat=0, emit=1.5)
    M_BL = mat('Blush', 'ff8c6a', rough=.5)
    M_MOUTH = mat('Mouth', '8a2a1a', rough=.5)
    parts = []
    # stem: gentle S-curve tube
    pts = [Vector((.03 * math.sin(t * 3.2), .02 * t, t * .56)) for t in [i / 10 for i in range(11)]]
    sb = bmesh.new(); ringsv = []
    for i, p in enumerate(pts):
        r = .028 - .006 * i / 10
        ringsv.append([sb.verts.new(p + Vector((r * math.cos(TAU * k / 6), r * math.sin(TAU * k / 6), 0))) for k in range(6)])
    for A, B in zip(ringsv, ringsv[1:]):
        for k in range(6): sb.faces.new((A[k], A[(k + 1) % 6], B[(k + 1) % 6], B[k]))
    sb.faces.new(list(reversed(ringsv[0])))
    bmesh.ops.recalc_face_normals(sb, faces=sb.faces)
    parts.append(new_obj('Stem', sb, [M_STEM]))
    # leaves
    for sx, z, ang in ((1, .13, 30), (-1, .24, 38)):
        base = Vector((.03 * math.sin(z / .56 * 3.2), 0, z))
        d = Vector((sx * math.cos(math.radians(ang)), -.15, math.sin(math.radians(ang)))).normalized()
        lf = blob('Leaf', base + d * .12, (.065, .016, .13), [M_LEAF], cuts=2, rot=rot_to(base, base + d),
                  deform=lambda p: Vector((p.x * (1 - .55 * max(0, p.z)) * (1 - .3 * max(0, -p.z)), p.y + .6 * p.x * p.x, p.z)))
        parts.append(lf)
    # head
    HC = Vector((pts[-1].x, -.02, .62))
    tilt = Matrix.Rotation(math.radians(-8), 3, 'X')
    for ring, (n, rlen, wid, mats, yoff, rot0) in enumerate(((8, .15, .095, [M_P3], .025, 22.5), (8, .12, .085, [M_P1, M_P2], -.0, 0))):
        for i in range(n):
            a = TAU * i / n + math.radians(rot0)
            d = Vector((math.cos(a), 0, math.sin(a)))
            pc = HC + tilt @ (d * (.1 + rlen * .55) + Vector((0, yoff, 0)))
            m = mats[i % len(mats)]
            R = tilt @ rot_to((0, 0, 0), d) @ Matrix.Rotation(0, 3, 'Z')
            pet = blob('Petal', pc, (wid, .026, rlen * .66), [m], cuts=1, rot=R,
                       deform=lambda p: Vector((p.x * (1 - .25 * max(0, -p.z)), p.y + .25 * p.z * p.z - .1, p.z)))
            parts.append(pet)
    ctr = blob('Center', HC + tilt @ Vector((0, -.03, 0)), (.13, .06, .13), [M_C], cuts=3, rot=tilt)
    parts.append(ctr)
    S = Surface(ctr, HC)
    for sx in (1, -1):
        p, n = S.at(sx * 22, 16)
        parts.append(blob('Eye', p - n * .004, (.016, .01, .026), [M_D], cuts=1, rot=frame(n)))
        parts.append(blob('Hi', p + n * .004 + Vector((sx * .0 + .004, 0, .009)), (.006, .004, .007), [M_HI], cuts=0, rot=frame(n)))
        p, n = S.at(sx * 42, -8)
        parts.append(blob('Blush', p, (.02, .006, .013), [M_BL], cuts=1, rot=frame(n)))
    mp, mn = S.at(0, -14); MF = frame(mn)
    def sm(t):
        a = TAU * t; x, y = math.cos(a), math.sin(a)
        return (.04 * x, .028 * (y if y < 0 else .2 * y) + .01 * x * x)
    parts.append(outline_patch('Mouth', S, mp, MF.col[0], MF.col[2], sm, [M_MOUTH], offset=.002, thick=.006, rings=2))
    for o in parts: apply_subsurf(o, 1)
    o = join(parts, 'MagicFlower')
    # scale to 0.8 tall
    zs = [v.co.z for v in o.data.vertices]; k = .8 / (max(zs) - min(zs))
    o.data.transform(Matrix.Scale(k, 4))
    done(o, 'MagicFlower', .8)


# ------------------------------------------------------------------------------------------------------- coins
def coin(name, diameter, thick, special):
    reset()
    M_G = mat('Gold', 'ffc531', rough=.22, coat=.6)
    M_G2 = mat('GoldDark', 'f0a81c', rough=.25, coat=.6)
    R = diameter / 2; h = thick / 2
    if special:  # thick raised rim, recessed field
        prof = [(0, -h * .62), (R * .78, -h * .62), (R * .8, -h * .9), (R * .9, -h), (R * .97, -h * .92), (R, -h * .55),
                (R, h * .55), (R * .97, h * .92), (R * .9, h), (R * .8, h * .9), (R * .78, h * .62), (0, h * .62)]
        idx = None
    else:  # slight bevel + embossed ring
        prof = [(0, -h * .8), (R * .58, -h * .8), (R * .6, -h * .95), (R * .7, -h * .95), (R * .72, -h * .8),
                (R * .86, -h * .8), (R * .93, -h), (R * .985, -h * .88), (R, -h * .45),
                (R, h * .45), (R * .985, h * .88), (R * .93, h), (R * .86, h * .8), (R * .72, h * .8),
                (R * .7, h * .95), (R * .6, h * .95), (R * .58, h * .8), (0, h * .8)]
        idx = None
    body = lathe('Disc', prof, [M_G, M_G2], seg=48, mat_idx=idx)
    parts = [body]
    if special:
        for sign in (-1, 1):
            st = star_slab('Star', R * .6, R * .27, .0, [M_G2], sign * h * .6, sign, puff=h * .55, rings=3)
            parts.append(st)
    o = join(parts, name)
    # smooth shading, but keep the rim/field/star edges crisp (auto-smooth style: split normals at > 40 degrees)
    activate(o); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    done(o, name, diameter)


# ------------------------------------------------------------------------------------------------------- BigStar
def big_star():
    reset()
    M_S = mat('Star', 'ffcc2e', rough=.25, coat=.5, emit=.8)
    M_D = mat('Dark', '3a2410', rough=.25, coat=.4)
    M_HI = mat('Highlight', 'ffffff', rough=.2, coat=0, emit=1.5)
    M_BL = mat('Blush', 'ff9a5a', rough=.5)
    front = star_slab('Front', .6, .34, .0, [M_S], 0, -1, puff=.17, rings=4, walls=False)
    back = star_slab('Back', .6, .34, .0, [M_S], 0, 1, puff=.17, rings=4, walls=False)
    st = join([front, back], 'BigStarBody')
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=.005); bpy.ops.object.mode_set(mode='OBJECT')
    apply_subsurf(st, 2)
    S = Surface(st, (0, 0, 0))
    parts = [st]
    for sx in (1, -1):
        d = Vector((sx * .1, -1, .07))
        p, n = S.hit(d, origin=Vector((sx * .1, 0, .07)))
        F = frame(n)
        parts.append(blob('Eye', p - n * .006, (.038, .018, .062), [M_D], cuts=1, rot=F))
        parts.append(blob('Hi', p + F @ Vector((.012, -.01, .022)), (.012, .005, .016), [M_HI], cuts=0, rot=F))
        p2, n2 = S.hit(Vector((0, -1, 0)), origin=Vector((sx * .2, 0, -.04)))
        parts.append(blob('Blush', p2, (.045, .006, .026), [M_BL], cuts=1, rot=frame(n2)))
    for o in parts[1:]: apply_subsurf(o, 1)
    o = join(parts, 'BigStar')
    xs = [v.co.x for v in o.data.vertices]; o.data.transform(Matrix.Scale(1.2 / (max(xs) - min(xs)), 4))
    done(o, 'BigStar', 1.2)


which = [a for a in ARGS if a[0].isupper()] or ['MagicFlower', 'SpecialCoin', 'Coin', 'BigStar']
for w in which:
    {'MagicFlower': magic_flower, 'SpecialCoin': lambda: coin('SpecialCoin', .9, .14, True),
     'Coin': lambda: coin('Coin', .55, .08, False), 'BigStar': big_star}[w]()
