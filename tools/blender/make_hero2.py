# Builds Assets/Art/Chars/Hero.fbx: the hero "צוקי ציקי" (navy ball with a green face patch), rigged + 12 actions.
# Usage: ~/work/_tools/blender/blender -b --factory-startup --python-exit-code 1 -P tools/blender/make_hero2.py
#   optional:  -- norender     (skip preview renders)
import bpy, sys, os, math, subprocess
from mathutils import Vector, Matrix, Quaternion
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(__file__))
import importlib, toylib; importlib.reload(toylib)
from toylib import *

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
reset()

# ---------------------------------------------------------------- palette
M_BODY = mat('Body', '434a5f', rough=.42, coat=.3)
M_GREEN = mat('Green', '2ecc71', rough=.38, coat=.3)
M_WHITE = mat('EyeWhite', 'f8f8f4', rough=.25, coat=.4)
M_PUPIL = mat('Pupil', '2a211e', rough=.2, coat=.5)
M_HI = mat('Highlight', 'ffffff', rough=.2, coat=0, emit=2.0)
M_MOUTH = mat('Mouth', '6a1626', rough=.5, coat=.1)
M_TONGUE = mat('Tongue', 'ff7d8e', rough=.4, coat=.2)
M_LID = M_GREEN   # eyelids use the face-skin green (see report)

# ---------------------------------------------------------------- body ball
C = Vector((0, 0, .535))
RAD = (.405, .39, .415)
def egg(p):  # a touch narrower at the top
    k = 1 - .035 * p.z
    return Vector((p.x * k, p.y * k, p.z))
ball = blob('Ball', C, RAD, [M_BODY], cuts=6, deform=egg)
S = Surface(ball, C)

def W_ball(co):  # lower ball follows Body, upper ball follows Head
    w = smooth((co.z - .2) / .2)
    return {'Head': w, 'Body': 1 - w}

parts = [ball]

# face patch + navy rim (the "hood" opening)
FACE_DIR = sph(0, 10)
def face_shape(x, y):  # slightly wider at the top, flatter bottom
    return x * (1 + .06 * y), y
face = surface_patch('Face', S, FACE_DIR, (42, 34), [M_GREEN], n=8, square=.38, offset=.003, thick=.02,
                     shape=face_shape, sides=False)
rim = face['rim']; rim = [Vector(rim[i:i + 3]) for i in range(0, len(rim), 3)]
rim_n = [S.hit(p - C)[1] for p in rim]
rim_pts = [p + n * .006 for p, n in zip(rim, rim_n)]
rim_ob = tube('FaceRim', rim_pts, .025, [M_BODY], sides=4, normals=rim_n)
parts += [face, rim_ob]

# green spots / pads
SPOTS = [  # (az, el, half-w, half-h, bulge)
    (84, -2, 17, 21, .014), (-84, -2, 17, 21, .014),          # shoulder pads (arms come out of them)
    (28, -42, 16, 13, .012), (-40, -55, 8, 7, .008),          # belly
    (155, 12, 14, 13, .01), (-150, -22, 11, 10, .01), (200 - 360 + 360, 48, 9, 8, .008),  # back
    (120, -38, 9, 8, .008), (-118, 36, 9, 8, .008),
]
for i, (az, el, w, h, bu) in enumerate(SPOTS):
    parts.append(surface_patch('Spot%d' % i, S, sph(az, el), (w, h), [M_GREEN], n=3, offset=.012, thick=.03,
                               bulge=bu))  # open bottom (buried in the ball)
for o in parts: set_group(o, W_ball)

# antennae
ANT = {}
for side, sx in (('L', 1), ('R', -1)):
    d = Vector((sx * .5, .08, 1)).normalized()
    p, n = S.hit(d)
    tip = p + d * .06
    st = capsule('Stalk' + side, p - d * .03, tip, .03, [M_GREEN], cuts=1)
    bl = blob('AntBall' + side, p + d * .105, (.07, .07, .07), [M_GREEN], cuts=1)
    for o in (st, bl): set_group(o, {'Antenna' + side: 1})
    parts += [st, bl]
    ANT[side] = (p, p + d * .105)

