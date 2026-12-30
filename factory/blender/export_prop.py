"""Blender helper for Relic Rumble props and relics.

1) Create a ready-to-edit starter .blend with the exact 16-colour palette materials and a 1.8m fighter scale guide:
   blender --background --python factory/blender/export_prop.py -- --make-starter factory/blender/starter_prop.blend --palette arena1
   blender --background --python factory/blender/export_prop.py -- --make-starter factory/blender/starter_relic.blend --palette relics

2) Export any .blend to Unity (.fbx recommended, or .obj) with automatic inks.png UVs and inverted-hull ink outlines:
   blender --background factory/blender/my_relic.blend --python factory/blender/export_prop.py -- --out Assets/Resources/Props/Relics/Angel.fbx --palette relics --outline 0.028
   blender --background factory/blender/my_keep.blend  --python factory/blender/export_prop.py -- --out Assets/Resources/Props/1/keep.fbx      --palette arena1 --outline 0.035

Conventions (matching Assets/Scripts/Arena/ArenaProps.cs and factory/props/make_props.py):
- 1 Blender metre = 1 Unity metre; stand the prop on Z=0 in Blender (exported as Y=0 up, -Z facing the camera in Unity).
- Name helper/guide objects ending in "_NoExport" to exclude them from export.
- Name detail meshes ending in "_NoOutline" to skip the inverted-hull black ink outline on that mesh.
- Assign any of the 16 palette material names (gold, ember, ivory, leaf, teal, ice, violet, oak, iron, line, plus
  stone/shade/pale/cap/roof/eave for arenas OR silver/steel/bronze/garnet/bone/sapphire for relics) and this script
  maps each face's UVs to the matching swatch center in inks.png automatically.
"""
import argparse
import os
import sys

# Shared inks (slots 0..9) — must match factory/props/make_props.py INKS order.
SHARED_INKS = [
    ("gold", "F2C23D"),
    ("ember", "F07A1E"),
    ("ivory", "FFF6CE"),
    ("leaf", "7CC242"),
    ("teal", "2FB5C4"),
    ("ice", "BFEAF2"),
    ("violet", "A66BE0"),
    ("oak", "8A5A2E"),
    ("iron", "4A505E"),
    ("line", "090B12"),
]

# Arena-specific shades (slots 10..15) — stone, shade, pale, cap, roof, eave (synced with factory/props/make_props.py).
ARENA_SHADE_NAMES = ["stone", "shade", "pale", "cap", "roof", "eave"]
ARENA_SHADES = {
    "arena1": ["938168", "6E6050", "B4A083", "7A6A58", "B8432E", "8C2F22"],  # Sunstone Courtyard
    "arena2": ["7A7A76", "585B5C", "A09C92", "876B51", "2F8E92", "1F6A70"],  # Mossy Keep
    "arena3": ["6D5F72", "4E4458", "91809A", "946F7E", "6C4FB8", "4B3590"],  # Portal Citadel
    "arena4": ["888169", "646150", "A79E80", "5F8A58", "5C8C3A", "42682A"],  # Lantern Grove
    "arena5": ["5C4A4A", "40343A", "7C6460", "8E3426", "C2481F", "8C2F16"],  # Cinder Forge
    "arena6": ["5B7480", "41555F", "86A0AA", "2B3A54", "2B4A78", "1D3357"],  # Frost Bastion
    "arena7": ["A2683F", "7A4C30", "C78B57", "1C6470", "E0A33C", "A87426"],  # Dune Spire
    "arena8": ["6E5058", "4F3A43", "937078", "8F2A3C", "A6303F", "751F2C"],  # Iron Rampart
    "arena9": ["4C5058", "363A44", "6E7078", "8A5536", "C08A32", "8C6020"],  # Clockwork Keep
    "arena10": ["444C68", "30364E", "66708E", "5A48A0", "2C9C9C", "1D6E74"], # Storm Spire
}

RELIC_SHADES = [
    ("silver", "C9D2DA"),
    ("steel", "8793A1"),
    ("bronze", "B07E22"),
    ("garnet", "8A1730"),
    ("bone", "E2D2A6"),
    ("sapphire", "2C56B0"),
]

LINE_SLOT = 9  # "line" (#090B12) is always slot 9 out of 16.


