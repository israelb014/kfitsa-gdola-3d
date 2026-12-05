# Builds the enemies in Assets/Art/Chars/: Slime.fbx, SpikeSlime.fbx, Snail.fbx, Fly.fbx, Frog.fbx (rigged + actions).
# Usage: ~/work/_tools/blender/blender -b --factory-startup --python-exit-code 1 -P tools/blender/make_enemies.py \
#            [-- Slime Snail ...]  [norender] [sheet]
# All face -Y, origin at the bottom centre, 30 fps. Each FBX holds one armature "Armature" and one skinned mesh.
import bpy, bmesh, sys, os, math, random
from mathutils import Vector, Matrix, Quaternion, noise
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(__file__))
import importlib, toylib; importlib.reload(toylib)
from toylib import *

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
WHICH = [a for a in ARGS if a[0].isupper()] or ['Slime', 'SpikeSlime', 'Snail', 'Fly', 'Frog']
TAU = 2 * math.pi


def sym(name, rl, loc=(0, 0, 0), rr=None):
    rr = rr if rr is not None else mirror(rl)
    return {name + 'L': (tuple(rl), tuple(loc)), name + 'R': (tuple(rr), (-loc[0], loc[1], loc[2]))}


def merge(*ds):
    out = {}
    for d in ds: out.update(d)
    return out


def preview_and_export(name, rig, mesh, height, actions, frames=None, az=-30):
    rig.animation_data.action = None
    for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    bpy.context.scene.frame_set(0)
    if 'norender' not in ARGS:
        cam, _ = setup_render(512)
        rig.hide_render = True
        tgt = (0, 0, height * .5); dist = height * 3.3
        shoot(cam, os.path.join(PREV_DIR, name.lower() + '.png'), tgt, dist, az=az, el=10)
        if 'sheet' in ARGS:
            shoot(cam, os.path.join(PREV_DIR, name.lower() + '_side.png'), tgt, dist, az=-90, el=4)
            action_sheet(rig, actions, os.path.join(PREV_DIR, name.lower() + '_actions.png'), cam, tgt, dist,
                         az=az, frames=frames)
        cleanup_render()
    rig.animation_data.action = None
    for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    bpy.context.scene.frame_set(0)
    for a in bpy.data.actions: print('ACTION %-10s %-10s %s' % (name, a.name, tuple(a.frame_range)))
    export_fbx(os.path.join(OUT_DIR, name + '.fbx'), [rig, mesh])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PREV_DIR, name.lower() + '.blend'))