# arms: green stub + navy round hand
ARM = {}
for side, sx in (('L', 1), ('R', -1)):
    p, n = S.at(sx * 84, -4)
    dirv = Vector((sx * .72, -.14, -.68)).normalized()
    elbow = p + dirv * .06
    hand = p + dirv * .13
    a = capsule('Arm' + side, p - dirv * .035, elbow, .066, [M_GREEN], cuts=1)
    h = blob('Hand' + side, hand, (.088, .085, .088), [M_BODY], cuts=1)
    set_group(a, {'Arm' + side: 1}); set_group(h, {'Hand' + side: 1})
    parts += [a, h]
    ARM[side] = (p, hand, dirv)

# legs: short navy stub + round green foot
LEG = {}
for side, sx in (('L', 1), ('R', -1)):
    hip = Vector((sx * .14, .0, .21)); ankle = Vector((sx * .155, -.012, .09))
    lg = capsule('Leg' + side, hip, ankle, .052, [M_BODY], cuts=1)
    ft = blob('Foot' + side, (sx * .16, -.045, .05), (.09, .125, .064), [M_GREEN], cuts=1,
              deform=lambda p: Vector((p.x, p.y, p.z * (1 - .25 * max(0, -p.z)))))
    set_group(lg, {'Leg' + side: 1}); set_group(ft, {'Foot' + side: 1})
    parts += [lg, ft]
    LEG[side] = (hip, ankle, Vector((sx * .16, -.16, .05)))

body = join(parts, 'HeroBody')

# ---------------------------------------------------------------- face parts (rigid, bone-parented)
EYE = {}
face_objs = []
for side, sx in (('L', 1), ('R', -1)):
    p, n = S.at(sx * 17, 17)
    F = frame(n)
    # eye = ellipsoid whose depth radius equals its height radius (so the lid can rotate around local X),
    # sunk into the face so only the front cap shows
    er = (.1, .135, .135)
    ec = p - n * .073
    eye = blob('Eye' + side, ec, er, [M_WHITE], cuts=2, rot=F)
    pc = ec + F @ Vector((-sx * .006, -(er[1] - .012), -.004))
    pu = blob('Pupil' + side, pc, (.06, .02, .076), [M_PUPIL], cuts=1, rot=F)
    hi = blob('Hi' + side, pc + F @ Vector((.021, -.012, .03)), (.018, .005, .02), [M_HI], cuts=0, rot=F)
    hi2 = blob('Hi2' + side, pc + F @ Vector((-.018, -.012, -.028)), (.008, .004, .008), [M_HI], cuts=0, rot=F)
    pupil = join([pu, hi, hi2], 'Pupil' + side)
    Fi = F.inverted()
    for v in pupil.data.vertices:  # wrap the pupil onto the curved eye surface
        q = Fi @ (v.co - ec)
        t = 1 - (q.x / er[0]) ** 2 - (q.z / er[2]) ** 2
        q.y += er[1] - er[1] * math.sqrt(max(t, .05))
        v.co = ec + F @ q
    # eyelid shell: modelled closed over the front of the eye, then rotated open (back/up, hidden in the head)
    lid = blob('Eyelid' + side, Vector((0, 0, 0)), (er[0] * 1.09, er[1] * 1.11, er[2] * 1.11), [M_LID], cuts=2)
    import bmesh
    bm = bmesh.new(); bm.from_mesh(lid.data)
    kill = [v for v in bm.verts if v.co.y > .1 * er[1]]
    bmesh.ops.delete(bm, geom=kill, context='VERTS')
    bm.to_mesh(lid.data); bm.free()
    sol = lid.modifiers.new('sol', 'SOLIDIFY'); sol.thickness = .007; sol.offset = 1
    activate(lid); bpy.ops.object.modifier_apply(modifier='sol')
    OPEN = -160
    lid.data.transform(Matrix.Rotation(math.radians(OPEN), 4, 'X'))
    lid.matrix_world = Matrix.Translation(ec) @ F.to_4x4()
    EYE[side] = (ec, F, n)
    face_objs += [eye, pupil, lid]

# mouths
mp, mn = S.at(0, -9)
MF = frame(mn); U, V = MF.col[0], MF.col[2]
def ell(cx, cy, rx, ry):
    return lambda t: (cx + rx * math.cos(2 * math.pi * t), cy + ry * math.sin(2 * math.pi * t))
