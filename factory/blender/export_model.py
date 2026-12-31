"""Exports a fighter or a relic from its .blend to the .fbx that the game loads, with a small image of its colours beside it.

   blender --background factory/blender/fighters/Templar.blend --python factory/blender/export_model.py
   blender --background factory/blender/relics/Angel.blend --python factory/blender/export_model.py
   blender --background factory/blender/relics/Angel.blend --python factory/blender/export_model.py -- --picture

--picture also draws the relic's picture for the score cards.

A file with an armature is a fighter: it goes to Assets/Resources/Fighters, with every action as a clip. Anything else goes to
Assets/Resources/Props/Relics as one mesh. Any material works: its base colour is what the game shows, and it is drawn as
Glow if it has emission, as Metal if its roughness is under 0.5, and as Cloth otherwise.
Names ending in _NoExport stay out. Names ending in _NoOutline get no dark line. Meshes named Arrow... are the nocked arrow.
"""
import argparse
import math
import os
import struct
import sys
import zlib

import bpy
import mathutils

RES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources")
SWATCHES, PIXELS = 64, 4  # 64 squares of 4 pixels in a row, so that the image's width stays a power of two.
LINE = "090B12"
# Width of the dark line in metres, and how much of the detail it keeps.
FIGHTER_LINE, RELIC_LINE, DETAIL = 0.024, 0.022, 0.4


def srgb(x):
    x = min(1.0, max(0.0, x))
    return 12.92 * x if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055