# =====================================================================================================================
def slime(name, col, spikes=False):
    reset()
    M_B = mat(name + 'Body', col, rough=.35, coat=.35)
    M_D = mat('Dark', '2a1d1a', rough=.25, coat=.4)
    M_HI = mat('Highlight', 'ffffff', rough=.2, coat=0, emit=1.5)
    M_BROW = mat('Brow', '4a2b1c', rough=.4)
    M_MOUTH = mat('Mouth', '6a1626', rough=.5, coat=.1)
    M_TONGUE = mat('Tongue', 'ff7d8e', rough=.4)
    M_BLUSH = mat('Blush', 'ff8f9e' if not spikes else 'ff9ad6', rough=.5)
    M_SPIKE = mat('Spike', 'fbf8f2', rough=.3, coat=.3)
    M_FANG = M_SPIKE
    C = Vector((0, 0, .44))
    def shape(p):
        z = p.z * (.86 if p.z < 0 else 1)
        return Vector((p.x, p.y, z))
    ball = blob('Ball', C, (.4, .385, .38), [M_B], cuts=6, deform=shape)
    S = Surface(ball, C)
    parts = [(ball, 1)]
    W = {'Body': 1}
    # face
    for side, sx in (('L', 1), ('R', -1)):
        for o in decal_eye(side, S, sx * 17, 10, 7.5, 12, M_D, M_HI, hi_side=1): parts.append((o, 1))
        # angry brows: inner end low
        parts.append((brow(side, S, (sx * 6, 26), (sx * 28, 34), .028, M_BROW), 1))
        bl = surface_patch('Blush' + side, S, sph(sx * 33, -6), (8, 5), [M_BLUSH], n=3, offset=.002, thick=.01,
                           bulge=.002)
        parts.append((bl, 1))
    mp, mn = S.at(0, -12); MF = frame(mn); U, V = MF.col[0], MF.col[2]
    if not spikes:  # shouting "O" mouth (ref_gameplay)
        def mo(t):
            a = TAU * t; x, y = math.cos(a), math.sin(a)
            return (.048 * x * (1 - .15 * y), .055 * y)
        m = outline_patch('Mouth', S, mp, U, V, mo, [M_MOUTH], offset=.003, thick=.006, rings=3)
        tg = outline_patch('Tongue', S, mp, U, V, lambda t: (.03 * math.cos(TAU * t), -.03 + .016 * math.sin(TAU * t)),
                           [M_TONGUE], offset=.0065, thick=.004, rings=2, lift=.002)
        parts += [(m, 1), (tg, 1)]
    else:  # mean grin with two fangs
        def mo(t):
            a = TAU * t; x, y = math.cos(a), math.sin(a)
            return (.08 * x, .036 * (y if y < 0 else .25 * y) - .022 * x * x)
        m = outline_patch('Mouth', S, mp, U, V, mo, [M_MOUTH], offset=.003, thick=.006, rings=2)
        parts.append((m, 1))
        for sx in (1, -1):
            top = mp + U * (sx * .032) + V * (-.008)
            p, n = S.hit(top - C)
            bm = bmesh.new()
            bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=.017, radius2=0, depth=.036)
            f = new_obj('Fang', bm, [M_FANG])
            f.matrix_world = Matrix.Translation(p + n * .008 - V * .012) @ rot_to((0, 0, 0), -V).to_4x4()
            parts.append((f, 0))
    # tuft on top (slime) / spikes (spike slime)
    if not spikes:
        tp, tn = S.at(20, 80)
        tuft = blob('Tuft', tp + tn * .03, (.05, .05, .075), [M_B], cuts=1, rot=rot_to((0, 0, 0), tn + Vector((.25, 0, .4))))
        set_group(tuft, {'Tip': 1}); parts.append((tuft, 1))
    else:
        dirs = [(0, 90)] + [(a, 52) for a in (36, 108, 180, 252, 324)] + [(a, 18) for a in (144, 216, 90, 270)]
        for az, el in dirs:
            p, n = S.at(az, el)
            h = .17 if el > 80 else (.14 if el > 40 else .11)
            bm = bmesh.new()
            bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=.06 if el > 40 else .05, radius2=0, depth=h)
            # move base below the surface: cone is centred on its origin along Z
            bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, h / 2 - .02))
            sp = new_obj('Spike', bm, [M_SPIKE])
            sp.matrix_world = Matrix.Translation(p) @ rot_to((0, 0, 0), n).to_4x4()
            set_group(sp, {'Body': 1}); parts.append((sp, 0))
    # arms (little nubs) and feet
    for side, sx in (('L', 1), ('R', -1)):
        ap, an = S.at(sx * 88, -12)
        arm = blob('Arm' + side, ap + an * .01, (.06, .055, .075), [M_B], cuts=1, rot=frame(an))
        parts.append((arm, 1))
        ft = blob('Foot' + side, (sx * .15, -.04, .055), (.09, .12, .06), [M_B], cuts=1,
                  deform=lambda p: Vector((p.x, p.y, p.z * (1 - .3 * max(0, -p.z)))))
        set_group(ft, {'Foot' + side: 1}); parts.append((ft, 1))
    for o, _ in parts:
        if not o.vertex_groups: set_group(o, W)
    mesh, T = finalize(parts, name, .86 if not spikes else .9)
    tip = T(Vector((0, 0, .82))) if not spikes else None
    bones = [('Root', (0, 0, 0), (0, 0, .1), None),
             ('Body', T((0, 0, .07)), T((0, 0, .5)), 'Root'),
             ('FootL', T((.15, -.0, .1)), T((.15, -.16, .05)), 'Root'),
             ('FootR', T((-.15, -.0, .1)), T((-.15, -.16, .05)), 'Root')]
    if not spikes:
        tp2 = T(S.at(20, 80)[0]); bones.append(('Tip', tp2, tp2 + Vector((0, 0, .08)), 'Body'))
    rig = armature(bones)
    skin(mesh, rig)
    A = Animator(rig)

    def walk(f):
        ph = TAU * f / 24; s, c = math.sin(ph), math.cos(ph)
        p = merge({'Body': ((0, 7 * s, 4 * s), (.012 * s, 0, .018 * abs(s)))},
                  {'FootL': ((-25 * max(0, c) * 0, 0, 0), (0, -.06 * s, .04 * max(0, c))),
                   'FootR': ((0, 0, 0), (0, .06 * s, .04 * max(0, -c)))})
        if not spikes: p['Tip'] = ((-8 * c, -14 * math.sin(ph - .9), 0), (0, 0, 0))
        return p
    def walk_scale(f):
        c2 = math.cos(2 * TAU * f / 24)
        return {'Body': (1 - .035 * c2, 1 + .06 * c2, 1 - .035 * c2)}
    A.bake('Walk', 0, 24, walk, loop=True, scale_fn=walk_scale)
    actions = ['Walk']
    if not spikes:
        sq = {'Body': ((0, 0, 0), (0, 0, -.045)), 'FootL': ((0, -30, 0), (.07, 0, -.01)),
              'FootR': ((0, 30, 0), (-.07, 0, -.01)), 'Tip': ((0, 0, 0), (0, 0, 0))}
        A.bake('Squashed', 0, 1, lambda f: sq, scale_fn=lambda f: {'Body': (1.42, .3, 1.42)})
        actions.append('Squashed')
    preview_and_export(name, rig, mesh, .9, actions)