def smile_outline(t):
    a = 2 * math.pi * t; x, y = math.cos(a), math.sin(a)
    return (.072 * x, .078 * (y if y < 0 else .14 * y) + .018 * x * x + .012)
def neutral_outline(t):
    a = 2 * math.pi * t; x, y = math.cos(a), math.sin(a)
    return (.04 * x, .0085 * y + .018 * x * x - .012)
sm = outline_patch('MouthSmile', S, mp, U, V, smile_outline, [M_MOUTH], offset=.003, thick=.006, rings=3)
tg = outline_patch('TongueS', S, mp, U, V, ell(0, -.044, .042, .022), [M_TONGUE], offset=.0065, thick=.004, rings=2,
                   lift=.002)
mouth_smile = join([sm, tg], 'MouthSmile')
mouth_neutral = outline_patch('MouthNeutral', S, mp, U, V, neutral_outline, [M_MOUTH], offset=.003, thick=.006,
                              rings=2)
mo = outline_patch('MouthO', S, mp, U, V, ell(0, -.004, .03, .04), [M_MOUTH], offset=.003, thick=.006, rings=3)
to = outline_patch('TongueO', S, mp, U, V, ell(0, -.027, .02, .01), [M_TONGUE], offset=.0065, thick=.004, rings=2,
                   lift=.002)
mouth_o = join([mo, to], 'MouthO')
face_objs += [mouth_smile, mouth_neutral, mouth_o]

# ---------------------------------------------------------------- smooth (subdivide) everything
for o in [body] + face_objs: apply_subsurf(o, 1)
for o in face_objs:
    if o.name.startswith('Eyelid'): continue
    bb = [o.matrix_world @ v.co for v in o.data.vertices]
    set_origin(o, sum(bb, Vector()) / len(bb))

# normalise: feet exactly on z = 0, total height (feet to antenna tips) = 1.1
_z = [(o.matrix_world @ v.co).z for o in [body] + face_objs for v in o.data.vertices]
Z0 = min(_z); K = 1.1 / (max(_z) - Z0)
def T(p): p = Vector(p); return Vector((p.x * K, p.y * K, (p.z - Z0) * K))
for o in [body] + face_objs:
    mw = o.matrix_world.copy()
    o.data.transform(mw.to_3x3().to_4x4())          # bake rotation into mesh
    o.data.transform(Matrix.Scale(K, 4))
    o.matrix_world = Matrix.Translation(T(mw.translation))
for side in 'LR':
    ANT[side] = tuple(T(p) for p in ANT[side])
    p, h, d = ARM[side]; ARM[side] = (T(p), T(h), d)
    LEG[side] = tuple(T(p) for p in LEG[side])
    ec, F, n = EYE[side]; EYE[side] = (T(ec), F, n)
print('SCALE K=%.4f  Z0=%.4f' % (K, Z0))

# ---------------------------------------------------------------- rig
bones = [
    ('Root', (0, 0, 0), (0, 0, .12), None),
    ('Body', T((0, 0, .2)), T((0, 0, .45)), 'Root'),
    ('Head', T((0, 0, .45)), T((0, 0, .9)), 'Body'),
]
for s in 'LR':
    p, b = ANT[s]; bones.append(('Antenna' + s, p, b, 'Head'))
    p, h, d = ARM[s]; bones.append(('Arm' + s, p, h, 'Head'))
    bones.append(('Hand' + s, h, h + d * .07, 'Arm' + s))
    hip, ank, toe = LEG[s]; bones.append(('Leg' + s, hip, ank, 'Root'))
    bones.append(('Foot' + s, ank, toe, 'Leg' + s))
    ec, F, n = EYE[s]
    bones.append(('Lid' + s, ec, ec + F.col[2] * .08, 'Head', n))
rig = armature(bones, 'Armature')
skin(body, rig)
for o in face_objs:
    nm = o.name
    if nm.startswith('Eyelid'): bone_parent(o, rig, 'Lid' + nm[-1])
    else: bone_parent(o, rig, 'Head')

