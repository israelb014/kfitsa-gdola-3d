# Builds Assets/Art/Hero/Hero.fbx: the hero "צוקי ציקי" from the CC0 Quaternius Universal Animation Library mannequin.
# Bone names, hierarchy and T-pose stay as in the source so Unity's Humanoid retargeting plays the library's clips;
# bone lengths change to chibi proportions (Humanoid tolerates that).
# Usage: blender -b --factory-startup --python tools/blender/make_hero.py -- <UAL_Unity.fbx> <out.fbx> <preview_dir>
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

args = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, PREV = args[0], args[1], args[2]
os.makedirs(os.path.dirname(OUT), exist_ok=True); os.makedirs(PREV, exist_ok=True)

PALETTE = {  # sRGB, sampled from the 2D sprites
    'Hero_Skin': 'ffe0b1', 'Hero_Shirt': '2ecc71', 'Hero_Pants': '3499dd', 'Hero_Belt': 'a5703f',
    'Hero_Shoes': 'b9834d', 'Hero_Sole': '6c584a', 'Hero_Hair': 'c48a51', 'Hero_EyeWhite': 'ffffff',
    'Hero_Pupil': '4a3b30', 'Hero_Mouth': '7a3434', 'Hero_Brow': '9a6a3c',
}
ORDER = list(PALETTE)

def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c] + [1]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
for o in list(bpy.data.objects):
    if o.type not in ('ARMATURE', 'MESH') or (o.type == 'MESH' and o.name != 'Mannequin'):
        bpy.data.objects.remove(o)
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
src = bpy.data.objects['Mannequin']
mats = {}
for n, hx in PALETTE.items():
    m = bpy.data.materials.new(n); m.use_nodes = True
    m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = lin(hx)
    m.diffuse_color = lin(hx); mats[n] = m
scene = bpy.context.scene
def activate(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o

# ---------- 1. chibi skeleton: per-bone scale (thickness x, length y, thickness z) ----------
SCALE = {
    'DEF-hips': (1.4, .8, 1.45), 'DEF-spine.001': (1.4, .8, 1.45), 'DEF-spine.002': (1.4, .8, 1.45),
    'DEF-spine.003': (1.35, .8, 1.4), 'DEF-neck': (1.25, .45, 1.25), 'DEF-head': (2.75, 1.95, 2.25),
    'DEF-shoulder.L': (1.3, 1.0, 1.3), 'DEF-upper_arm.L': (1.5, .72, 1.5), 'DEF-forearm.L': (1.5, .72, 1.5),
    'DEF-hand.L': (1.65, 1.65, 1.65),
    'DEF-thigh.L': (1.65, .5, 1.65), 'DEF-shin.L': (1.65, .5, 1.65), 'DEF-foot.L': (1.7, 1.35, 1.7),
}
for k in list(SCALE):
    if k.endswith('.L'): SCALE[k[:-2] + '.R'] = SCALE[k]
A = rig.data
T = {}
def xform(b):
    if b.name in T: return T[b.name]
    pT = xform(b.parent) if b.parent else None
    s = SCALE.get(b.name)
    if s is None: s = T[b.parent.name][3] if b.parent and b.parent.name in T else (1, 1, 1)
    M = b.matrix_local.to_3x3()
    L = M @ Matrix.Diagonal(Vector(s)) @ M.inverted()
    oh = b.head_local.copy(); nh = (pT[0] + pT[1] @ (oh - pT[2])) if pT else oh
    T[b.name] = (nh, L, oh, s)
    return T[b.name]
for b in A.bones: xform(b)
def apply_T(name, v):
    nh, L, oh, _ = T[name]; return nh + L @ (v - oh)

# deform the source mesh with these transforms (linear blend in armature space)
toA = rig.matrix_world.inverted() @ src.matrix_world; fromA = toA.inverted()
gname = {g.index: g.name for g in src.vertex_groups}
for v in src.data.vertices:
    p = toA @ v.co; acc = Vector(); tw = 0
    for g in v.groups:
        n = gname[g.group]
        if n in T and g.weight > 0: acc += apply_T(n, p) * g.weight; tw += g.weight
    if tw > 0: v.co = fromA @ (acc / tw)
activate(rig); bpy.ops.object.mode_set(mode='EDIT')
for eb in A.edit_bones:
    nh, L, oh, _ = T[eb.name]; tail = A.bones[eb.name].tail_local
    roll = eb.roll; eb.head = nh; eb.tail = apply_T(eb.name, tail); eb.roll = roll
bpy.ops.object.mode_set(mode='OBJECT')

# ---------- 2. one smooth skin: voxel remesh, decimate, transfer weights ----------
activate(src); bpy.ops.object.duplicate(); body = bpy.context.object; body.name = 'Hero'
for m in list(body.modifiers): body.modifiers.remove(m)
body.vertex_groups.clear()
r = body.modifiers.new('r', 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = .0085; r.adaptivity = 0
bpy.ops.object.modifier_apply(modifier='r')
s = body.modifiers.new('s', 'SMOOTH'); s.factor = .5; s.iterations = 4; bpy.ops.object.modifier_apply(modifier='s')
d = body.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, 11000 / max(1, len(body.data.polygons))); bpy.ops.object.modifier_apply(modifier='d')
dt = body.modifiers.new('dt', 'DATA_TRANSFER'); dt.object = src
dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}; dt.vert_mapping = 'POLYINTERP_NEAREST'
bpy.ops.object.datalayout_transfer(modifier='dt'); bpy.ops.object.modifier_apply(modifier='dt')
body.parent = rig
am = body.modifiers.new('Armature', 'ARMATURE'); am.object = rig
bpy.data.objects.remove(src)

