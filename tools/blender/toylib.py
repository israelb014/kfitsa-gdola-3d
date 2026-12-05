# Shared helpers for the toy-style character scripts (make_hero2.py, make_enemies.py, make_props.py).
# Run inside Blender 4.5:  blender -b --factory-startup --python-exit-code 1 -P tools/blender/<script>.py
# Conventions: Blender units = metres, Z up, characters face -Y, origin at the bottom centre, 30 fps.
import bpy, bmesh, math, os
from mathutils import Vector, Matrix, Quaternion, Euler
from mathutils.bvhtree import BVHTree

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT_DIR = os.path.join(ROOT, 'Assets', 'Art', 'Chars')
PREV_DIR = os.path.join(ROOT, '_work', 'chars')
os.makedirs(OUT_DIR, exist_ok=True); os.makedirs(PREV_DIR, exist_ok=True)
FPS = 30


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _MATS.clear()
    sc = bpy.context.scene
    sc.render.fps = FPS; sc.render.fps_base = 1
    sc.unit_settings.system = 'METRIC'; sc.unit_settings.scale_length = 1
    return sc


# ---------------------------------------------------------------- materials
def lin(h):
    h = h.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c] + [1]


_MATS = {}
def mat(name, hexcol, rough=.38, coat=.25, emit=0.0, spec=.5):
    """Simple glossy principled material (no textures). emit>0 adds emission of the same colour."""
    if name in _MATS: return _MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    p = m.node_tree.nodes['Principled BSDF']; col = lin(hexcol)
    p.inputs['Base Color'].default_value = col
    p.inputs['Roughness'].default_value = rough
    p.inputs['Specular IOR Level'].default_value = spec
    p.inputs['Coat Weight'].default_value = coat
    p.inputs['Coat Roughness'].default_value = .2
    if emit > 0:
        p.inputs['Emission Color'].default_value = col
        p.inputs['Emission Strength'].default_value = emit
    m.diffuse_color = col; m.roughness = rough
    _MATS[name] = m
    return m


# ---------------------------------------------------------------- geometry
def frame(fwd, up=Vector((0, 0, 1))):
    """3x3 matrix whose local -Y points along fwd (outward) and local Z is as close to `up` as possible."""
    y = -Vector(fwd).normalized()
    up = Vector(up)
    if abs(y.dot(up.normalized())) > .999: up = Vector((0, 1, 0)) if abs(y.z) > .9 else Vector((0, 0, 1))
    x = y.cross(up).normalized()
    if x.length < 1e-6: x = Vector((1, 0, 0))
    z = x.cross(y).normalized()
    return Matrix((x, y, z)).transposed()


def rot_to(a, b):
    """3x3 matrix whose local Z axis points from a to b."""
    d = (Vector(b) - Vector(a)).normalized()
    return d.to_track_quat('Z', 'Y').to_matrix()


def sph(az, el):
    """Unit direction from azimuth (deg, 0 = front (-Y), +90 = character's left (+X)) and elevation (deg)."""
    a, e = math.radians(az), math.radians(el)
    return Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))


def new_obj(name, bm, mats, smooth=True):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    if smooth:
        for p in me.polygons: p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def _quadsphere(bm, cuts):
    """Equal-angle cube sphere of radius 1 into bm; returns its verts."""
    res = bmesh.ops.create_cube(bm, size=2)
    verts = res['verts']
    if cuts:
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.subdivide_edges(bm, edges=edges, cuts=cuts, use_grid_fill=True)
    verts = list(bm.verts)
    for v in verts:
        c = v.co
        w = Vector((math.tan(max(-1, min(1, c.x)) * math.pi / 4), math.tan(max(-1, min(1, c.y)) * math.pi / 4),
                    math.tan(max(-1, min(1, c.z)) * math.pi / 4)))
        v.co = w.normalized()
    return verts


def blob(name, center, radii, mats, cuts=2, rot=None, deform=None, mat_fn=None):
    """Ellipsoid (smooth quad sphere). deform(p_unit)->Vector maps the unit sphere point before scaling.
    mat_fn(p_unit)->material index per face (by face centre)."""
    bm = bmesh.new(); verts = _quadsphere(bm, cuts)
    R = rot if rot is not None else Matrix.Identity(3)
    if mat_fn:
        for f in bm.faces:
            f.material_index = mat_fn(f.calc_center_median().normalized())
    for v in verts:
        p = v.co.copy()
        if deform: p = deform(p)
        v.co = Vector(center) + R @ Vector((p.x * radii[0], p.y * radii[1], p.z * radii[2]))
    return new_obj(name, bm, mats if isinstance(mats, (list, tuple)) else [mats])