# ---------------------------------------------------------------- report geometry
allm = [body] + face_objs
zs = [(o.matrix_world @ v.co).z for o in allm for v in o.data.vertices]
print('HEIGHT %.3f  (min %.3f max %.3f)' % (max(zs) - min(zs), min(zs), max(zs)))
tt = 0
for o in allm:
    print('  TRIS %-14s %5d  mats=%s' % (o.name, tris(o), [m.name for m in o.data.materials]))
    tt += tris(o)
print('TRIS TOTAL', tt)

# ---------------------------------------------------------------- animations (armature-space poses)
A = Animator(rig, skip=('LidL', 'LidR'))
TAU = 2 * math.pi
def P(**kw):  # helper: P(Body=((rx,ry,rz),(lx,ly,lz)), ...)
    return {k: (tuple(v[0]), tuple(v[1]) if len(v) > 1 else (0, 0, 0)) for k, v in kw.items()}
def arms(rl, rr=None, locl=(0, 0, 0)):
    rr = rr if rr is not None else mirror(rl)
    return {'ArmL': (rl, locl), 'ArmR': (rr, (-locl[0], locl[1], locl[2]))}
def sym(name, rl, loc=(0, 0, 0), rr=None):
    rr = rr if rr is not None else mirror(rl)
    return {name + 'L': (tuple(rl), tuple(loc)), name + 'R': (tuple(rr), (-loc[0], loc[1], loc[2]))}
def merge(*ds):
    out = {}
    for d in ds: out.update(d)
    return out

def idle(f):
    ph = TAU * f / 60; s = math.sin(ph)
    return merge(
        P(Body=((1.5 * math.sin(ph + .5), 0, 0), (0, 0, .009 * s)), Head=((2 * math.sin(ph + 1.1), 0, 1.5 * math.sin(ph * 1)), )),
        sym('Antenna', (6 * math.sin(ph + 1.6), -7 * math.sin(ph + 2.0), 0), rr=(6 * math.sin(ph + 2.1), 7 * math.sin(ph + 2.4), 0)),
        sym('Arm', (4 * math.sin(ph + .8), -6 - 5 * s, 0)),
        sym('Hand', (0, 0, 6 * math.sin(ph + 1.2))),
    )
A.bake('Idle', 0, 60, idle, loop=True)

def run(f):
    ph = TAU * f / 16; s, c = math.sin(ph), math.cos(ph)
    return merge(
        P(Body=((13, 2.5 * s, 7 * s), (0, -.01, .024 * abs(c) - .018)),
          Head=((-5 + 2.5 * math.sin(2 * ph), 0, -3 * s),)),
        {'LegL': ((-48 * s, 0, 0), (0, 0, .045 * max(0, c))), 'LegR': ((48 * s, 0, 0), (0, 0, .045 * max(0, -c))),
         'FootL': ((-25 * max(0, c), 0, 0), (0, 0, 0)), 'FootR': ((-25 * max(0, -c), 0, 0), (0, 0, 0))},
        {'ArmL': ((60 * s, -22, 0), (0, 0, 0)), 'ArmR': ((-60 * s, 22, 0), (0, 0, 0))},
        sym('Antenna', (-24 + 8 * math.sin(2 * ph + 1), -6, 0)),
    )
A.bake('Run', 0, 16, run, loop=True)

JUMP_POSE = merge(P(Body=((-6, 0, 0), (0, 0, .015)), Head=((-6, 0, 0),)),
                  sym('Arm', (-15, -118, 0)), sym('Hand', (0, -20, 0)),
                  {'LegL': ((30, 0, 0), (0, 0, .045)), 'LegR': ((-28, 0, 0), (0, 0, .02))},
                  {'FootL': ((25, 0, 0), (0, 0, 0)), 'FootR': ((-10, 0, 0), (0, 0, 0))},
                  sym('Antenna', (-22, -12, 0)))
def jump(f):
    p = pose_interp([(0, merge(P(Body=((8, 0, 0), (0, 0, -.04))), sym('Arm', (20, -10, 0)), sym('Antenna', (15, 0, 0)))),
                     (4, JUMP_POSE), (12, JUMP_POSE)], f)
    w = .5 * math.sin(TAU * f / 12)
    p['AntennaL'] = (tuple(a + b for a, b in zip(p['AntennaL'][0], (4 * w, 0, 0))), p['AntennaL'][1])
    p['AntennaR'] = (tuple(a + b for a, b in zip(p['AntennaR'][0], (4 * w, 0, 0))), p['AntennaR'][1])
    return p