# =====================================================================================================================
def snail():
    reset()
    M_SKIN = mat('SnailBody', 'ffe6b8', rough=.4, coat=.25)
    M_SHELL = mat('Shell', 'ff8467', rough=.32, coat=.4)
    M_SHELL2 = mat('ShellStripe', 'e0574a', rough=.32, coat=.4)
    M_WHITE = mat('EyeWhite', 'fbfbf7', rough=.25, coat=.4)
    M_PUPIL = mat('Pupil', '2a211e', rough=.2, coat=.5)
    M_HI = mat('Highlight', 'ffffff', rough=.2, coat=0, emit=1.5)
    M_MOUTH = mat('Mouth', '6a1626', rough=.5)
    M_BLUSH = mat('Blush', 'ff9c9c', rough=.5)
    parts = []
    # slug body (foot) + neck + head
    foot = blob('Foot', (0, -.02, .1), (.17, .44, .11), [M_SKIN], cuts=3,
                deform=lambda p: Vector((p.x, p.y, p.z * (.75 if p.z < 0 else 1) + .25 * max(0, -p.y) * 0)))
    set_group(foot, lambda co: {'Body': 1})
    head_c = Vector((0, -.4, .33))
    head = blob('Head', head_c, (.155, .145, .165), [M_SKIN], cuts=3)
    neck = capsule('Neck', (0, -.28, .1), head_c + Vector((0, .02, -.05)), .12, [M_SKIN], cuts=2)
    SH = Surface(head, head_c)
    set_group(head, {'Head': 1})
    set_group(neck, lambda co: {'Head': smooth((co.z - .12) / .16), 'Body': 1 - smooth((co.z - .12) / .16)})
    parts += [(foot, 1), (neck, 1), (head, 1)]
    # mouth + blush on the head
    mp, mn = SH.at(0, -18); MF = frame(mn); U, V = MF.col[0], MF.col[2]
    def sm(t):
        a = TAU * t; x, y = math.cos(a), math.sin(a)
        return (.045 * x, .02 * (y if y < 0 else .3 * y) + .012 * x * x)
    m = outline_patch('Mouth', SH, mp, U, V, sm, [M_MOUTH], offset=.003, thick=.006, rings=2)
    set_group(m, {'Head': 1}); parts.append((m, 1))
    for sx in (1, -1):
        bl = surface_patch('Blush', SH, sph(sx * 38, -10), (10, 7), [M_BLUSH], n=3, offset=.002, thick=.01, bulge=.002)
        set_group(bl, {'Head': 1}); parts.append((bl, 1))
    # eye stalks
    STALK = {}
    for side, sx in (('L', 1), ('R', -1)):
        base = SH.at(sx * 22, 62)[0]
        top = base + Vector((sx * .05, -.03, .2))
        st = capsule('Stalk' + side, base - Vector((0, 0, .03)), top, .028, [M_SKIN], cuts=1)
        F = frame(Vector((sx * .25, -1, .1)))
        eye_c = top + Vector((0, -.005, .035))
        eo = ball_eye(side, eye_c, F, (.06, .055, .068), M_WHITE, M_PUPIL, M_HI, pupil=(.58, .6), look=(-sx * .05, .05))
        for o in [st] + eo: set_group(o, {'Stalk' + side: 1}); parts.append((o, 1))
        STALK[side] = (base, top)
    # shell: logarithmic spiral tube in the YZ plane (visible from the side)
    SC = Vector((0, .1, .47))
    k = math.log(2.4) / TAU; alpha = .5
    th_end = 0.0; turns = 2.4; n_r = 52; sides = 10
    r_end = .245
    bm = bmesh.new(); rings = []
    beta_end = math.radians(-100)  # outer end opens downward-front, into the body
    for i in range(n_r + 1):
        s = i / n_r
        th = -turns * TAU * (1 - s)
        r = r_end * math.exp(k * th)
        beta = beta_end + th * -1  # wind so that the spiral reads clockwise from the character's left
        cen = SC + Vector((0, r * math.cos(beta), r * math.sin(beta)))
        rho = max(.004, alpha * r)
        # ring in the plane spanned by X and the radial direction
        rad = Vector((0, math.cos(beta), math.sin(beta)))
        ring = []
        for j in range(sides):
            a = TAU * j / sides
            off = Vector((1, 0, 0)) * math.cos(a) * rho * 1.45 + rad * math.sin(a) * rho
            ring.append(bm.verts.new(cen + off))
        rings.append(ring)
    for i in range(n_r):
        for j in range(sides):
            f = bm.faces.new((rings[i][j], rings[i][(j + 1) % sides], rings[i + 1][(j + 1) % sides], rings[i + 1][j]))
            f.material_index = 1 if (j in (2, 7) and i > 4) else 0
    bm.faces.new(rings[0]); bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    shell = new_obj('Shell', bm, [M_SHELL, M_SHELL2])
    set_group(shell, {'Shell': 1}); parts.append((shell, 1))
    mesh, T = finalize(parts, 'Snail', .84)
    bones = [('Root', (0, 0, 0), (0, 0, .1), None),
             ('Shell', T(SC), T(SC + Vector((0, 0, .2))), 'Root'),
             ('Body', T((0, .06, .2)), T((0, -.25, .2)), 'Root'),
             ('Head', T((0, -.3, .15)), T(head_c), 'Body')]
    for s in 'LR':
        b, t = STALK[s]; bones.append(('Stalk' + s, T(b), T(t), 'Head'))
    rig = armature(bones)
    skin(mesh, rig)
    A = Animator(rig)
    def walk(f):
        ph = TAU * f / 30; s, c = math.sin(ph), math.cos(ph)
        return merge({'Head': ((4 * s, 0, 3 * math.sin(ph + 1)), (0, -.02 * s, .01 * c)),
                      'Shell': ((3 * c, 0, 0), (0, .01 * s, .012 * max(0, s))),
                      'Body': ((0, 0, 0), (0, -.012 * s, 0))},
                     sym('Stalk', (8 * math.sin(ph + 1.2), -6 * math.sin(ph + .5), 0),
                         rr=(8 * math.sin(ph + 2.0), 6 * math.sin(ph + 1.1), 0)))
    def walk_scale(f):
        s = math.sin(TAU * f / 30)
        return {'Body': (1 - .03 * s, 1 + .07 * s, 1 - .03 * s)}
    A.bake('Walk', 0, 30, walk, loop=True, scale_fn=walk_scale)
    A.bake('Shell', 0, 1, lambda f: {'Shell': ((0, 0, 0), (0, 0, -.055))},
           scale_fn=lambda f: {'Body': (.02, .02, .02)})
    preview_and_export('Snail', rig, mesh, .84, ['Walk', 'Shell'], az=-45)