def look(material):
    """The colour of a material as hex, and which of the game's three paints draws it."""
    shader = next((n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if material.node_tree else None
    if shader is None:
        colour, paint = material.diffuse_color, "Cloth"
    else:
        value = lambda name: shader.inputs[name].default_value
        colour = value("Base Color")
        paint = "Glow" if value("Emission Strength") > 0 else "Metal" if value("Roughness") < 0.5 else "Cloth"
    return "".join(f"{round(srgb(c) * 255):02X}" for c in colour[:3]), paint


def save_colours(path, colours):
    row = b"\0" + b"".join(bytes.fromhex(c) * PIXELS for c in colours + [LINE] * (SWATCHES - len(colours)))
    chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    head = struct.pack(">IIBBBBB", SWATCHES * PIXELS, PIXELS, 8, 2, 0, 0, 0)
    with open(path, "wb") as out:
        out.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", head) + chunk(b"IDAT", zlib.compress(row * PIXELS, 9)) + chunk(b"IEND", b""))


def copy_of(source, depsgraph):
    """The object as it stands in the rest pose, with its modifiers applied and its bone weights kept."""
    mesh = bpy.data.meshes.new_from_object(source.evaluated_get(depsgraph), preserve_all_data_layers=True, depsgraph=depsgraph)
    mesh.transform(source.matrix_world)
    copy = bpy.data.objects.new("copy", mesh)
    bpy.context.scene.collection.objects.link(copy)
    if not copy.vertex_groups:
        for group in source.vertex_groups:
            copy.vertex_groups.new(name=group.name)
    return copy


def applied(obj, kind, **settings):
    modifier = obj.modifiers.new(kind.title(), kind)
    for name, value in settings.items():
        setattr(modifier, name, value)
    select([obj])
    bpy.ops.object.modifier_apply(modifier=modifier.name)


def select(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def colour_in(obj, slots):
    """Points every face at its colour's square. slots: the square of each of the object's materials."""
    mesh = obj.data
    while mesh.uv_layers:
        mesh.uv_layers.remove(mesh.uv_layers[0])
    uv = mesh.uv_layers.new(name="Colours").data
    for face in mesh.polygons:
        for loop in face.loop_indices:
            uv[loop].uv = ((slots[face.material_index] + 0.5) / SWATCHES, 0.5)


def only(obj, keep):
    """Removes the faces whose material isn't in keep. False if nothing is left."""
    import bmesh
    shape = bmesh.new()
    shape.from_mesh(obj.data)
    bmesh.ops.delete(shape, geom=[f for f in shape.faces if f.material_index not in keep], context="FACES")
    left = len(shape.faces)
    shape.to_mesh(obj.data)
    shape.free()
    return left > 0


def duplicate(obj):
    twin = obj.copy()
    twin.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(twin)
    return twin


def join(objects, name):
    select(objects)
    if len(objects) > 1:
        bpy.ops.object.join()
    whole = bpy.context.view_layer.objects.active
    whole.name = whole.data.name = name
    whole.data.materials.clear()
    return whole


def export(folder, picture=False):
    name = os.path.splitext(os.path.basename(bpy.data.filepath))[0]
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE" and not o.name.endswith("_NoExport")), None)
    folder = folder or os.path.join(RES, "Fighters" if rig else os.path.join("Props", "Relics"))
    os.makedirs(folder, exist_ok=True)
    if picture:
        draw(name)
    if rig:
        rig.data.pose_position = "REST"
        rig.animation_data.action = None
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    sources = [o for o in bpy.context.scene.objects if o.type == "MESH" and not o.name.endswith("_NoExport")]
    colours, parts = [LINE], {}
    for source in sources:
        body = copy_of(source, depsgraph)
        looks = [look(m) for m in body.data.materials]
        for colour, _ in looks:
            if colour not in colours:
                colours.append(colour)
        slots = [colours.index(colour) for colour, _ in looks]
        prefix = "Arrow" if rig and source.name.startswith("Arrow") else ""
        if not source.name.endswith("_NoOutline"):
            hull = duplicate(body)
            applied(hull, "DECIMATE", ratio=DETAIL)
            applied(hull, "DISPLACE", strength=FIGHTER_LINE if rig else RELIC_LINE, mid_level=0.0)
            if not rig:  # A relic is one mesh with one paint, so its line is turned inside out.
                hull.data.flip_normals()
            colour_in(hull, [0] * len(looks))
            parts.setdefault(prefix + "Outline", []).append(hull)
        colour_in(body, slots)
        for paint in ("Cloth", "Metal", "Glow"):
            piece = duplicate(body)
            if only(piece, [i for i, (_, p) in enumerate(looks) if p == paint]):
                parts.setdefault(prefix + paint, []).append(piece)
            else:
                bpy.data.objects.remove(piece)
        bpy.data.objects.remove(body)
    if len(colours) > SWATCHES:
        raise SystemExit(f"{name} has {len(colours)} colours, and there is room for {SWATCHES}.")

    for source in sources:
        bpy.data.objects.remove(source)
    if rig:
        meshes = []
        for part, objects in parts.items():
            whole = join(objects, part)
            whole.parent = rig
            whole.matrix_parent_inverse = rig.matrix_world.inverted()
            select([whole])
            bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
            bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
            whole.modifiers.new("Armature", "ARMATURE").object = rig
            meshes.append(whole)
        rig.data.pose_position = "POSE"
        rig.name = "Rig"
        for action in bpy.data.actions:
            action.use_fake_user = True
    else:
        meshes = [join([o for objects in parts.values() for o in objects], name)]
    bpy.context.scene.render.fps = 30
    select(meshes + ([rig] if rig else []))
    out = os.path.join(folder, name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, mesh_smooth_type="OFF",
        # The front, -Y in Blender, becomes -Z in Unity. That faces the camera, like every other model in the game.
        axis_forward="Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=not rig,
        add_leaf_bones=False, use_armature_deform_only=False, bake_anim=bool(rig), bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    save_colours(os.path.join(folder, name + ".png"), colours)
    count = lambda o: sum(len(f.vertices) - 2 for f in o.data.polygons)
    print(f"[RelicRumble] {name}: {len(colours)} colours, " + ", ".join(f"{o.name} {count(o)}" for o in meshes) + " triangles")


def draw(name, size=256):
    """The relic from the front and a little above, on nothing."""
    scene = bpy.context.scene
    points = [o.matrix_world @ v.co for o in scene.objects if o.type == "MESH" and not o.name.endswith("_NoExport") for v in o.data.vertices]
    camera = bpy.data.objects.new("Picture_NoExport", bpy.data.cameras.new("Picture"))
    scene.collection.objects.link(camera)
    turn = mathutils.Euler((math.radians(74), 0, math.radians(-16)))
    seen = [turn.to_matrix().inverted() @ p for p in points]
    low, high = (mathutils.Vector(f(p[i] for p in seen) for i in range(3)) for f in (min, max))
    camera.rotation_euler = turn
    camera.location = turn.to_matrix() @ mathutils.Vector(((low.x + high.x) / 2, (low.y + high.y) / 2, high.z + 5))
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = max(high.x - low.x, high.y - low.y) * 1.05
    scene.camera = camera
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.filepath = os.path.abspath(os.path.join(RES, "Scenery", "Relics", name + ".png"))
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--folder", help="Where to export to, instead of the game's own folder")
    parser.add_argument("--picture", action="store_true", help="Also draw the relic's picture for the score cards")
    options = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    export(options.folder, options.picture)
