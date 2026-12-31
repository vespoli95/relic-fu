# Blender workflow for Relic Rumble

The `.blend` files here are the source of the fighters, the relics and any arena prop made in Blender. They stay outside `Assets/`, so Unity and GitHub never need Blender. After a change, export the file and commit both.

## Fighters and relics

Open `fighters/<Name>.blend` or `relics/<Name>.blend`, change it, save it, then run:

```bash
blender --background factory/blender/fighters/Templar.blend --python factory/blender/export_model.py
blender --background factory/blender/relics/Angel.blend --python factory/blender/export_model.py -- --picture
```

This writes `<Name>.fbx` and `<Name>.png`, a small image of its colours, into `Assets/Resources/Fighters/` or `Assets/Resources/Props/Relics/`. `--picture` also draws the relic's picture for the score cards.

- **Colours:** any material works, up to 64 colours in a model. Its base colour is what the game shows. It is drawn as Glow if it has emission, as Metal if its roughness is under 0.5, and as Cloth otherwise. Textures aren't exported.
- **Dark line:** every object gets one, unless its name ends in `_NoOutline`. Names ending in `_NoExport` stay out.
- **Moves:** each action of a fighter is a move the game asks for by name, so keep the names. All have 30 frames a second. The game picks the frame, so a longer action only plays with more detail.
- **The `muzzle` bone** is where shots and blows start. Moving it changes how the fighter plays, and `ModelTests.cs` fails.
- **The Ranger's arrow:** objects whose names start with `Arrow` hide while the bow is empty.
- **Size:** 1 Blender unit is 1 metre. Models stand on `Z = 0` and face `-Y`. Relics are 1.1 to 1.8 m tall.

## Arena props

`Assets/Scripts/Editor/PropImport.cs` automatically configures every model dropped into `Assets/Resources/Props/` (`materialImportMode = None`, no animation), and `ArenaProps.cs` paints it with the arena's `inks.png` palette and `Scenery/Surface` shader.

### 1. Create a starter `.blend`

```bash
# Arena prop (arena1 .. arena10)
blender --background --python factory/blender/export_prop.py -- --make-starter factory/blender/my_keep.blend --palette arena1
```

This creates a scene with:
- Metric units (`1 Blender unit = 1 Unity metre`)
- All 16 palette materials preloaded with accurate viewport preview colours
- A wireframe `ReferenceFighter_1m8_NoExport` (`1.8 m` tall) so scale is immediately obvious

### 2. Model & colour rules

- **Ground & facing**: Stand your prop on `Z = 0` in Blender, facing `-Y` (which exports to Unity as `Y = 0` up, `-Z` facing the camera).
- **Colouring (no manual UV unwrapping required)**: Select faces in Edit Mode and assign one of the 16 palette material names:
  - **Shared (slots 0–9)**: `gold`, `ember`, `ivory`, `leaf`, `teal`, `ice`, `violet`, `oak`, `iron`, `line`
  - **Arena shades (slots 10–15)**: `stone`, `shade`, `pale`, `cap`, `roof`, `eave`
  - On export, `export_prop.py` maps each face's UVs directly onto the matching swatch of `inks.png` (and preserves manual UVs if you use a non-palette material).
- **Name suffixes**:
  - `..._NoExport` — excluded from export (reference silhouettes, cameras, lights).
  - `..._NoOutline` — exported without the inverted-hull comic ink outline (useful for tiny gems or flat floor pieces).

### 3. Export into Unity

```bash
# Export an arena prop (0.035m ink outline, matching make_props.py)
blender --background factory/blender/my_keep.blend --python factory/blender/export_prop.py -- --out Assets/Resources/Props/1/keep.fbx --palette arena1 --outline 0.035
```

#### Replacing an existing `.obj` prop

`ArenaProps.Model` loads models via `Resources.Load<GameObject>("Props/<folder>/<name>")` without an extension. When replacing an older procedural `.obj` with a Blender `.fbx` of the same name (for example `keep.obj` → `keep.fbx`), delete the old `.obj` and `.obj.meta` so Unity loads the `.fbx` unambiguously.