# =====================================================================================================================
def fly():
    reset()
    M_B = mat('FlyBody', '7d78e6', rough=.6, coat=.1)
    M_BELLY = mat('FlyBelly', 'c3c0ff', rough=.6, coat=.1)
    M_WING = mat('Wing', 'c9ecff', rough=.12, coat=.7)
    M_DARK = mat('Dark', '2b2547', rough=.3, coat=.3)
    M_WHITE = mat('EyeWhite', 'fbfbf7', rough=.25, coat=.4)
    M_PUPIL = mat('Pupil', '1f1a2e', rough=.2, coat=.5)
    M_HI = mat('Highlight', 'ffffff', rough=.2, coat=0, emit=1.5)
    M_MOUTH = mat('Mouth', '6a1626', rough=.5)
    M_TONGUE = mat('Tongue', 'ff7d8e', rough=.4)
    C = Vector((0, 0, .42)); R = .3
    def fuzz(p):  # puffy, cloud-like surface
        n = noise.noise(p * 4.5, noise_basis='VORONOI_F1')
        face = smooth((-p.y - .45) / .3) * smooth((.75 - abs(p.z)) / .3)  # keep the face smooth
        return p * (1 + .05 * (1 - face) * (1 - min(1, n * 2.2)))
    ball = blob('Ball', C, (R, R * .97, R), [M_B], cuts=8, deform=fuzz)
    # smooth reference surface (without fuzz) for the face decals
    ref = blob('Ref', C, (R * 1.02, R * .99, R * 1.02), [M_B], cuts=5)
    S = Surface(ref, C); bpy.data.objects.remove(ref)
    parts = [(ball, 1)]
    # fur tufts: little soft cones all over except the face
    ga = math.pi * (3 - math.sqrt(5)); NT = 110
    for i in range(NT):
        z = 1 - 2 * (i + .5) / NT; r = math.sqrt(1 - z * z); th = ga * i
        d = Vector((r * math.cos(th), r * math.sin(th), z))
        az = math.degrees(math.atan2(d.x, -d.y)); el = math.degrees(math.asin(d.z))
        if abs(az) < 55 and -50 < el < 42: continue
        p, n = S.hit(d)
        L = .05 + .02 * ((i * 7) % 5) / 4
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=False, segments=5, radius1=.032, radius2=.006, depth=L)
        bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, L / 2 - .012))
        tf = new_obj('Tuft', bm, [M_B])
        dn = (n + Vector((0, 0, -.35))).normalized()  # combed slightly downwards
        tf.matrix_world = Matrix.Translation(p - n * .01) @ rot_to((0, 0, 0), dn).to_4x4()
        parts.append((tf, 0))
    for side, sx in (('L', 1), ('R', -1)):
        p, n = S.at(sx * 21, 14)
        F = frame(n)
        for o in ball_eye(side, p - n * .04, F, (.085, .09, .1), M_WHITE, M_PUPIL, M_HI, pupil=(.62, .66),
                          look=(-sx * .06, -.05)):
            parts.append((o, 1))
    mp, mn = S.at(0, -16); MF = frame(mn); U, V = MF.col[0], MF.col[2]
    def fm(t):
        a = TAU * t; x, y = math.cos(a), math.sin(a)
        return (.04 * x, .034 * (y if y < 0 else .2 * y) + .01 * x * x)
    m = outline_patch('Mouth', S, mp, U, V, fm, [M_MOUTH], offset=.002, thick=.006, rings=2)
    tg = outline_patch('Tongue', S, mp, U, V, lambda t: (.022 * math.cos(TAU * t), -.02 + .01 * math.sin(TAU * t)),
                       [M_TONGUE], offset=.0055, thick=.004, rings=2, lift=.002)
    parts += [(m, 1), (tg, 1)]
    for o, _ in parts: set_group(o, {'Body': 1})
    ANT = {}
    for side, sx in (('L', 1), ('R', -1)):
        p, n = S.at(sx * 22, 62)
        tip = p + Vector((sx * .07, -.03, .16))
        st = capsule('Ant' + side, p - n * .02, tip, .014, [M_DARK], cuts=1)
        bl = blob('AntBall' + side, tip, (.03, .03, .03), [M_DARK], cuts=1)
        for o in (st, bl): set_group(o, {'Antenna' + side: 1}); parts.append((o, 1))
        ANT[side] = (p, tip)
    WING = {}
    for side, sx in (('L', 1), ('R', -1)):
        base = C + Vector((sx * .1, .2, .17))
        d = Vector((sx * .75, .45, .5)).normalized()
        wc = base + d * .2
        w = blob('Wing' + side, wc, (.11, .012, .22), [M_WING], cuts=2, rot=rot_to(base, base + d) @ Matrix.Rotation(math.radians(sx * 35), 3, 'Z'))
        d2 = Vector((sx * .9, .55, -.05)).normalized()
        w2 = blob('WingB' + side, base + d2 * .13 + Vector((0, 0, -.03)),
                  (.065, .01, .14), [M_WING], cuts=2, rot=rot_to(base, base + d2) @ Matrix.Rotation(math.radians(sx * 35), 3, 'Z'))
        for o in (w, w2): set_group(o, {'Wing' + side: 1}); parts.append((o, 1))
        WING[side] = (base, base + d * .3)
    FEET = {}
    for side, sx in (('L', 1), ('R', -1)):
        a = C + Vector((sx * .09, -.03, -.24)); b = a + Vector((sx * .01, -.01, -.12))
        lg = capsule('Leg' + side, a, b, .025, [M_DARK], cuts=1)
        ft = blob('Foot' + side, b + Vector((0, -.015, -.01)), (.04, .05, .035), [M_DARK], cuts=1)
        for o in (lg, ft): set_group(o, {'Leg' + side: 1}); parts.append((o, 1))
        FEET[side] = (a, b)
    mesh, T = finalize(parts, 'Fly', .86)
    bones = [('Root', (0, 0, 0), (0, 0, .1), None),
             ('Body', T(C - Vector((0, 0, .1))), T(C + Vector((0, 0, .2))), 'Root')]
    for s in 'LR':
        bones.append(('Antenna' + s, T(ANT[s][0]), T(ANT[s][1]), 'Body'))
        bones.append(('Wing' + s, T(WING[s][0]), T(WING[s][1]), 'Body'))
        bones.append(('Leg' + s, T(FEET[s][0]), T(FEET[s][1]), 'Body'))
    rig = armature(bones)
    skin(mesh, rig)
    A = Animator(rig)
    def flyf(f):
        w = math.sin(TAU * f / 4); ph = TAU * f / 24; s = math.sin(ph)
        return merge({'Body': ((5 * math.cos(ph), 0, 4 * math.sin(ph * 2)), (0, 0, .035 * s))},
                     {'WingL': ((10 * w, -40 * w, 0), (0, 0, 0)), 'WingR': ((10 * w, 40 * w, 0), (0, 0, 0))},
                     sym('Antenna', (8 * math.sin(ph * 2 + 1), -6 * math.sin(ph * 2), 0)),
                     sym('Leg', (15 * math.sin(ph + 1), 0, 0), rr=(15 * math.sin(ph + 2.4), 0, 0)))
    A.bake('Fly', 0, 24, flyf, loop=True)
    preview_and_export('Fly', rig, mesh, .86, ['Fly'], frames={'Fly': 1})


