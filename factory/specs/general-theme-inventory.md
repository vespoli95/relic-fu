# General theme: inventory

Companion to `general-theme.md`. Rule numbers refer to its style rule. Read from code and art files on `dev` at `4b93b52`; nothing was run in Unity. Paths are under `Assets/Scripts/` unless they start with `Resources/`.

## The look today

- **Paintings** (`Resources/Media/citadel.jpg`, fighter backdrops, HUD plates): detailed oil-style castles, stone and embers. Warm brown, gold and deep red, with some blue, violet and green night scenes.
- **Menus and HUD:** worn parchment, dark stone, thin gold lines, red and green cloth strips, Alegreya and Grenze Gotisch type.
- **Arena floors** (`Resources/Arenas/*.jpg`): the strongest reference. Matte stone, dark round seals with a thin coloured ring and three or four darts, sun and compass stars, and a dark border with a row of square studs.
- **Fighters:** simple low-detail models with painted-on colours and a dark outline (`Classes/FighterMotion.cs:54`).
- **Effects:** a different style. Mostly plain Unity spheres, cylinders and cubes in bright colours, with no outline.
- **"Glow":** there is no bloom, so glow is only extra brightness. Colours multiplied by 1.1 to 1.8 are likely to clip towards flat neon or white.
- **Two shades of one colour:** in this gamma-space project, class rings and knockout clips go through `Surface.shader`, which brightens raw colours. Bursts do not. Ranger green is about `C4FFB0` in one and `8FFF70` in the other.

## Fits

| What | Where | Why |
| --- | --- | --- |
| Rune seals, crystal and eruptions | `Arena/ArenaRune.cs:48-51`, `63-97` | Open ring, diamonds and flat paint that match the seals painted into the floor. Tide, thorn and storm colours are neon, but the floor art has the same colours, so they stay |
| Rune warning | `Arena/ArenaRune.cs:115` | Already flashes red and ivory. This is the model for rule 5 |
| Ring and diamond helpers | `Core/CombatShapes.cs:21`, `50` | Right shapes, reused by the plan |
| Arrow shape | `Combat/CombatProjectile.cs:193-209` | Straight-cut shaft, head and feathers. Only its glow needs changing |
| Floating text | `UI/FloatingTextOverlay.cs:74`, `113` | Medieval typeface on a dark plate. Takes the inks at line 115 |
| Title fight sparks | `UI/TitleBattle.cs:147` | Diamonds. Already approved, so left alone |

## Needs a tweak

| What | Where | Why | Change |
| --- | --- | --- | --- |
| Bursts (31 calls in use) | `Core/VisualFactory.cs:143`, `170-213` | Square bits suit the theme, but they glow at 1.4 times their colour, have no outline and tumble smoothly | Inks, outline, 12 steps, one mesh per burst |
| Fire: fireball, pools, nova flames | `Resources/Elemental.shader:61-89`, `Core/FireVisual.cs:18` | Good colours and one draw each, but smooth noise and soft edges | Snap to tiles, four flat colours, 12 steps. Danger edge on pools |
| Knockout, slam, slash and volley clips | `Classes/CombatClip.cs:42`, `79` | Pale near-white colours and smooth motion | Inks when loaded, stepped frame count |
| Arrow tip and feathers | `Combat/CombatProjectile.cs:198-199` | Bright green glow, up to 1.8 times on charged shots | Iron tip, class-ink feathers, gold when charged |
| Ice lance | `Combat/CombatProjectile.cs:222-227` | Good long shard, but fully self-lit cyan | Ice ink, dark outline |
| Shot trails | `Combat/CombatProjectile.cs:262-269` | Smooth see-through ribbon | Short row of shrinking tiles |
| Bramble snare | `Combat/HazardZone.cs:64-98` | Thorns fit. Neon rim, filled disc and round buds do not | Leaf and oak inks, diamond buds, danger edge |
| Mouse reticle | `Classes/AbilityVisuals.cs:128-155` | Modern crosshair with a glowing white dot | Four darts, like the floor seals |
| Fountain charge | `Arena/ArenaInteractables.cs:356-361`, `385-386` | Filled see-through disc | Open gold ring |
| Team marker | `Combat/FighterController.cs:201-208` | A solid disc of radius 0.73 that appears to cover most of the class ring (0.55 to 0.77) and the human halo | Open ring outside the class ring, same team colours |
| Bow charge and ambush markers | `Combat/FighterController.cs:221-224`, `232-235` | Filled see-through discs, one in neon cyan | Open rings |

## Clashes