def palette_for(name):
    key = (name or "arena1").lower()
    if key == "relics":
        return list(SHARED_INKS) + list(RELIC_SHADES)
    shades = ARENA_SHADES.get(key, ARENA_SHADES["arena1"])
    return list(SHARED_INKS) + list(zip(ARENA_SHADE_NAMES, shades))


def hex_to_linear_rgba(hex_str):
    def srgb_to_lin(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    r = srgb_to_lin(int(hex_str[0:2], 16) / 255.0)
    g = srgb_to_lin(int(hex_str[2:4], 16) / 255.0)
    b = srgb_to_lin(int(hex_str[4:6], 16) / 255.0)
    return (r, g, b, 1.0)


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Relic Rumble Blender starter & Unity prop exporter")
    p.add_argument("--make-starter", help="Create a starter .blend file at this path")
    p.add_argument("--out", help="Output .fbx or .obj path inside Assets/Resources/Props/...")
    p.add_argument("--palette", default="arena1", help="Palette preset: arena1..arena10 or relics")
    p.add_argument("--outline", type=float, default=0.035,
                   help="Inverted-hull ink outline thickness in metres (default 0.035; use 0.028 for relics, 0 to disable)")
    return p.parse_args(argv)


def ensure_palette_materials(bpy, palette):
    mats = {}
    for name, hex_str in palette:
        mat = bpy.data.materials.get(name) or bpy.data.materials.new(name=name)
        rgba = hex_to_linear_rgba(hex_str)
        mat.diffuse_color = rgba
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf is not None:
            bsdf.inputs["Base Color"].default_value = rgba
            if "Roughness" in bsdf.inputs:
                bsdf.inputs["Roughness"].default_value = 0.85
        mats[name] = mat
    return mats


def make_starter(bpy, path, palette_name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    palette = palette_for(palette_name)
    mats = ensure_palette_materials(bpy, palette)
    for m in mats.values():
        m.use_fake_user = True  # Keep all 16 palette materials saved in the .blend even before assignment.

    # Reference fighter silhouette (1.8m tall, standing on Z=0, facing -Y in Blender -> -Z in Unity)
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.35, depth=1.8, location=(-2.0, 0.0, 0.9))
    ref = bpy.context.active_object
    ref.name = "ReferenceFighter_1m8_NoExport"
    ref.display_type = "WIRE"

    # Starter example mesh at origin standing on Z=0
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 0.5))
    cube = bpy.context.active_object
    cube.name = "PropMesh"
    cube.data.materials.append(mats[palette[0][0]])

    # Light & isometric-ish camera preview matching the game angle
    bpy.ops.object.light_add(type="SUN", location=(6.0, -6.0, 10.0))
    bpy.context.active_object.name = "PreviewSun_NoExport"
    bpy.ops.object.camera_add(location=(0.0, -7.5, 6.0), rotation=(0.9, 0.0, 0.0))
    bpy.context.active_object.name = "PreviewCamera_NoExport"

    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(path))
    print(f"[RelicRumble] Created starter blend: {path} (palette={palette_name})")


def map_palette_uvs(mesh, slot_by_name):
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    mats = mesh.materials
    for poly in mesh.polygons:
        mat_name = mats[poly.material_index].name.lower() if poly.material_index < len(mats) and mats[poly.material_index] else ""
        # Strip Blender ".001" duplicate suffixes when matching palette names.
        base_name = mat_name.split(".")[0]
        if base_name not in slot_by_name:
            continue  # Preserve manual UVs for non-palette materials.
        u = (slot_by_name[base_name] + 0.5) / 16.0
        for loop_idx in poly.loop_indices:
            uv_layer[loop_idx].uv = (u, 0.5)


def set_all_uvs_to_slot(mesh, slot_index):
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    u = (slot_index + 0.5) / 16.0
    for uv in uv_layer:
        uv.uv = (u, 0.5)