A.bake('Jump', 0, 12, jump)

def fall(f):
    ph = TAU * f / 20; s, c = math.sin(ph), math.cos(ph)
    return merge(
        P(Body=((-5, 0, 3 * s), (0, 0, 0)), Head=((-4 + 2 * c, 2 * s, 0),)),
        {'ArmL': ((20 * math.sin(2 * ph), -75 - 22 * s, 0), (0, 0, 0)),
         'ArmR': ((-20 * math.sin(2 * ph + 1), 75 - 22 * c, 0), (0, 0, 0))},
        sym('Hand', (0, -15 * s, 0)),
        {'LegL': ((12 * s, -6, 0), (0, 0, -.005)), 'LegR': ((-12 * s, 6, 0), (0, 0, -.005))},
        sym('Foot', (10 * c, 0, 0)),
        sym('Antenna', (12 + 8 * math.sin(2 * ph), 10 + 5 * c, 0)),
    )
A.bake('Fall', 0, 20, fall, loop=True)

LAND0 = merge(P(Body=((6, 0, 0), (0, 0, -.085)), Head=((5, 0, 0),)), sym('Arm', (-5, -45, 0)),
              sym('Leg', (0, -38, 0), (0, 0, -.01)), sym('Foot', (0, 0, 15)), sym('Antenna', (32, -14, 0)))
def land(f):
    return pose_interp([(0, LAND0), (4, merge(P(Body=((-3, 0, 0), (0, 0, -.02))), sym('Arm', (0, -18, 0)),
                                             sym('Leg', (0, -10, 0)), sym('Antenna', (-14, 6, 0)))),
                        (10, {})], f)
A.bake('Land', 0, 10, land)

def skid(f):
    j = math.sin(TAU * f / 6)
    return merge(
        P(Body=((-17, 2 * j, 0), (0, .03, -.02)), Head=((-6 + 1.5 * j, 0, 0),)),
        {'LegL': ((-42, 0, 0), (0, -.01, -.03)), 'LegR': ((-30, 0, 0), (0, .005, -.02))},
        {'FootL': ((-20, 0, 0), (0, 0, 0)), 'FootR': ((-12, 0, 0), (0, 0, 0))},
        sym('Arm', (40, -62 + 4 * j, 0)), sym('Hand', (0, -20, 0)),
        sym('Antenna', (30 + 4 * j, -8, 0)),
    )
A.bake('Skid', 0, 12, skid, loop=True)

def crouch(f):
    s = math.sin(TAU * f / 30)
    return merge(
        P(Body=((4, 0, 0), (0, 0, -.08 + .004 * s)), Head=((3 + s, 0, 0),)),
        sym('Leg', (0, -42, 0), (0, 0, -.012)), sym('Foot', (0, 0, 18)),
        sym('Arm', (-8, 16 + 2 * s, 0)), sym('Antenna', (18 + 2 * s, -16, 0)),
    )
A.bake('Crouch', 0, 30, crouch, loop=True)

PIV = T((0, 0, .2)); CEN = T(C)
def spin_loc(deg, extra=(0, 0, 0)):
    R = Matrix.Rotation(math.radians(deg), 3, 'X')
    v = (CEN - PIV) - R @ (CEN - PIV)
    return tuple(v + Vector(extra))
CURL = merge(sym('Arm', (-70, 18, 0)), sym('Hand', (0, 0, 0)), sym('Leg', (-70, 0, 0), (0, -.03, .09)),
             sym('Foot', (-30, 0, 0)), sym('Antenna', (-45, -10, 0)), P(Head=((10, 0, 0),)))
POUND = merge(sym('Arm', (10, -128, 0)), sym('Hand', (0, -10, 0)), sym('Leg', (8, -6, 0), (0, 0, -.02)),
              sym('Foot', (30, 0, 0)), sym('Antenna', (6, 12, 0)), P(Head=((-4, 0, 0),)))