# =====================================================================================================================
def frog():
    reset()
    M_B = mat('FrogBody', 'ff8a2e', rough=.32, coat=.4)
    M_BELLY = mat('FrogBelly', 'ffe0ad', rough=.4, coat=.3)
    M_WHITE = mat('EyeWhite', 'fbfbf7', rough=.25, coat=.4)
    M_PUPIL = mat('Pupil', '2a1d1a', rough=.2, coat=.5)
    M_HI = mat('Highlight', 'ffffff', rough=.2, coat=0, emit=1.5)
    M_MOUTH = mat('Mouth', '6a2416', rough=.5)
    M_BLUSH = mat('Blush', 'ff5f6d', rough=.5)
    M_SPOT = mat('FrogSpot', 'e86a1c', rough=.35, coat=.4)
    C = Vector((0, 0, .3))
    body = blob('Ball', C, (.4, .34, .3), [M_B], cuts=6, deform=lambda p: Vector((p.x * (1 + .06 * (-p.z)), p.y, p.z * (.85 if p.z < 0 else 1))))
    S = Surface(body, C)
    parts = [(body, 1)]
    belly = surface_patch('Belly', S, sph(0, -22), (42, 30), [M_BELLY], n=6, offset=.002, thick=.02, bulge=.006)
    parts.append((belly, 1))
    for az, el, sz in ((120, 40, 9), (-140, 30, 7), (160, 60, 6), (-100, 55, 6)):
        parts.append((surface_patch('Spot', S, sph(az, el), (sz, sz), [M_SPOT], n=3, offset=.003, thick=.02, bulge=.004), 1))
    # mouth: wide smile band across the front
    pts = []; nrm = []
    for i in range(13):
        t = -1 + 2 * i / 12
        p, n = S.at(t * 42, -4 - 9 * (1 - t * t))
        pts.append(p + n * .006); nrm.append(n)
    mouth = tube('Mouth', pts, .013, [M_MOUTH], sides=6, closed=False, normals=nrm)
    parts.append((mouth, 1))
    for sx in (1, -1):
        parts.append((surface_patch('Blush', S, sph(sx * 46, 4), (9, 6), [M_BLUSH], n=3, offset=.003, thick=.01, bulge=.002), 1))
    for o, _ in parts: set_group(o, {'Body': 1})
    # eye bumps
    for side, sx in (('L', 1), ('R', -1)):
        bc = Vector((sx * .17, -.1, .53))
        bump = blob('Bump' + side, bc, (.135, .12, .13), [M_B], cuts=2)
        F = frame(Vector((sx * .25, -1, .25)))
        eo = ball_eye(side, bc + F @ Vector((0, -.035, .01)), F, (.1, .09, .105), M_WHITE, M_PUPIL, M_HI,
                      pupil=(.6, .62), look=(-sx * .05, 0))
        for o in [bump] + eo: set_group(o, {'Body': 1}); parts.append((o, 1))
    # front arms + back legs
    ARM = {}; LEG = {}
    for side, sx in (('L', 1), ('R', -1)):
        sh = Vector((sx * .2, -.2, .17)); hd = Vector((sx * .23, -.28, .04))
        a = capsule('Arm' + side, sh, hd, .058, [M_B], cuts=1)
        h = blob('Hand' + side, hd + Vector((sx * .01, -.035, -.012)), (.075, .08, .034), [M_B], cuts=1)
        for o in (a, h): set_group(o, {'Arm' + side: 1}); parts.append((o, 1))
        ARM[side] = (sh, hd)
        hip = Vector((sx * .27, .08, .17))
        th = blob('Thigh' + side, hip + Vector((sx * .04, -.02, -.04)), (.12, .17, .11), [M_B], cuts=2,
                  rot=Matrix.Rotation(math.radians(sx * -12), 3, 'Z'))
        set_group(th, {'Leg' + side: 1}); parts.append((th, 1))
        ank = Vector((sx * .33, -.02, .09))
        shin = capsule('Shin' + side, ank, Vector((sx * .34, -.1, .03)), .042, [M_B], cuts=1)
        set_group(shin, {'Foot' + side: 1}); parts.append((shin, 1))
        ft = blob('Foot' + side, Vector((sx * .34, -.14, .025)), (.085, .11, .028), [M_B], cuts=1)
        set_group(ft, {'Foot' + side: 1}); parts.append((ft, 1))
        LEG[side] = (hip, ank, Vector((sx * .34, -.22, .02)))
    mesh, T = finalize(parts, 'Frog', .8)
    bones = [('Root', (0, 0, 0), (0, 0, .1), None),
             ('Body', T((0, 0, .05)), T((0, 0, .45)), 'Root')]
    for s in 'LR':
        sh, hd = ARM[s]; bones.append(('Arm' + s, T(sh), T(hd), 'Body'))
        hip, ank, toe = LEG[s]
        bones.append(('Leg' + s, T(hip), T(ank), 'Root'))
        bones.append(('Foot' + s, T(ank), T(toe), 'Leg' + s))
    rig = armature(bones)
    skin(mesh, rig)
    A = Animator(rig)
    def idle(f):
        ph = TAU * f / 40; s = math.sin(ph)
        return merge({'Body': ((2 * math.sin(ph + .6), 0, 2 * math.sin(ph * .5 * 2)), (0, 0, .006 * s))},
                     sym('Arm', (3 * s, 0, 0)))
    A.bake('Idle', 0, 40, idle, loop=True, scale_fn=lambda f: {'Body': (1 + .02 * math.sin(TAU * f / 40),
                                                                         1 - .015 * math.sin(TAU * f / 40),
                                                                         1 + .02 * math.sin(TAU * f / 40))})
    CROUCH = merge({'Body': ((6, 0, 0), (0, 0, -.04))}, sym('Arm', (-10, 0, 0)), sym('Leg', (0, 0, 0)))
    EXT = merge({'Body': ((-14, 0, 0), (0, .02, .1))}, sym('Arm', (-70, -20, 0), (0, 0, .05)),
                sym('Leg', (65, 0, 0), (0, .02, .09)), sym('Foot', (40, 0, 0)))
    def jump(f): return pose_interp([(0, CROUCH), (4, EXT), (12, EXT)], f)
    def jump_scale(f):
        k = keys_interp([(0, .9), (4, 1.12), (12, 1.08)], f)
        return {'Body': (1 / math.sqrt(k), k, 1 / math.sqrt(k))}
    A.bake('Jump', 0, 12, jump, scale_fn=jump_scale)
    preview_and_export('Frog', rig, mesh, .8, ['Idle', 'Jump'])


for w in WHICH:
    {'Slime': lambda: slime('Slime', 'f7c234'), 'SpikeSlime': lambda: slime('SpikeSlime', 'b23fd0', spikes=True),
     'Snail': snail, 'Fly': fly, 'Frog': frog}[w]()