# ---------- 3. material regions ----------
bw = body.matrix_world
def bone_z(n, tail=False): return (rig.matrix_world @ (A.bones[n].tail_local if tail else A.bones[n].head_local)).z
WAIST = bone_z('DEF-spine.001') + .01
ANKLE = bone_z('DEF-foot.L'); KNEE = bone_z('DEF-shin.L')
SLEEVE_X = abs((rig.matrix_world @ A.bones['DEF-upper_arm.L'].head_local).x) + .55 * A.bones['DEF-upper_arm.L'].length
body.data.materials.clear()
for n in ORDER: body.data.materials.append(mats[n])
I = {n: i for i, n in enumerate(ORDER)}
vg = {g.index: g.name for g in body.vertex_groups}
me = body.data
for poly in me.polygons:
    acc = {}
    for vi in poly.vertices:
        for g in me.vertices[vi].groups: acc[vg[g.group]] = acc.get(vg[g.group], 0) + g.weight
    top = max(acc, key=acc.get) if acc else 'DEF-hips'
    c = bw @ poly.center
    if top in ('DEF-head', 'DEF-neck'): reg = 'Hero_Skin'
    elif 'upper_arm' in top: reg = 'Hero_Shirt' if abs(c.x) < SLEEVE_X else 'Hero_Skin'
    elif any(k in top for k in ('forearm', 'hand', 'f_', 'thumb')): reg = 'Hero_Skin'
    elif any(k in top for k in ('spine', 'shoulder', 'hips', 'thigh', 'shin', 'foot', 'toe')):
        if c.z > WAIST + .035: reg = 'Hero_Shirt'
        elif c.z > WAIST - .015: reg = 'Hero_Belt'
        elif c.z > ANKLE + .045: reg = 'Hero_Pants'
        elif c.z > .03: reg = 'Hero_Shoes'
        else: reg = 'Hero_Sole'
    else: reg = 'Hero_Skin'
    poly.material_index = I[reg]; poly.use_smooth = True

# smooth the region borders: neighbour majority vote removes islands and jagged edges left by the remesh
from collections import Counter, defaultdict
edge_faces = defaultdict(list)
for poly in me.polygons:
    for ek in poly.edge_keys: edge_faces[ek].append(poly.index)
nbrs = [set() for _ in me.polygons]
for fl in edge_faces.values():
    for a in fl:
        for b in fl:
            if a != b: nbrs[a].add(b)
for it in range(6):
    cur = [p.material_index for p in me.polygons]
    for poly in me.polygons:
        c = Counter(cur[n] for n in nbrs[poly.index]); c[cur[poly.index]] += 1
        m, k = c.most_common(1)[0]
        if m != cur[poly.index] and k >= 3: poly.material_index = m

# ---------- 4. head measurements (rest pose) ----------
bm = bmesh.new(); bm.from_mesh(me); bm.transform(bw); bvh = BVHTree.FromBMesh(bm)
hi = body.vertex_groups['DEF-head'].index
hp = [bw @ v.co for v in me.vertices if any(g.group == hi and g.weight > .6 for g in v.groups)]
HTOP = max(p.z for p in hp); HBOT = min(p.z for p in hp); H = HTOP - HBOT
HX = max(abs(p.x) for p in hp); HYF = max(p.y for p in hp); HYB = min(p.y for p in hp); D = HYF - HYB
HC = Vector((0, (HYF + HYB) / 2, (HTOP + HBOT) / 2))
print('HEAD h=%.3f w=%.3f d=%.3f top=%.3f' % (H, 2 * HX, D, HTOP))
def surface(x, z):
    loc, nrm, _, _ = bvh.ray_cast(Vector((x, HYF + 1, z)), Vector((0, -1, 0)))
    if nrm.y < 0: nrm = -nrm          # face normals can come out flipped after the remesh
    return loc, nrm