def capsule(name, a, b, r, mats, cuts=2, r2=None):
    """Pill from point a to point b with radius r (ellipsoid along the segment). r2: radius across the 2nd axis."""
    a, b = Vector(a), Vector(b)
    L = (b - a).length
    return blob(name, (a + b) / 2, (r, r2 or r, L / 2 + r), mats, cuts, rot_to(a, b))


def join(objs, name=None):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    if name: o.name = name; o.data.name = name
    return o


def activate(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o


def apply_subsurf(o, levels=1):
    if levels <= 0: return
    activate(o)
    m = o.modifiers.new('Subsurf', 'SUBSURF'); m.levels = m.render_levels = levels
    m.uv_smooth = 'NONE'
    bpy.ops.object.modifier_move_to_index(modifier='Subsurf', index=0)
    bpy.ops.object.modifier_apply(modifier='Subsurf')


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


class Surface:
    """Ray-cast helper over a (closed) mesh: point on the surface seen from `center` along a direction."""
    def __init__(self, ob, center):
        dg = bpy.context.evaluated_depsgraph_get()
        ev = ob.evaluated_get(dg)
        me = ev.to_mesh()
        mw = ob.matrix_world
        self.verts = [mw @ v.co for v in me.vertices]
        self.polys = [tuple(p.vertices) for p in me.polygons]
        ev.to_mesh_clear()
        self.bvh = BVHTree.FromPolygons(self.verts, self.polys)
        self.c = Vector(center)

    def hit(self, d, origin=None):
        o = Vector(origin) if origin is not None else self.c
        d = Vector(d).normalized()
        # cast from outside back towards the origin so we get the outermost surface
        far = o + d * 5
        loc, n, i, dist = self.bvh.ray_cast(far, -d)
        if loc is None: raise RuntimeError('surface miss %s' % (d,))
        return loc, n.normalized()

    def at(self, az, el): return self.hit(sph(az, el))


def disc_grid(n, square=0.0):
    """(n+1)x(n+1) grid of points in the unit disc (all-quad), optional squareness 0..1."""
    pts = {}
    for i in range(n + 1):
        for j in range(n + 1):
            x = -1 + 2 * i / n; y = -1 + 2 * j / n
            dx = x * math.sqrt(max(0, 1 - y * y / 2)); dy = y * math.sqrt(max(0, 1 - x * x / 2))
            pts[i, j] = (dx * (1 - square) + x * square * .92, dy * (1 - square) + y * square * .92)
    return pts


def surface_patch(name, surf, center_dir, size_deg, mats, n=6, square=0.0, offset=.004, thick=.012,
                  shape=None, up=Vector((0, 0, 1)), conform=True, bulge=0.0, bottom=False, sides=True):
    """A thick decal that hugs `surf`: all-quad disc grid mapped onto the surface around center_dir.
    size_deg = (half width, half height) in degrees. shape(x, y)->(x, y) remaps unit-disc coords.
    bulge raises the middle (pillow). Returns object; boundary loop points stored in ob['rim']."""
    F = frame(center_dir, up)
    xa, ya = F.col[0], F.col[2]; f = Vector(center_dir).normalized()
    g = disc_grid(n, square)
    bm = bmesh.new(); top = {}; bot = {}
    tw, th = math.tan(math.radians(size_deg[0])), math.tan(math.radians(size_deg[1]))
    for k, (x, y) in g.items():
        if shape: x, y = shape(x, y)
        d = f + xa * (x * tw) + ya * (y * th)
        p, nn = surf.hit(d)
        r2 = min(1, x * x + y * y)
        b = bulge * (1 - r2) ** .7
        top[k] = bm.verts.new(p + nn * (offset + b))
        bot[k] = bm.verts.new(p + nn * (offset - thick))
    for i in range(n):
        for j in range(n):
            bm.faces.new((top[i, j], top[i + 1, j], top[i + 1, j + 1], top[i, j + 1]))
            if bottom: bm.faces.new((bot[i, j + 1], bot[i + 1, j + 1], bot[i + 1, j], bot[i, j]))
    ring = [(i, 0) for i in range(n)] + [(n, j) for j in range(n)] + [(i, n) for i in range(n, 0, -1)] + \
           [(0, j) for j in range(n, 0, -1)]
    if sides:
        for a, b in zip(ring, ring[1:] + ring[:1]):
            bm.faces.new((top[b], top[a], bot[a], bot[b]))
    for v in list(bm.verts):
        if not v.link_faces: bm.verts.remove(v)
    rim = [tuple(top[k].co) for k in ring]
    ob = new_obj(name, bm, mats if isinstance(mats, (list, tuple)) else [mats])
    ob['rim'] = [c for p in rim for c in p]
    return ob


def tube(name, pts, r, mats, sides=4, closed=True, normals=None):
    """Tube through points (closed loop). normals: optional per-point outward hint for ring orientation."""
    bm = bmesh.new(); rings = []
    N = len(pts); pts = [Vector(p) for p in pts]
    for i, p in enumerate(pts):
        t = (pts[(i + 1) % N] - pts[i - 1]).normalized()
        h = Vector(normals[i]) if normals else Vector((0, 0, 1))
        a = t.cross(h).normalized(); b = t.cross(a).normalized()
        ring = []
        for s in range(sides):
            ang = 2 * math.pi * (s + .5) / sides
            ring.append(bm.verts.new(p + (a * math.cos(ang) + b * math.sin(ang)) * r))
        rings.append(ring)
    M = N if closed else N - 1
    for i in range(M):
        r0, r1 = rings[i], rings[(i + 1) % N]
        for s in range(sides):
            bm.faces.new((r0[s], r0[(s + 1) % sides], r1[(s + 1) % sides], r1[s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return new_obj(name, bm, mats if isinstance(mats, (list, tuple)) else [mats])


def outline_patch(name, surf, center, u, v, outline, mats, offset=.004, thick=.006, rings=3, lift=0.0, K=16):
    """Flat-ish decal from a 2D outline function outline(t in 0..1) -> (x, y) in the tangent plane (u, v)
    around surface point `center`; filled with concentric quad rings + a centre fan. Projected onto surf."""
    bm = bmesh.new()
    def place(x, y, off):
        q = Vector(center) + Vector(u) * x + Vector(v) * y
        p, nn = surf.hit(q - surf.c)
        return p + nn * off
    out = [outline(k / K) for k in range(K)]
    cx = sum(p[0] for p in out) / K; cy = sum(p[1] for p in out) / K
    top_rings = []; bot_rings = []
    for r in range(rings, 0, -1):
        s = r / rings
        tr = []; br = []
        for (x, y) in out:
            px, py = cx + (x - cx) * s, cy + (y - cy) * s
            l = lift * (1 - s * s)
            tr.append(bm.verts.new(place(px, py, offset + l)))
            if r == rings: br.append(bm.verts.new(place(px, py, offset - thick)))
        top_rings.append(tr)
        if br: bot_rings = br
    ct = bm.verts.new(place(cx, cy, offset + lift))
    for a, b in zip(top_rings, top_rings[1:]):
        for k in range(K):
            bm.faces.new((a[k], a[(k + 1) % K], b[(k + 1) % K], b[k]))
    last = top_rings[-1]
    for k in range(0, K, 2):  # quads around the centre
        bm.faces.new((ct, last[k], last[(k + 1) % K], last[(k + 2) % K]))
    o = top_rings[0]
    for k in range(K):
        bm.faces.new((o[(k + 1) % K], o[k], bot_rings[k], bot_rings[(k + 1) % K]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return new_obj(name, bm, mats if isinstance(mats, (list, tuple)) else [mats])


# ---------------------------------------------------------------- rig
def armature(bones, name='Armature'):
    """bones: list of (name, head, tail, parent or None[, roll_align_vector]). Returns the armature object."""
    arm = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(rig)
    activate(rig); bpy.ops.object.mode_set(mode='EDIT')
    for b in bones:
        eb = arm.edit_bones.new(b[0]); eb.head = b[1]; eb.tail = b[2]
        if len(b) > 4 and b[4] is not None: eb.align_roll(Vector(b[4]))
        eb.use_deform = True
    for b in bones:
        if b[3]: arm.edit_bones[b[0]].parent = arm.edit_bones[b[3]]; arm.edit_bones[b[0]].use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
    rig.show_in_front = True
    for pb in rig.pose.bones: pb.rotation_mode = 'QUATERNION'
    return rig


def set_group(ob, weights):
    """weights: dict bone -> float, or callable(world_co)->dict. Adds vertex groups."""
    groups = {}
    for v in ob.data.vertices:
        w = weights(ob.matrix_world @ v.co) if callable(weights) else weights
        for bn, x in w.items():
            if x <= 0: continue
            if bn not in groups: groups[bn] = ob.vertex_groups.get(bn) or ob.vertex_groups.new(name=bn)
            groups[bn].add([v.index], x, 'REPLACE')


def skin(ob, rig):
    mw = ob.matrix_world.copy()
    ob.parent = rig; ob.matrix_world = mw
    m = ob.modifiers.new('Armature', 'ARMATURE'); m.object = rig


def bone_parent(ob, rig, bone):
    """Rigid child of a bone (exported to FBX as a child node of that bone)."""
    mw = ob.matrix_world.copy()
    ob.parent = rig; ob.parent_type = 'BONE'; ob.parent_bone = bone
    bpy.context.view_layer.update()
    ob.matrix_world = mw


def set_origin(ob, point):
    """Move object origin to world point without moving geometry."""
    p = Vector(point)
    local = ob.matrix_world.inverted() @ p
    ob.data.transform(Matrix.Translation(-local))
    ob.matrix_world = ob.matrix_world @ Matrix.Translation(local)


# ---------------------------------------------------------------- animation
class Animator:
    """Keys poses given in ARMATURE space: rot = (x, y, z) Euler degrees about armature axes (applied around the
    bone head), loc = armature-space offset. Every bone listed in `bones` gets keyed at every key."""
    def __init__(self, rig, bones=None, skip=()):
        self.rig = rig
        self.R = {b.name: b.matrix_local.to_3x3() for b in rig.data.bones}
        self.bones = [b for b in (bones or [b.name for b in rig.data.bones]) if b not in skip]
        if not rig.animation_data: rig.animation_data_create()
        self.prevq = {}

    def action(self, name, start, end, loop=False):
        act = bpy.data.actions.new(name); act.use_fake_user = True
        self.rig.animation_data.action = act
        act.use_frame_range = True; act.frame_start = start; act.frame_end = end
        act.use_cyclic = loop
        self.prevq = {}
        return act

    def pose(self, poses):
        for bn in self.bones:
            pb = self.rig.pose.bones[bn]
            rot, loc = poses.get(bn, ((0, 0, 0), (0, 0, 0)))
            R = self.R[bn]
            qa = Euler([math.radians(a) for a in rot], 'XYZ').to_quaternion()
            ql = (R.inverted() @ qa.to_matrix() @ R).to_quaternion()
            if bn in self.prevq: ql.make_compatible(self.prevq[bn])
            self.prevq[bn] = ql.copy()
            pb.rotation_quaternion = ql
            pb.location = R.inverted() @ Vector(loc)
            pb.scale = (1, 1, 1)

    def key(self, frame, poses, scale=None):
        self.pose(poses)
        for bn in self.bones:
            pb = self.rig.pose.bones[bn]
            if scale and bn in scale: pb.scale = scale[bn]
            pb.keyframe_insert('rotation_quaternion', frame=frame, group=bn)
            pb.keyframe_insert('location', frame=frame, group=bn)
            if scale is not None: pb.keyframe_insert('scale', frame=frame, group=bn)

    def bake(self, name, start, end, fn, loop=False, scale_fn=None):
        """fn(frame)->poses dict; keyed on every frame. For loops make fn(start) == fn(end)."""
        act = self.action(name, start, end, loop)
        for f in range(start, end + 1):
            self.key(f, fn(f), scale_fn(f) if scale_fn else None)
        for fc in act.fcurves:
            for kp in fc.keyframe_points: kp.interpolation = 'LINEAR'
        return act


def mirror(rot):
    """Mirror an armature-space Euler rotation across the YZ plane (L <-> R)."""
    return (rot[0], -rot[1], -rot[2])


def smooth(t): t = max(0., min(1., t)); return t * t * (3 - 2 * t)


def keys_interp(keys, f):
    """keys: list of (frame, value) with value a float or tuple; smoothstep interpolation between keys."""
    if f <= keys[0][0]: return keys[0][1]
    for (f0, v0), (f1, v1) in zip(keys, keys[1:]):
        if f0 <= f <= f1:
            t = smooth((f - f0) / (f1 - f0)) if f1 > f0 else 1
            if isinstance(v0, (tuple, list)): return tuple(a + (b - a) * t for a, b in zip(v0, v1))
            return v0 + (v1 - v0) * t
    return keys[-1][1]


def pose_interp(keys, f):
    """keys: list of (frame, poses) where poses = {bone: (rot, loc)}; smooth per-bone interpolation."""
    bones = set()
    for _, p in keys: bones |= set(p)
    out = {}
    for b in bones:
        rk = [(fr, p.get(b, ((0, 0, 0), (0, 0, 0)))[0]) for fr, p in keys]
        lk = [(fr, p.get(b, ((0, 0, 0), (0, 0, 0)))[1]) for fr, p in keys]
        out[b] = (keys_interp(rk, f), keys_interp(lk, f))
    return out


def finalize(parts, name, height, keep=()):
    """parts: list of (object, subsurf_level). Subdivides each part, joins them into one mesh `name`, then moves the
    result so its lowest point is at z=0 and scales it (about the origin) to `height`.
    keep: extra objects (not joined) that get the same normalisation. Returns (object, T) where T maps design-space
    points to final space (use it for bone positions)."""
    for o, lv in parts: apply_subsurf(o, lv)
    ob = join([o for o, _ in parts], name)
    objs = [ob] + list(keep)
    zs = [(o.matrix_world @ v.co).z for o in objs for v in o.data.vertices]
    z0 = min(zs); K = height / (max(zs) - z0)
    def T(p):
        p = Vector(p); return Vector((p.x * K, p.y * K, (p.z - z0) * K))
    for o in objs:
        mw = o.matrix_world.copy()
        o.data.transform(mw.to_3x3().to_4x4()); o.data.transform(Matrix.Scale(K, 4))
        o.matrix_world = Matrix.Translation(T(mw.translation))
    print('FINALIZE %s  K=%.4f  height=%.3f  tris=%d' % (name, K, height, tris(ob)))
    return ob, T


def set_action(rig, name):
    a = bpy.data.actions[name]
    for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    rig.animation_data.action = a
    if hasattr(rig.animation_data, 'action_slot') and len(a.slots): rig.animation_data.action_slot = a.slots[0]


def action_sheet(rig, actions, path, cam, target, dist, az=-30, el=8, res=320, frames=None):
    """Renders the middle frame (or frames[name]) of each action and tiles them into one PNG (needs system PIL)."""
    import subprocess
    sc = bpy.context.scene
    old = sc.render.resolution_x
    sc.render.resolution_x = sc.render.resolution_y = res
    tiles = []
    for name in actions:
        set_action(rig, name)
        a = bpy.data.actions[name]
        f = (frames or {}).get(name, int(round((a.frame_range[0] + a.frame_range[1]) / 2)))
        sc.frame_set(f)
        p = path[:-4] + '_tmp_%s.png' % name
        shoot(cam, p, target, dist, az, el)
        tiles.append((name, f, p))
    rig.animation_data.action = None
    for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    sc.frame_set(0)
    sc.render.resolution_x = sc.render.resolution_y = old
    script = ("from PIL import Image, ImageDraw\n"
              "t=%r\nW=%d;cols=min(4,len(t));rows=(len(t)+cols-1)//cols\nim=Image.new('RGB',(W*cols,W*rows),'white')\n"
              "d=ImageDraw.Draw(im)\nfor i,(n,f,p) in enumerate(t):\n x,y=(i%%cols)*W,(i//cols)*W\n"
              " im.paste(Image.open(p).convert('RGB'),(x,y)); d.text((x+6,y+6),'%%s  f%%d'%%(n,f),fill=(0,0,0))\n"
              "im.save(%r)\n") % (tiles, res, path)
    subprocess.run(['/usr/bin/python3', '-c', script], check=True)
    for _, _, p in tiles: os.remove(p)
    print('SHEET', path)


def cleanup_render():
    for n in ('Cam', 'Key', 'Fill', 'Rim'):
        if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n])


# ---------------------------------------------------------------- render
def setup_render(res=512, bg=.82):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE_NEXT'
    sc.render.resolution_x = sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.eevee.taa_render_samples = 48
    try:
        sc.eevee.use_shadows = True; sc.eevee.use_raytracing = False
    except Exception: pass
    sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'; sc.view_settings.exposure = -.3
    w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
    bgn = w.node_tree.nodes['Background']; bgn.inputs[0].default_value = (bg, bg, bg, 1); bgn.inputs[1].default_value = .5
    def area(name, loc, energy, size, color=(1, 1, 1)):
        L = bpy.data.lights.new(name, 'AREA'); L.energy = energy; L.size = size; L.color = color
        o = bpy.data.objects.new(name, L); sc.collection.objects.link(o); o.location = loc
        o.rotation_euler = (Vector((0, 0, .5)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        return o
    area('Key', (-2.2, -3.0, 3.2), 380, 3.0)
    area('Fill', (3.2, -2.2, 1.2), 160, 4.0, (.92, .95, 1))
    area('Rim', (1.5, 3.0, 2.6), 220, 2.0)
    g = None
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.lens = 60
    return cam, g


def shoot(cam, path, target, dist, az=30, el=12, ortho=None):
    """Camera looking at target from azimuth az (0 = front, + = character's left side), elevation el."""
    a, e = math.radians(az), math.radians(el)
    t = Vector(target)
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (t - cam.location).to_track_quat('-Z', 'Y').to_euler()
    if ortho:
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = ortho
    else:
        cam.data.type = 'PERSP'
    sc = bpy.context.scene
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print('RENDERED', path)


# ---------------------------------------------------------------- export
def export_fbx(path, objs, anim=True):
    """FBX export with the settings requested for Unity; takes are named after the action only (not 'Armature|X')."""
    import io_scene_fbx.export_fbx_bin as efb
    orig = efb.get_blenderID_name
    def name_only(bid):
        if isinstance(bid, (tuple, list)) and len(bid) == 2 and isinstance(bid[1], bpy.types.Action):
            return bid[1].name
        return orig(bid)
    efb.get_blenderID_name = name_only
    try:
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        kw = dict(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH', 'EMPTY'},
                  apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                  mesh_smooth_type='FACE', add_leaf_bones=False, use_armature_deform_only=True,
                  path_mode='STRIP', use_mesh_modifiers=True)
        if anim:
            kw.update(bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                      bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True,
                      bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
        else:
            kw.update(bake_anim=False)
        bpy.ops.export_scene.fbx(**kw)
    finally:
        efb.get_blenderID_name = orig
    print('EXPORTED', path)


# ---------------------------------------------------------------- face pieces
def ball_eye(tag, center, F, er, m_white, m_pupil, m_hi, pupil=(.62, .68), look=(0., 0.), cuts=2):
    """White eye ellipsoid (local -Y outward, frame F) + dark pupil wrapped onto its front + highlight.
    look = pupil offset as a fraction of the eye radius (x right, z up). Returns [eye, pupil]."""
    center = Vector(center)
    eye = blob('Eye' + tag, center, er, [m_white], cuts=cuts, rot=F)
    px, pz = look[0] * er[0], look[1] * er[2]
    pc = center + F @ Vector((px, -(er[1] - .01), pz))
    pr = (er[0] * pupil[0], .018, er[2] * pupil[1])
    pu = blob('Pupil' + tag, pc, pr, [m_pupil], cuts=1, rot=F)
    hi = blob('Hi' + tag, pc + F @ Vector((pr[0] * .38, -.012, pr[2] * .42)), (pr[0] * .32, .005, pr[2] * .3),
              [m_hi], cuts=0, rot=F)
    pupil_ob = join([pu, hi], 'Pupil' + tag)
    Fi = F.inverted()
    for v in pupil_ob.data.vertices:
        q = Fi @ (v.co - center)
        t = 1 - (q.x / er[0]) ** 2 - (q.z / er[2]) ** 2
        q.y += er[1] - er[1] * math.sqrt(max(t, .05))
        v.co = center + F @ q
    return [eye, pupil_ob]


def decal_eye(tag, surf, az, el, w, h, m_pupil, m_hi, bulge=.012, hi_side=1):
    """Black oval eye hugging the surface, with a highlight dot. Returns [eye, highlight]."""
    e = surface_patch('Eye' + tag, surf, sph(az, el), (w, h), [m_pupil], n=4, offset=.003, thick=.02, bulge=bulge)
    hi = surface_patch('Hi' + tag, surf, sph(az + hi_side * w * .35, el + h * .38), (w * .3, h * .24), [m_hi], n=2,
                       offset=.003 + bulge * .75, thick=.01, bulge=.002)
    return [e, hi]


def brow(tag, surf, a, b, r, m, off=.012):
    """Thick brow capsule between surface directions a=(az, el) and b=(az, el)."""
    pa, na = surf.at(*a); pb, nb = surf.at(*b)
    return capsule('Brow' + tag, pa + na * off, pb + nb * off, r, [m], cuts=1, r2=r * .75)
