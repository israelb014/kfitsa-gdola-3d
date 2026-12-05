# 3D title logo "קפיצה גדולה": chunky extruded letters with a yellow-orange gradient face, darker sides, and a white
# rounded backing (the sticker outline from the title reference). Run: blender -b -P tools/blender/make_logo.py
import bpy, bmesh, math, os
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FONT = os.path.join(ROOT, "Assets/Fonts/Rubik.ttf")
OUT = os.path.join(ROOT, "Assets/Art/Chars/Logo.fbx")
WORDS = ["קפיצה"[::-1], "גדולה"[::-1]]   # Blender lays text out left-to-right; Hebrew letters don't join, so reversing is enough
GAP = .42

bpy.ops.wm.read_factory_settings(use_empty=True)
font = bpy.data.fonts.load(FONT)

def text_obj(name, offset, extrude, bevel, z, word, x):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = word; cu.font = font; cu.align_x = "CENTER"; cu.align_y = "CENTER"
    cu.size = 1.0; cu.space_character = 1.06 if offset < .1 else 1.06
    cu.offset = offset; cu.extrude = extrude; cu.bevel_depth = max(0, bevel); cu.bevel_resolution = 3
    cu.resolution_u = 6
    o = bpy.data.objects.new(name, cu); bpy.context.collection.objects.link(o)
    o.location.z = z; o.location.x = x
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.convert(target="MESH")
    if bevel_mod := (bevel < 0):
        bm = bmesh.new(); bm.from_mesh(o.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.002)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(2), verts=bm.verts, edges=bm.edges)
        bm.to_mesh(o.data); bm.free()
        m = o.modifiers.new("bev", "BEVEL"); m.width = -bevel; m.segments = 4; m.limit_method = "ANGLE"; m.angle_limit = math.radians(50)
        m.use_clamp_overlap = True; m.profile = .5
        bpy.ops.object.modifier_apply(modifier="bev")
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode="OBJECT")
    o.select_set(False)
    return o

def word_width(word):
    o = text_obj("tmp", .03, 0, 0, 0, word, 0)
    xs = [v.co.x for v in o.data.vertices]; w = max(xs) - min(xs)
    bpy.data.objects.remove(o); return w
w0, w1 = word_width(WORDS[0]), word_width(WORDS[1])
total = w0 + w1 + GAP
# Hebrew reads right to left: the first word goes on the right
xr = total / 2 - w0 / 2; xl = -total / 2 + w1 / 2
def clip(o, x, w, pad):
    # a sharp corner in one glyph can make the bevel throw a long spike: drop geometry far outside the word
    bm = bmesh.new(); bm.from_mesh(o.data)
    far = [v for v in bm.verts if abs(v.co.x + o.location.x - x) > w / 2 + pad or v.co.y > .75 or v.co.y < -.75]
    bmesh.ops.delete(bm, geom=far, context="VERTS"); bm.to_mesh(o.data); bm.free()
    print("LOGO clipped", len(far))
parts = []
for word, x, w in ((WORDS[0], xr, w0), (WORDS[1], xl, w1)):
    parts.append(("front", text_obj("Front", 0, .17, .05, 0, word, x)))
    parts.append(("back", text_obj("Back", 0, .03, .13, -.17, word, x)))
    clip(parts[-2][1], x, w, .07); clip(parts[-1][1], x, w, .2)

def lerp(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))
def srgb(h): return tuple(((int(h[i:i+2], 16) / 255) ** 2.2) for i in (0, 2, 4)) + (1,)

def paint(o, face_top, face_bot, side, back_col):
    me = o.data
    col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    ys = [v.co.y for v in me.vertices]; y0, y1 = min(ys), max(ys)
    for p in me.polygons:
        n = p.normal
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            t = (v.y - y0) / max(1e-5, y1 - y0)
            if n.z > .6: c = lerp(face_bot, face_top, t ** .8)
            elif n.z < -.6: c = back_col
            else: c = lerp(side, lerp(face_bot, face_top, t), max(0, n.z) * .8)
            col.data[li].color = c
    me.color_attributes.active_color = col

for kind, o in parts:
    if kind == "front": paint(o, srgb("ffd83a"), srgb("ff7a0c"), srgb("b8440f"), srgb("7a2c0a"))
    else: paint(o, srgb("ffffff"), srgb("f6f2ea"), srgb("e8e1d4"), srgb("c8c2b8"))
for _, o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0][1]
bpy.ops.object.join()
logo = bpy.context.active_object; logo.name = "Logo"
bpy.ops.object.shade_auto_smooth(angle=math.radians(40)) if hasattr(bpy.ops.object, "shade_auto_smooth") else None
# stand it up to face the Blender front view (-Y), origin at the centre
logo.rotation_euler = (math.radians(90), 0, 0)
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
mat = bpy.data.materials.new("Logo"); logo.data.materials.clear(); logo.data.materials.append(mat)
bb = [logo.matrix_world @ Vector(c) for c in logo.bound_box]
print("LOGO bounds", min(v.x for v in bb), max(v.x for v in bb), min(v.z for v in bb), max(v.z for v in bb), "tris", sum(len(p.vertices) - 2 for p in logo.data.polygons))
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", colors_type="SRGB", mesh_smooth_type="FACE", bake_space_transform=True)
# preview
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam)
cam.location = (0, -9, -.05); cam.rotation_euler = (math.radians(90), 0, 0); bpy.context.scene.camera = cam
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); bpy.context.collection.objects.link(sun); sun.rotation_euler = (math.radians(50), math.radians(-25), 0)
sun.data.energy = 3
mat.use_nodes = True
nt = mat.node_tree; bsdf = nt.nodes.get("Principled BSDF"); ca = nt.nodes.new("ShaderNodeVertexColor"); ca.layer_name = "Col"
nt.links.new(ca.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = .45
w = bpy.data.worlds.new("w"); bpy.context.scene.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.5, .7, .9, 1)
sc = bpy.context.scene; sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
sc.render.resolution_x = 1400; sc.render.resolution_y = 420; sc.view_settings.view_transform = "Standard"; cam.data.lens = 60
os.makedirs(os.path.join(ROOT, "_work/chars"), exist_ok=True)
sc.render.filepath = os.path.join(ROOT, "_work/chars/logo.png")
bpy.ops.render.render(write_still=True)
print("LOGO OK")