| What | Where | Why | Change |
| --- | --- | --- | --- |
| Sudden death | `Arena/ArenaBuilder.cs:106-110`, `485-492` | A see-through red disc covers the **safe** area, while the deadly outside is unmarked. The rule is at `Core/MatchManager.cs:762` | Danger edge at the exact radius, with red outside it |
| Ring pulses (21 calls in use) | `Core/VisualFactory.cs:152-167` | Named rings, but drawn as filled see-through discs that wash over the floor and fighters' feet | Open ring, two tiles wide, dark edge. The outer edge stays at the true radius |
| Soul bolt | `Combat/CombatProjectile.cs:243-258` | Glowing sphere, sphere tail and orbiting cubes. Looks like science fiction | Violet tile skull |
| Holy bolt | `Combat/CombatProjectile.cs:228-239` | White glowing ball with two bars | None. Ant kept the old look |
| Wraith decoy | `Combat/HazardZone.cs:111-142` | Capsule body, sphere head and eyes, a plain bar for a scythe, two filled discs | Hooded tile figure, danger edge at 2.8 m |
| Wraith blast colour | `Combat/HazardZone.cs:166` | Pure magenta | Violet ink |
| Aegis ward | `Classes/AbilityVisuals.cs:16-62` | Glass dome and filled disc. The shields are plain boxes, 14 objects in all | Four tile kite shields and an open gold ring, no dome |
| Smoke bomb | `Classes/AbilityVisuals.cs:67-100` | Six cyan see-through balls that do not look like smoke | Iron and teal tile puffs |
| Soul blink trail | `Classes/AbilityVisuals.cs:185-226` | Laser-like beam, balls and a see-through pillar | Broken line of violet darts, open ring on arrival |
| Cinder nova core and dome | `Classes/AbilityVisuals.cs:270-275` | Two smooth glowing balls hide the flames | Remove both. Keep the tile flames and add a sunburst ring |
| Relic shrines | `Arena/ArenaInteractables.cs:1104-1131` | A spinning cube on a plain cylinder. The four relics differ only by colour, and one is close to danger red | Stone base with a tile symbol: three arrows, dagger, crown, wing |
| Barrel warning | `Arena/ArenaInteractables.cs:833-852` | Filled orange see-through disc, unlike the rune warning | Danger edge, same growth to 3.4 m |
| Bow aim line | `Combat/FighterController.cs:216-219` | Solid coloured beam that looks like a laser sight | Row of small tiles |

## Arena props (rule only, redesign is in the other spec)

- Crates, barrels, foliage, fountain, pillars, platforms and portals follow rules 1 to 4.
- Their bursts change automatically through `VisualFactory`: crates (`Arena/ArenaInteractables.cs:217-218`), barrels (`732`, `863-864`), foliage (`1031`) and portals (`58-59`, `86`).
- `Resources/Scenery/Portal.shader` uses a smooth swirl and `Water.shader` smooth waves. Both can use the same tile and step snap as fire.
- Shared files: both specs may touch `ArenaInteractables.cs`. Build this one first so props can reuse the inks and symbols.

## Left out

- **Never used:** launch pads (`Arena/ArenaInteractables.cs:454`) and geysers (`1198`). Nothing creates them.
- **Wording:** "CRIT" (`Combat/FighterController.cs:875`), "1-SHOT KO!" (`892`), "MULTISHOT RUNE" (`Arena/ArenaInteractables.cs:1083`).
- **Class colours that nearly match:** Templar and Priest, Pyromancer and Warlord (`Classes/ClassCatalog.cs:34`, `125`, `73`, `99`). Effects cannot separate them by colour, so shape has to.
- **Melee swing:** the ring pulse is a full circle, but the hit is an arc (`Combat/FighterController.cs:480`, `490`). Fixing it needs a direction in the online message.

## Numbers

- **Floor contrast**, from the median colour of the middle of each floor image, before lighting: violet alone drops to 1.2:1 on Sunstone Courtyard, and danger red to 1.0:1 on Frostglass Fjord. With the outline, every bright ink reaches at least 2.5:1 on all ten floors. Ivory alone reaches at least 4:1 on all ten, which is why danger pairs red with ivory.
- **Scale:** the camera shows about 30 to 34 pixels per metre at 1080p, calculated from `Core/CameraRig.cs` and the default 41 by 26 m arena.
- **Burst cubes with all eight abilities at once:** Warlord 40, Witch 25, Necromancer 22, Bandit 20, Pyromancer 16, Templar 10, Ranger 10, Priest 0. That is 143 cubes in 15 bursts. Hits add more.
- **Colour matching:** nearest ink, never danger red. Wraith and soul colours need violet set by hand, because their palest shades match ice.