def export_prop(bpy, out_path, palette_name, outline_thickness):
    palette = palette_for(palette_name)
    slot_by_name = {name.lower(): idx for idx, (name, _) in enumerate(palette)}
    line_mat = ensure_palette_materials(bpy, [("line", "090B12")])["line"]

    sources = [
        obj for obj in bpy.context.scene.objects
        if obj.type == "MESH" and not obj.name.lower().endswith("_noexport") and not obj.hide_viewport
    ]
    if not sources:
        raise RuntimeError("No exportable mesh objects found (objects ending in _NoExport or hidden are skipped).")

    depsgraph = bpy.context.evaluated_depsgraph_get()
    temp_objs = []
    for src in sources:
        # Bake modifiers & world transforms into an evaluated copy without touching the source .blend.
        eval_obj = src.evaluated_get(depsgraph)
        mesh_data = bpy.data.meshes.new_from_object(eval_obj, preserve_all_data_layers=True, depsgraph=depsgraph)
        mesh_data.transform(src.matrix_world)
        map_palette_uvs(mesh_data, slot_by_name)

        copy_obj = bpy.data.objects.new(src.name + "_ExportCopy", mesh_data)
        bpy.context.collection.objects.link(copy_obj)
        temp_objs.append(copy_obj)

        # Add inverted-hull comic ink outline unless opted out.
        if outline_thickness > 0.0 and not src.name.lower().endswith("_nooutline"):
            hull_data = mesh_data.copy()
            hull_obj = bpy.data.objects.new(src.name + "_OutlineCopy", hull_data)
            bpy.context.collection.objects.link(hull_obj)
            mod = hull_obj.modifiers.new(name="InkOutline", type="SOLIDIFY")
            mod.thickness = outline_thickness
            mod.offset = 1.0
            mod.use_rim = False
            mod.use_flip_normals = True
            mod.use_even_offset = True
            bpy.context.view_layer.update()
            hull_eval = hull_obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
            baked_hull = bpy.data.meshes.new_from_object(hull_eval)
            baked_hull.materials.clear()
            baked_hull.materials.append(line_mat)
            set_all_uvs_to_slot(baked_hull, LINE_SLOT)
            bpy.data.objects.remove(hull_obj, do_unlink=True)
            bpy.data.meshes.remove(hull_data)

            final_hull = bpy.data.objects.new(src.name + "_OutlineBaked", baked_hull)
            bpy.context.collection.objects.link(final_hull)
            temp_objs.append(final_hull)

    # Join everything into a single mesh (ArenaProps.Model reads the first MeshFilter in the asset).
    bpy.ops.object.select_all(action="DESELECT")
    for obj in temp_objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = temp_objs[0]
    if len(temp_objs) > 1:
        bpy.ops.object.join()
    joined = bpy.context.active_object
    joined.name = os.path.splitext(os.path.basename(out_path))[0]

    # Strip materials so Unity imports a clean single-submesh asset painted by ArenaProps (Scenery/Surface + inks.png).
    joined.data.materials.clear()

    out_abs = os.path.abspath(out_path)
    os.makedirs(os.path.dirname(out_abs), exist_ok=True)
    ext = os.path.splitext(out_abs)[1].lower()
    if ext == ".fbx":
        bpy.ops.export_scene.fbx(
            filepath=out_abs,
            use_selection=True,
            object_types={"MESH"},
            global_scale=1.0,
            apply_scale_options="FBX_SCALE_ALL",
            axis_forward="-Z",
            axis_up="Y",
            bake_space_transform=True,
            use_mesh_modifiers=True,
            mesh_smooth_type="FACE",
            add_leaf_bones=False,
            bake_anim=False,
        )
    elif ext == ".obj":
        if hasattr(bpy.ops.wm, "obj_export"):
            bpy.ops.wm.obj_export(
                filepath=out_abs,
                export_selected_objects=True,
                forward_axis="NEGATIVE_Z",
                up_axis="Y",
                export_materials=False,
            )
        else:
            bpy.ops.export_scene.obj(
                filepath=out_abs,
                use_selection=True,
                axis_forward="-Z",
                axis_up="Y",
                use_materials=False,
            )
    else:
        raise ValueError(f"Unsupported output format '{ext}'. Use .fbx (recommended) or .obj.")

    print(f"[RelicRumble] Exported {len(joined.data.polygons)} polys -> {out_path}")


def main():
    args = parse_args()
    import bpy  # Imported lazily so syntax checks work outside Blender.

    if args.make_starter:
        make_starter(bpy, args.make_starter, args.palette)
    if args.out:
        export_prop(bpy, args.out, args.palette, args.outline)
    if not args.make_starter and not args.out:
        print("Pass --make-starter <file.blend> and/or --out <file.fbx|.obj> after '--'.")
        sys.exit(2)


if __name__ == "__main__":
    main()