parts = []
def to_obj(name, b, mat):
    m = bpy.data.meshes.new(name); b.to_mesh(m); b.free()
    o = bpy.data.objects.new(name, m); scene.collection.objects.link(o); m.materials.append(mats[mat])
    for p in m.polygons: p.use_smooth = True
    parts.append(o); return o
def ell(b, c, r, R=Matrix.Identity(3), u=24, v=14):
    t = bmesh.new(); bmesh.ops.create_uvsphere(t, u_segments=u, v_segments=v, radius=1)
    for q in t.verts: q.co = c + R @ Vector((q.co.x * r[0], q.co.y * r[1], q.co.z * r[2]))
    m = bpy.data.meshes.new('t'); t.to_mesh(m); t.free(); b.from_mesh(m); bpy.data.meshes.remove(m); return b
def cone(b, base, tip, rad, seg=14):
    t = bmesh.new(); bmesh.ops.create_cone(t, cap_ends=True, segments=seg, radius1=rad, radius2=rad * .05, depth=1)
    dv = tip - base; z = dv.normalized()
    x = z.cross(Vector((1, 0, 0)) if abs(z.x) < .9 else Vector((0, 1, 0))).normalized(); y = z.cross(x)
    R = Matrix((x, y, z)).transposed()
    for q in t.verts: q.co = base + R @ Vector((q.co.x, q.co.y, (q.co.z + .5) * dv.length))
    m = bpy.data.meshes.new('t'); t.to_mesh(m); t.free(); b.from_mesh(m); bpy.data.meshes.remove(m)
def facing(n):
    y = n.normalized(); x = Vector((0, 0, 1)).cross(y)
    if x.length < 1e-4: x = Vector((1, 0, 0))
    x.normalize(); z = y.cross(x); return Matrix((x, y, z)).transposed()

# ---------- 5. hair: cap + one big swept quiff, fused by voxel remesh ----------
hb = bmesh.new()
P = lambda x, y, z: HC + Vector((x * HX, y * D / 2, z * H / 2))   # head-relative coordinates
ell(hb, P(0, -.2, .42), (HX * 1.07, D / 2 * 1.02, H * .4))          # skull cap, set back so the face stays clear
for sx in (-1, 1): ell(hb, P(sx * .78, -.25, .2), (HX * .34, D * .34, H * .26))   # side volume above the ears
ell(hb, P(0, -.62, .05), (HX * .8, D * .25, H * .3))                 # back
ell(hb, P(0, -.7, -.32), (HX * .74, D * .2, H * .26))                # nape: no bald patch at the back
for sx in (-1, 1): ell(hb, P(sx * .62, -.55, -.12), (HX * .3, D * .22, H * .26))
# quiff: a ridge of overlapping cones rising from the crown to a single point above the forehead
for (bx, by, bz), (tx, ty, tz), rr in [
        ((0, -.15, .45), (.12, 1.0, 1.62), .95), ((-.25, -.4, .4), (.02, .8, 1.42), .72),
        ((.28, -.35, .4), (.2, .85, 1.42), .72), ((0, -.65, .2), (.08, .45, 1.3), .75),
        ((0, .3, .55), (.12, 1.05, 1.58), .5)]:
    cone(hb, P(bx, by, bz), P(tx, ty, tz), rr * HX)
# fringe line on the forehead
for fx in (-.62, -.3, .02, .34, .62):
    cone(hb, P(fx, .25, .62), P(fx * 1.1 - .05, .9, .3), .2 * HX, 10)
hair = to_obj('Hair', hb, 'Hero_Hair'); activate(hair)
r = hair.modifiers.new('r', 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = .012; bpy.ops.object.modifier_apply(modifier='r')
s = hair.modifiers.new('s', 'SMOOTH'); s.factor = .7; s.iterations = 5; bpy.ops.object.modifier_apply(modifier='s')
d = hair.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, 2400 / max(1, len(hair.data.polygons))); bpy.ops.object.modifier_apply(modifier='d')
for p in hair.data.polygons: p.use_smooth = True