def gpound(f):
    if f <= 3: p = pose_interp([(0, {}), (3, CURL)], f); ang = 0
    elif f <= 11: p = dict(CURL); ang = 360 * smooth((f - 3) / 8)
    else: p = pose_interp([(11, CURL), (14, POUND), (20, POUND)], f); ang = 360
    a2 = ang if f <= 11 else 360
    p['Body'] = ((a2, 0, 0), spin_loc(a2, (0, 0, .03 * smooth(f / 3) if f <= 11 else .03 * (1 - smooth((f - 11) / 3)))))
    return p
A.bake('GroundPound', 0, 20, gpound)

WJ0 = merge(P(Body=((-14, 0, 0), (0, .03, -.03)), Head=((-4, 0, 0),)), sym('Leg', (-40, 0, 0), (0, 0, .03)),
            sym('Arm', (40, -40, 0)), sym('Antenna', (20, 0, 0)))
WJ1 = merge(P(Body=((16, 0, 0), (0, -.02, .02)), Head=((-10, 0, 0),)),
            {'LegL': ((48, 0, 0), (0, .02, .02)), 'LegR': ((36, 0, 0), (0, .02, .02))}, sym('Foot', (35, 0, 0)),
            sym('Arm', (-75, -45, 0)), sym('Hand', (0, -15, 0)), sym('Antenna', (-30, -10, 0)))
A.bake('WallJump', 0, 12, lambda f: pose_interp([(0, WJ0), (4, WJ1), (12, WJ1)], f))

def win(f):
    t = f % 30; h = math.sin(math.pi * t / 30)
    hop = .17 * max(0, math.sin(math.pi * (t - 4) / 22)) if 4 <= t <= 26 else 0
    squash = -.035 * (math.exp(-((t - 1) / 3) ** 2) + math.exp(-((t - 29) / 3) ** 2))
    spin = 360 * smooth((f - 4) / 22) if f < 30 else 0
    wv = math.sin(TAU * f / 15)
    return merge(
        P(Body=((0, 0, spin), (0, 0, hop + squash)), Head=((-6 + 3 * wv, 4 * math.sin(TAU * f / 30), 0),)),
        {'ArmL': ((0, -128 + 18 * wv, 0), (0, 0, 0)), 'ArmR': ((0, 128 + 18 * wv, 0), (0, 0, 0))},
        sym('Hand', (0, -15, 0)),
        {'LegL': ((-20 * h, -10 * h, 0), (0, 0, hop + .3 * squash)), 'LegR': ((-20 * h, 10 * h, 0), (0, 0, hop + .3 * squash))},
        sym('Foot', (20 * h, 0, 0)),
        sym('Antenna', (-14 * math.sin(TAU * t / 30), -10 + 8 * wv, 0)),
    )
A.bake('Win', 0, 60, win, loop=True)

HIT1 = merge(P(Body=((-26, 6, 0), (0, .05, .015)), Head=((-10, 0, -6),)), sym('Arm', (-60, -55, 0)),
             sym('Hand', (0, -25, 0)), sym('Leg', (-32, 0, 0), (0, .01, .02)), sym('Foot', (-20, 0, 0)),
             sym('Antenna', (38, -14, 0)))
HIT2 = merge(P(Body=((6, -2, 0), (0, .01, -.02)), Head=((4, 0, 2),)), sym('Arm', (10, -20, 0)), sym('Antenna', (-15, 6, 0)))
A.bake('Hit', 0, 14, lambda f: pose_interp([(0, {}), (2, HIT1), (6, HIT1), (10, HIT2), (14, {})], f))

# Blink: reference clip for the eyelid bones only (rotation about the Lid bone's local X: 0 = open, +160 = closed)
act = bpy.data.actions.new('Blink'); act.use_fake_user = True; rig.animation_data.action = act
act.use_frame_range = True; act.frame_start = 0; act.frame_end = 8
# keyed every frame (a per-component quaternion lerp would short-cut a 160 degree swing)
for f, ang in {0: 0, 1: 53, 2: 107, 3: 160, 4: 160, 5: 120, 6: 80, 7: 40, 8: 0}.items():
    for s in 'LR':
        pb = rig.pose.bones['Lid' + s]
        pb.rotation_quaternion = Quaternion((1, 0, 0), math.radians(ang))
        pb.keyframe_insert('rotation_quaternion', frame=f, group=pb.name)
for fc in act.fcurves:
    for kp in fc.keyframe_points: kp.interpolation = 'LINEAR'

