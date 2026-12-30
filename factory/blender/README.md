# Blender Workflow for Relic Rumble Props & Relics

Keep source `.blend` files here (outside `Assets/`) so Unity and GitHub Actions never need Blender installed, and export finished `.fbx` meshes into `Assets/Resources/Props/`.

`Assets/Scripts/Editor/PropImport.cs` automatically configures every model dropped into `Assets/Resources/Props/` (`materialImportMode = None`, no animation), and `ArenaProps.cs` paints it with the arena's (or `Relics/`) `inks.png` palette and `Scenery/Surface` shader.

## 1. Create a starter `.blend`

```bash
# Arena prop (arena1 .. arena10)
blender --background --python factory/blender/export_prop.py -- --make-starter factory/blender/my_keep.blend --palette arena1

# Relic
blender --background --python factory/blender/export_prop.py -- --make-starter factory/blender/my_relic.blend --palette relics
```

This creates a scene with:
- Metric units (`1 Blender unit = 1 Unity metre`)
- All 16 palette materials preloaded with accurate viewport preview colours
- A wireframe `ReferenceFighter_1m8_NoExport` (`1.8 m` tall) so scale is immediately obvious

## 2. Model & colour rules

- **Ground & facing**: Stand your prop on `Z = 0` in Blender, facing `-Y` (which exports to Unity as `Y = 0` up, `-Z` facing the camera). Relics are roughly `1.5 m` tall.
- **Colouring (no manual UV unwrapping required)**: Select faces in Edit Mode and assign one of the 16 palette material names:
  - **Shared (slots 0–9)**: `gold`, `ember`, `ivory`, `leaf`, `teal`, `ice`, `violet`, `oak`, `iron`, `line`
  - **Arena shades (slots 10–15)**: `stone`, `shade`, `pale`, `cap`, `roof`, `eave`
  - **Relic shades (slots 10–15)**: `silver`, `steel`, `bronze`, `garnet`, `bone`, `sapphire`
  - On export, `export_prop.py` maps each face's UVs directly onto the matching swatch of `inks.png` (and preserves manual UVs if you use a non-palette material).
- **Name suffixes**:
  - `..._NoExport` — excluded from export (reference silhouettes, cameras, lights).
  - `..._NoOutline` — exported without the inverted-hull comic ink outline (useful for tiny gems or flat floor pieces).

## 3. Export into Unity

```bash
# Export an arena prop (0.035m ink outline, matching make_props.py)
blender --background factory/blender/my_keep.blend --python factory/blender/export_prop.py -- --out Assets/Resources/Props/1/keep.fbx --palette arena1 --outline 0.035

# Export a relic (0.028m ink outline, matching make_relics.py)
blender --background factory/blender/my_relic.blend --python factory/blender/export_prop.py -- --out Assets/Resources/Props/Relics/Angel.fbx --palette relics --outline 0.028
```

### Replacing an existing `.obj` prop

`ArenaProps.Model` loads models via `Resources.Load<GameObject>("Props/<folder>/<name>")` without an extension. When replacing an older procedural `.obj` with a Blender `.fbx` of the same name (for example `Angel.obj` → `Angel.fbx`), delete the old `.obj` and `.obj.meta` so Unity loads the `.fbx` unambiguously.