# ---------- 6. face ----------
EZ = HC.z - .06 * H; EX = HX * .36
for sx in (-1, 1):
    loc, n = surface(sx * EX, EZ); R = facing(Vector((n.x * .5, n.y, n.z * .2)))
    to_obj('EyeW', ell(bmesh.new(), loc + R @ Vector((0, -.004, 0)), (HX * .15, .016, H * .12), R, 20, 12), 'Hero_EyeWhite')
    pc = loc + R @ Vector((-sx * HX * .02, .014, -.004))
    to_obj('Pupil', ell(bmesh.new(), pc, (HX * .085, .012, H * .085), R, 16, 10), 'Hero_Pupil')
    to_obj('Glint', ell(bmesh.new(), pc + R @ Vector((-sx * HX * .03, .012, H * .035)), (HX * .03, .005, H * .03), R, 10, 6), 'Hero_EyeWhite')
    loc, n = surface(sx * EX * 1.08, EZ + .2 * H)
    R2 = facing(n) @ Matrix.Rotation(sx * .2, 3, 'Y')
    to_obj('Brow', ell(bmesh.new(), loc + R2 @ Vector((0, .004, 0)), (HX * .17, .012, H * .032), R2, 16, 8), 'Hero_Brow')
loc, n = surface(0, EZ - .13 * H)
to_obj('Nose', ell(bmesh.new(), loc - n * .004, (HX * .09, .028, H * .06), facing(n), 14, 10), 'Hero_Skin')
mb = bmesh.new(); ring = []
for i in range(15):
    a = math.pi * (1.12 + .76 * i / 14)
    x = math.cos(a) * HX * .27; z = EZ - .22 * H + math.sin(a) * H * .09 + H * .08
    l2, n2 = surface(x, z); R = facing(n2); w = H * (.012 + .012 * math.sin(math.pi * i / 14))
    ring.append((mb.verts.new(l2 + n2 * .003 - R @ Vector((0, 0, w))), mb.verts.new(l2 + n2 * .003 + R @ Vector((0, 0, w))),
                 mb.verts.new(l2 - n2 * .004)))
for a, b in zip(ring, ring[1:]):
    mb.faces.new((a[0], b[0], b[1], a[1])); mb.faces.new((a[1], b[1], b[2], a[2])); mb.faces.new((a[2], b[2], b[0], a[0]))
to_obj('Mouth', mb, 'Hero_Mouth')

# ---------- 7. bind accessories to the head and join ----------
for o in parts:
    g = o.vertex_groups.new(name='DEF-head'); g.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
bpy.ops.object.select_all(action='DESELECT')
for o in parts: o.select_set(True)
body.select_set(True); bpy.context.view_layer.objects.active = body; bpy.ops.object.join()
tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
z = [(bw @ v.co).z for v in body.data.vertices]
print('TRIS', tris, 'HEIGHT %.3f' % (max(z) - min(z)), 'MATERIALS', [m.name for m in body.data.materials])

# ---------- 8. previews ----------
scene.render.engine = 'BLENDER_WORKBENCH'
sh = scene.display.shading
sh.light = 'STUDIO'; sh.color_type = 'MATERIAL'; sh.show_cavity = False; sh.show_object_outline = True
sh.background_type = 'VIEWPORT'; sh.background_color = (.93, .95, 1)
w = bpy.data.worlds.new('W'); scene.world = w; w.color = (.85, .9, 1); sh.background_type = 'WORLD'
scene.render.resolution_x = scene.render.resolution_y = 800
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); scene.collection.objects.link(cam); scene.camera = cam
cam.data.lens = 70
hgt = max(z) - min(z)
def shot(name, az, el=6, dist=None, target=None):
    target = target or Vector((0, 0, hgt * .5)); dist = dist or hgt * 3.4
    a, e = math.radians(az), math.radians(el)
    cam.location = target + Vector((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(PREV, name + '.png'); bpy.ops.render.render(write_still=True)
shot('front', 0); shot('three_quarter', 35); shot('side', 90); shot('back', 200)
shot('face', 20, 4, H * 4.2, Vector((0, 0, HC.z + .1 * H)))
acts = {a.name.split('|')[-1]: a for a in bpy.data.actions}
rig.animation_data_create()
for clip, frame in (('Jog_Fwd_Loop', 8), ('Jump_Loop', 5), ('Punch_Cross', 10), ('Crouch_Idle_Loop', 5)):
    a = next((v for k, v in acts.items() if k.endswith(clip)), None)
    if not a: continue
    rig.animation_data.action = a
    if hasattr(rig.animation_data, 'action_slot') and len(a.slots): rig.animation_data.action_slot = a.slots[0]
    scene.frame_set(int(a.frame_range[0]) + frame); shot('pose_' + clip, 30)
print('NOTE: posed previews apply source-rig clips directly (no retarget), so limb lengths look stretched there.')
rig.animation_data.action = None
for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
scene.frame_set(0)

# ---------- 9. export ----------
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); body.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                         bake_anim=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', path_mode='STRIP')
print('EXPORTED', OUT)