rig.animation_data.action = None
for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)

ACTIONS = ['Idle', 'Run', 'Jump', 'Fall', 'Land', 'Skid', 'Crouch', 'GroundPound', 'WallJump', 'Win', 'Hit', 'Blink']
for a in bpy.data.actions:
    print('ACTION %-12s %s' % (a.name, tuple(a.frame_range)))

def set_action(name):
    a = bpy.data.actions[name]
    rig.animation_data.action = a
    if hasattr(rig.animation_data, 'action_slot') and len(a.slots): rig.animation_data.action_slot = a.slots[0]

# ---------------------------------------------------------------- previews
if 'norender' not in ARGS:
    cam, ground = setup_render(512)
    rig.hide_render = True
    vis = {o.name: o for o in face_objs}
    vis['MouthNeutral'].hide_render = True; vis['MouthO'].hide_render = True
    shoot(cam, os.path.join(PREV_DIR, 'hero.png'), (0, 0, .52), 2.9, az=-28, el=10)
    if 'full' in ARGS or 'sheet' in ARGS:
        shoot(cam, os.path.join(PREV_DIR, 'hero_front.png'), (0, 0, .55), 2.9, az=0, el=4)
        shoot(cam, os.path.join(PREV_DIR, 'hero_side.png'), (0, 0, .55), 2.9, az=-90, el=4)
        shoot(cam, os.path.join(PREV_DIR, 'hero_back.png'), (0, 0, .55), 2.9, az=160, el=10)
        # face variants
        for show in ('MouthNeutral', 'MouthO'):
            for m in ('MouthSmile', 'MouthNeutral', 'MouthO'): vis[m].hide_render = (m != show)
            shoot(cam, os.path.join(PREV_DIR, 'hero_%s.png' % show), (0, 0, .62), 1.6, az=-15, el=6)
        for m in ('MouthSmile', 'MouthNeutral', 'MouthO'): vis[m].hide_render = (m != 'MouthSmile')
        set_action('Blink')
        for fr, tag in ((2, 'half'), (3, 'closed')):
            bpy.context.scene.frame_set(fr)
            shoot(cam, os.path.join(PREV_DIR, 'hero_blink_%s.png' % tag), (0, 0, .62), 1.6, az=-15, el=6)
        # contact sheet (middle frame of each action)
        bpy.context.scene.render.resolution_x = bpy.context.scene.render.resolution_y = 320
        tiles = []
        for name in ACTIONS:
            for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
            set_action(name)
            a = bpy.data.actions[name]
            mid = int(round((a.frame_range[0] + a.frame_range[1]) / 2))
            bpy.context.scene.frame_set(mid)
            pth = os.path.join(PREV_DIR, 'tmp_act_%s.png' % name)
            shoot(cam, pth, (0, 0, .58), 3.1, az=-28, el=8)
            tiles.append((name, mid, pth))
        rig.animation_data.action = None
        script = ("from PIL import Image, ImageDraw\nimport sys\n"
                  "t=%r\nW=320;cols=4;rows=(len(t)+cols-1)//cols\nim=Image.new('RGB',(W*cols,W*rows),'white')\n"
                  "d=ImageDraw.Draw(im)\nfor i,(n,f,p) in enumerate(t):\n x,y=(i%%cols)*W,(i//cols)*W\n"
                  " im.paste(Image.open(p).convert('RGB'),(x,y)); d.text((x+6,y+6),'%%s  f%%d'%%(n,f),fill=(0,0,0))\n"
                  "im.save(%r)\n") % (tiles, os.path.join(PREV_DIR, 'hero_actions.png'))
        subprocess.run(['/usr/bin/python3', '-c', script], check=True)
        for _, _, p in tiles: os.remove(p)
        print('SHEET', os.path.join(PREV_DIR, 'hero_actions.png'))
    for o in ('Cam', 'Key', 'Fill', 'Rim'):
        bpy.data.objects.remove(bpy.data.objects[o])

# ---------------------------------------------------------------- export
bpy.context.scene.frame_set(0)
rig.animation_data.action = None
for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
export_fbx(os.path.join(OUT_DIR, 'Hero.fbx'), [rig, body] + face_objs)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PREV_DIR, 'hero.blend'))
