# Re-imports FBX files into a fresh scene and prints objects, bones, takes (AnimStacks) and frame ranges.
# Usage: blender -b --factory-startup --python-exit-code 1 -P tools/blender/verify_fbx.py -- a.fbx [b.fbx ...]
import bpy, sys, os
from io_scene_fbx import parse_fbx

KTIME = 46186158000  # FBX ticks per second


def stacks(path):
    """AnimationStack names + LocalStart/LocalStop read straight from the binary FBX."""
    root, _ = parse_fbx.parse(path)
    out = []
    objs = next((e for e in root.elems if e.id == b'Objects'), None)
    if objs is None: return out
    for e in objs.elems:
        if e.id != b'AnimationStack': continue
        name = e.props[1].split(b'\x00')[0].decode()
        rng = {}
        for p in e.elems:
            if p.id == b'Properties70':
                for q in p.elems:
                    k = q.props[0].decode()
                    if k in ('LocalStart', 'LocalStop'): rng[k] = q.props[4] / KTIME
        out.append((name, rng.get('LocalStart', 0) * 30, rng.get('LocalStop', 0) * 30))
    return out


for path in sys.argv[sys.argv.index('--') + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30
    bpy.ops.import_scene.fbx(filepath=path)
    for o in bpy.data.objects:  # measure in the rest (bind) pose, not the pose of the last imported take
        if o.type == 'ARMATURE': o.data.pose_position = 'REST'
    bpy.context.view_layer.update()
    print('=' * 70); print('FILE', os.path.relpath(path, os.path.expanduser('~')), '%.0f KB' % (os.path.getsize(path) / 1024))
    tot = 0
    for o in sorted(bpy.data.objects, key=lambda o: o.name):
        extra = ''
        if o.type == 'MESH':
            t = sum(len(p.vertices) - 2 for p in o.data.polygons); tot += t
            extra = 'tris=%d mats=%s' % (t, [m.name for m in o.data.materials])
            if o.vertex_groups: extra += ' skinned(%d groups)' % len(o.vertex_groups)
        par = ''
        if o.parent: par = o.parent.name + ('/' + o.parent_bone if o.parent_type == 'BONE' else '')
        dg = bpy.context.evaluated_depsgraph_get()
        if o.type == 'MESH':
            import mathutils
            ev = o.evaluated_get(dg); me = ev.to_mesh()
            vs = [o.matrix_world @ v.co for v in me.vertices]
            dims = mathutils.Vector([max(v[i] for v in vs) - min(v[i] for v in vs) for i in range(3)])
            ev.to_mesh_clear()
        else: dims = o.dimensions
        print('  OBJ %-14s %-8s parent=%-18s dims=(%.3f %.3f %.3f) %s' % (o.name, o.type, par, dims.x, dims.y, dims.z, extra))
    print('  TRIS TOTAL', tot)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if meshes:
        import mathutils
        dg = bpy.context.evaluated_depsgraph_get(); pts = []
        for o in meshes:
            ev = o.evaluated_get(dg); me = ev.to_mesh(); pts += [o.matrix_world @ v.co for v in me.vertices]; ev.to_mesh_clear()
        xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
        print('  BOUNDS x[%.3f %.3f] y[%.3f %.3f] z[%.3f %.3f]' % (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))
    for o in bpy.data.objects:
        if o.type == 'ARMATURE':
            print('  ARMATURE', o.name, 'bones:')
            for b in o.data.bones:
                print('     %-10s parent=%s' % (b.name, b.parent.name if b.parent else '-'))
    for a in bpy.data.actions:
        print('  ACTION(imported) %-26s frames %s' % (a.name, tuple(round(x, 2) for x in a.frame_range)))
    for n, s, e in stacks(path):
        print('  TAKE %-14s frames %.0f-%.0f' % (n, s, e))
