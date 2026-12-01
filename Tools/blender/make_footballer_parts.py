"""
Builds the cartoon footballer body-part library for Mini Football Rivals and exports it as one FBX.

Run:  blender --background --python Tools/blender/make_footballer_parts.py -- <output.fbx>

Each part is authored at "unit" size, matching the Unity primitive it replaces (cube 1 m, sphere 1 m across,
capsule 1 m wide and 2 m tall), centred on its origin, Y up in Unity. The game scales and animates the parts.
"""
import math
import sys

import bmesh
import bpy
from mathutils import Vector


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def finish(obj, name, smooth=True, subdiv=0):
    obj.name = name
    obj.data.name = name
    if subdiv:
        mod = obj.modifiers.new("Subsurf", "SUBSURF")
        mod.levels = subdiv
        mod.render_levels = subdiv
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    return obj


def apply_bevel(obj, width, segments):
    mod = obj.modifiers.new("Bevel", "BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "NONE"
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def deform(obj, fn):
    for v in obj.data.vertices:
        v.co = fn(v.co.copy())


def torso():
    # A rounded box 1 x 1 x 2 (Blender Z up = Unity Y up), broader at the shoulders, narrower at the waist.
    bpy.ops.mesh.primitive_cube_add(size=1.0)
    o = bpy.context.active_object
    o.scale = (1.0, 0.72, 2.0)
    bpy.ops.object.transform_apply(scale=True)
    apply_bevel(o, 0.32, 4)

    def shape(c):
        t = (c.z + 1.0) / 2.0  # 0 at waist, 1 at shoulders
        w = 0.82 + 0.22 * t
        c.x *= w
        c.y *= 0.95 + 0.1 * math.sin(t * math.pi)  # a little chest
        return c

    deform(o, shape)
    return finish(o, "Torso", subdiv=1)


def shorts():
    bpy.ops.mesh.primitive_cube_add(size=1.0)
    o = bpy.context.active_object
    apply_bevel(o, 0.18, 3)
    deform(o, lambda c: Vector((c.x * (1.0 + 0.08 * (0.5 - c.z)), c.y, c.z)))
    return finish(o, "Shorts", subdiv=1)


def limb():
    # A tapered capsule 1 wide, 2 tall: thicker at the top (thigh/upper arm).
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=0.5)
    o = bpy.context.active_object
    o.scale = (1.0, 1.0, 2.0)
    bpy.ops.object.transform_apply(scale=True)

    def taper(c):
        t = (c.z + 1.0) / 2.0
        k = 0.82 + 0.18 * t
        c.x *= k
        c.y *= k
        return c

    deform(o, taper)
    return finish(o, "Limb")


def boot():
    # A rounded boot 1 x 1 x 1 with a raised, rounded toe towards +Y (Unity +Z) and a flat sole.
    bpy.ops.mesh.primitive_cube_add(size=1.0)
    o = bpy.context.active_object
    apply_bevel(o, 0.22, 3)

    def shape(c):
        front = max(0.0, c.y)  # 0..0.5
        c.z += front * 0.25 * (c.z + 0.5)  # toe rises
        if c.z < -0.45:
            c.z = -0.5  # flat sole
        c.x *= 1.0 - 0.15 * (0.5 - front)  # narrower heel
        return c

    deform(o, shape)
    return finish(o, "Boot", subdiv=1)


def head():
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=20, radius=0.5)
    o = bpy.context.active_object

    def shape(c):
        # Rounder cheeks, slightly flatter face, a soft chin.
        if c.z < 0:
            c.x *= 1.0 + 0.06 * (-c.z)
        if c.y > 0.3:
            c.y = 0.3 + (c.y - 0.3) * 0.75
        return c

    deform(o, shape)
    return finish(o, "Head")


def hair_crop():
    # A cap: the top of a sphere with some thickness and a fringe.
    bpy.ops.mesh.primitive_uv_sphere_add(segments=28, ring_count=16, radius=0.5)
    o = bpy.context.active_object
    bm = bmesh.new()
    bm.from_mesh(o.data)
    doomed = [v for v in bm.verts if v.co.z < -0.08 and not (v.co.y < -0.1 and v.co.z > -0.3)]
    bmesh.ops.delete(bm, geom=doomed, context="VERTS")
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.06)
    bm.to_mesh(o.data)
    bm.free()
    return finish(o, "HairCrop")


def hair_spikes():
    # A low dome with cartoon spikes pointing up and back.
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=10, radius=0.45)
    base = bpy.context.active_object
    deform(base, lambda c: Vector((c.x, c.y, max(c.z, -0.05) * 0.6)))
    parts = [base]
    for i in range(9):
        a = (i / 9.0) * math.pi * 2.0
        r = 0.2 if i % 2 else 0.3
        bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.12, depth=0.45)
        cone = bpy.context.active_object
        cone.location = (math.cos(a) * r, math.sin(a) * r - 0.05, 0.25)
        cone.rotation_euler = (math.cos(a) * -0.5 + 0.3, math.sin(a) * 0.5, 0.0)
        parts.append(cone)
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = base
    bpy.ops.object.join()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return finish(base, "HairSpikes", smooth=False)


def main():
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "FootballerParts.fbx"
    reset()
    built = [torso(), shorts(), limb(), boot(), head(), hair_crop(), hair_spikes()]
    for i, o in enumerate(built):
        o.location = (i * 2.5, 0.0, 0.0)  # spread out; the game re-centres each part
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
    )
    print("[MFR] exported", out, [o.name for o in built])


main()
