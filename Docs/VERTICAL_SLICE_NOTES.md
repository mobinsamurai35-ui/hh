# Ben 10: Bellwood — Vertical Slice Notes (2026-12-26)

Budget **$0**. Everything wired is CC0 (AmbientCG + PolyHaven) and re-authored to URP 17.7 by
`Ben10ArtPipeline` (`Ben10 > Art Pipeline + Rebuild Scene`, batch `Ben10ArtPipeline.BuildAll`).

## Controls (world UI uses one key)

| Key | Action |
|---|---|
| `WASD` + mouse | Move / look |
| `Space` | Jump — hold in alien form to climb / fly |
| `C` | Descend while flying |
| `F` | Unified interact: talk to NPCs, shop / Smoothy counter, arcade, vehicles, world spots |
| `H` | Gift (NPC relationship) |
| `1`–`0` | Omnitrix dial / select alien |
| `Tab` / `Esc` | Menus |
| `O` | Skip ~3 hours (time of day) |
| `G` | Cycle weather |

There are no I-key talk prompts anymore; world spots use the single `F` key (`BellwoodWorldUI`),
and `InteractableScanner` yields its own `F` handling on frames where a world spot is active
(`HasNearbySpot`) so one press never fires twice.

## What is built at Play (`DenseVerticalSliceBuilder.Awake`)

- 140 × 140 m street canyon, 14 m road, 4 m sidewalks at `x = ±9`, curbs, lane paint, zebra crossings,
  road-marking atlas decals (`Decal_RoadLines019A` / `035B`), 10 manhole covers, 32 `Puddle` puddles.
- 3 rows × 10 slots × 2 sides = 60 building slots:
  - Row 0 (street): 16 procedural URP Lit street towers (recessed glass lobby, floor bands, fins, lit
    window cards, leak decals, roof plant), the Smoothy plaza (east row 0 index 2), and the two hero kits.
  - Rows 1–2 (skyline): lightweight textured box towers (`AC_Facade006`, `AC_Facade024A`,
    `PH_concrete_tile_facade`, `PH_rectangular_facade_tiles_02`, `AC_Bricks066`, `PH_concrete_wall_008`).
  - Alleys after `i = 2` and `i = 6` on row 0: paving, graffiti / leak decals, roller shutters, AC units,
    iron gate, covered car or road barrier, bins, caution sign.
- Hero facade strips (one copy each, flush on the street face, body behind):
  - `modular_urban_apartments_facade` — east row 0 index 1 — 27 renderers / 57,114 tris — 11 × 16 × 0.44 m strip.
  - `modular_factory_facade` — west row 0 index 1 — 34 renderers / 35,319 tris — 11 × 28 × 2.6 m strip.
- West park (`x −16…−11`, `z −11.5…15`): solid lawn, kerbs, paths, fountain (batched cylinders + water),
  one decimated `jacaranda_tree` (463,659 tris, scale 0.30), two `quiver_tree_02`, `outdoor_table_chair_set_01`,
  trash can, `potted_plant_04` accents, park light.
- 16 `street_lamp_01` (catalog prefab) with warm `PointLight`s at `x = ±8.3`, `z = −63…63` step 18.
- Street props from the catalog: `CoffeeCart_01`, `outdoor_table_chair_set_01`, `bar_chair_round_01`,
  `potted_plant_02`/`_04`, `metal_trash_can`, `fire_hydrant`, `korean_public_payphone_01`,
  `utility_box_01`/`_02`, `exterior_aircon_unit`, `WetFloorSign_01`, `food_apple_01` (park cart area),
  `modular_street_seating`, `metal_stool_01`, `concrete_road_barrier_02`, `large_iron_gate`,
  `rollershutter_door`, `covered_car`.
- HDRI skies: `AtmosphereAndWeather` loads the 4 catalog HDRIs (`canary_wharf_4k`,
  `modern_evening_street_4k`, `potsdamer_platz_4k`, `shanghai_bund_4k`) into `Skybox/Panoramic`,
  switching by time/weather; procedural sky remains as fallback.

## Gameplay anchors (unchanged)

- Player spawn `(0, 0.1, -54)`; grunts `(-5.2, 0.1, -30)` and `(5.2, 0.1, -6)`; boss `(0, 0.1, 34)`;
  Rex event `(0, 0.1, 58)`; `ParkActivities` at `(-13.5, 0.15, -9)`; vehicles `(-4, 0, -48)` and `(4, 0, -48)`.
- Active systems attached at runtime: player + Ultimatrix forms + alien abilities, HUD, dial menu,
  `Systems` (LevelSystem, RelationshipSystem, QuestAndStoryManager, SmoothyShopAndBuffs, SaveManager,
  AudioManager, AtmosphereAndWeather, FullMenusUI, BellwoodWorldUI, GameDirector), InteractableScanner,
  TrafficSystem, CitizenAndNPCSpawner, ParkActivities, RexEventAndAllyAI, two arcade vehicles.

## Optional free Asset Store drop-ins (not needed to run)

See `Assets/Data/PENDING_ASSET_SLOTS.md` — 20 optional $0 items (11 locked + 9 proposed trees) with
slot IDs, target paths and budget rules. Characters are capsule placeholders today; skyline tower
override hook `towerPrefabs` / `lampPrefab` on the builder component still works if a prefab is assigned.

## Regenerate / validate

1. `Unity.exe -batchmode -nographics -quit -projectPath "<project>" -executeMethod Ben10ArtPipeline.BuildAll`
   → rebuilds materials, 75 prefabs, catalog, scene; writes `%TEMP%/opencode/ben10_pipeline_report.txt`.
2. `Ben10 > Validate Play Mode` or
   `Unity.exe -batchmode -projectPath "<project>" -executeMethod Ben10Validation.RunFromBatch`
   (no `-quit`; the script exits itself) → writes `%TEMP%/opencode/ben10_validation.txt` and
   `Assets/Data/validation_report.txt`.
3. Manual Play checklist:
   - Walk the street with `WASD`; confirm 60 s+ without console errors, lamps glowing at night (`O`), sky changes with `G`.
   - Press `F` at a citizen (talk card), at a shop / Smoothy counter, at the arcade, near a vehicle (enter/exit).
   - Confirm `F` never double-fires when a world spot is active; `H` gives a gift; no `I` prompt appears.
   - Enter alien form (`1`–`0`), hold `Space` to climb, `C` to descend.
   - Visit the park: fountain, jacaranda, apple cart (`F`), `ParkActivities` at the park start.
   - Check the Smoothy terrace is walkable (no invisible wall) and the pink sign/neon reads "MR. SMOOTHY".
   - Knock a grunt down, reach the boss at `z = 34`, check the Rex event area at `z = 58`.
