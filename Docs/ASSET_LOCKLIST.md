# ASSET LOCKLIST — Ben 10: Bellwood (vertical slice) — 100% FREE ($0)

Updated: 2026-12-26 · Engine: Unity 7000.0.0b2 (Unity 7) + URP 17.7.0
**Budget: $0. This project uses free assets only.** All previously listed paid items, paid upgrades and paid alternatives were removed on 2026-12-25.
Sizes/ratings are from the Asset Store cache on 2026-12-25 (free listings may change or be delisted; add to "My Assets" to lock them in).
Unity 7 rule: native FBX/OBJ/DAE + PNG/JPG/TGA/HDR/EXR + WAV/OGG; materials re-authored to URP Lit/Unlit; no legacy shaders/scripts/DLLs; HDRP-only or raw glTF rejected. Asset Store items are Extension Assets (usable in the game, no raw redistribution).

## Vertical slice — wired & verified in Unity 7 (updated 2026-12-26)

Everything below is on disk and re-authored to URP 17.7 Lit/Unlit by `Assets/Editor/Ben10ArtPipeline.cs`
(menu `Ben10 > Art Pipeline + Rebuild Scene`, batch `-executeMethod Ben10ArtPipeline.BuildAll`).

| Layer | Source ($0, CC0) | Unity output | Count |
|---|---|---|---|
| World PBR materials | 16 AmbientCG sets (surface + 5 decal atlases) + 13 PolyHaven texture sets + 4 HDRIs | `Assets/Art/Generated/Materials/` URP Lit / Unlit (alpha-clip / emission), 2K `_BaseMap`, `_BaseMap_ST` = repeats per metre | **53 world materials** (24 AC/PH surfaces, 5 decals, 4 glass, 5 emit, 5 solid helpers, 10 extras) |
| Model prefabs | 75 PolyHaven CC0 models (FBX + embedded textures) → URP Lit re-author, LOD1+ stripped, kit bands pruned | `Assets/Art/Generated/Prefabs/<id>.prefab` + `CityArtCatalog` | **75 prefabs** |
| HDRI skies | PolyHaven 4K HDR: `canary_wharf_4k`, `modern_evening_street_4k`, `potsdamer_platz_4k`, `shanghai_bund_4k` | `Skybox/Panoramic` chosen by time/weather (`AtmosphereAndWeather.ApplySkyPreset`), procedural sky kept as fallback | **4 skies** |
| Catalog | `Assets/Resources/Generated/CityArtCatalog.asset` (`materials`, `prefabs`, `skies`, `Mat()`, `Prefab()`, `Sky()`) | loaded by `DenseVerticalSliceBuilder`, `AtmosphereAndWeather` | 1 asset |

**Model orientation fix (2026-12-26):** the pipeline now parents each FBX instance with
`SetParent(holder, false)` and **keeps the imported root transform** (scale/rotation) instead of forcing the
FBX root to identity. That was what laid the PolyHaven library on its back. Measured bounds after the fix:
`street_lamp_01` 0.70×3.87×0.39 m (upright), `quiver_tree_02` 0.87×1.47×0.88 m, `sofa_03` 2.73×1.12×0.93 m,
`utility_box_01` 0.52×1.12×0.43 m, `WetFloorSign_01` 0.30×0.63×0.36 m, `jacaranda_tree` 24.40×19.47×19.15 m.
No synthetic −90° rotation is applied any more (it double-rotated lamps/chairs).

**Hero facade kits (pruned by X band, `KitFacadeBands`):**
- `modular_urban_apartments_facade` — band X −19.0..−8.0 keeps 27 / 147 renderers → 57,114 tris, bounds 11.00 × 16.00 × 0.44 m.
- `modular_factory_facade` — band X −15.0..−4.0 keeps 34 / 192 renderers → 35,319 tris, bounds 11.00 × 28.00 × 2.60 m.
- `modular_chainlink_fence` (20 r / 89,232 tris) and `modular_street_seating` (16 r / 25,156 tris) are kept unpruned.
- Builder: `PlaceFacadeHero` + `BuildHeroTower` put **one** copy of each strip flush on the street face of a row-0 slot
  (east = urban apartments, west = factory, both near the spawn so they frame the street), scale X → slot frontage,
  Y → 90 % of slot height, Z ≤ 1.3 m, with a textured box body, floor bands, fins, lobby light, roof plant and collider behind.
  `jacaranda_tree` is used **once** (decimated to 463,659 tris, Blender), scaled 0.30 so its 7.3 m canopy fits the 5 m park strip.

**Optional free Asset Store items (still not downloaded, 403 without VPN):** 11 locked items + 9 proposed trees
are **not required** for the slice to run. They have drop-in slots in `Assets/Data/PENDING_ASSET_SLOTS.md`
(20 optional items, all $0). No paid item is listed or needed.

## Already done — PolyHaven CC0 starter (imported & compile-tested in Unity 7, exit 0)
- `Assets/Art/ThirdParty/PolyHaven/` — 10 PBR texture sets (2K JPG: diff/nor_gl/rough/ao/disp) + 4 HDRIs (4K HDR) = 209 MB, 54 files.
- Textures: asphalt_02, clean_asphalt, concrete_pavement, concrete_pavers_02, rectangular_facade_tiles_02, concrete_tile_facade, concrete_wall_008, brick_wall_02, blue_metal_plate, grey_cartago_02
- HDRIs: potsdamer_platz, canary_wharf, shanghai_bund, modern_evening_street

## Already done — CC0 Texture Pack Vol. 2 (downloaded 2026-12-26, $0, 240.0 MB, no login needed)
Direct CC0 downloads (ambientCG + PolyHaven), 2K JPG, native Unity import, no Asset Store/Unity account involved. No paid item was used.
- `Assets/Art/ThirdParty/AmbientCG/` — 21 sets, 109 JPG, 205.9 MB (2K Color / NormalGL / Roughness / AO / Displacement / Metalness / Opacity / Emission where available). Preview: `Previews/textures_vol2_preview.jpg`
  - **Interior** (8, 76.7 MB): Marble012 (white marble), Marble016 (black marble), Terrazzo013 (confetti terrazzo), Tiles074 (black/white checker marble — bistro/diner floor), Tiles107 (large white tiles), WoodFloor051 (light oak planks), PaintedPlaster017 (white plaster), OfficeCeiling001 (ceiling tiles + emission)
  - **Street** (6, 75.7 MB): PavingStones081 (geometric concrete pavers), Asphalt031 (clean asphalt), MetalPlates006 (diamond plate), MetalPlates008 (brushed steel panels), RoofingTiles013A (dark modern roof), Bricks066 (grey brick)
  - **Decals** (5, 43.2 MB, alpha Opacity map): RoadLines019A, RoadLines035B, ManholeCover001, Leaking001, GraffitiSet001
  - **Facade emissive** (2, 10.3 MB): Facade006 (glass curtain wall), Facade024A (night windows + Emission)
- `Assets/Art/ThirdParty/PolyHaven/Textures/` — +3 sets (34.5 MB): herringbone_parquet (oak), long_white_tiles (subway tile), dark_paneled_wood (dark wood wall) -> PolyHaven total 13 texture sets + 4 HDRIs, 240.0 MB.
- License: ambientCG = CC0 1.0, PolyHaven = CC0 1.0 (no attribution required; credits kept in `CREDITS.md` in each folder).

## Already done — CC0 Model Pack (PolyHaven Models, downloaded 2026-12-26, $0, 1.8 GB total incl. staging, no login/VPN needed)
Direct CC0 downloads (api.polyhaven.com -> dl.polyhaven.org), FBX + PNG/JPG/EXR textures, native Unity 7 import. Preview: `Previews/polyhaven_models_preview.jpg` (batch 1). Manifest: `Assets/Art/ThirdParty/PolyHaven/polyhaven_models_manifest.json` (90 entries; `storage`: assets|staging).
- `Assets/Art/ThirdParty/PolyHaven/Models/` — **75 models, 517 files, 907.1 MB** (Unity 7 batch import exit 0, 61 s; 75/75 FBX+meta). = batch 1 (38, 298.9 MB) + batch 2 (37, 608.2 MB: jacaranda_tree, pine_sapling_small, fir_sapling, quiver_tree_01/02, dead_tree_trunk(_02), dead_quiver_trunk, tree_stump_01/02, potted_plant_01/02, pachira_aquatica_01, calathea_orbifolia_01, anthurium_botany_01, fern_02, shrub_01-04, modular_factory_facade, modular_electricity_poles, modular_fire_escape, modular_chainlink_fence, modular_pipes, modular_industrial_pipes_01, modular_metal_gutter, modular_airduct_circular_01, concrete_road_barrier, large_iron_gate, security_light, utility_box_02, rollershutter_window_02/03, outdoor_table_chair_set_01, wine_bottles_01, food_apple_01).
  - **Street / urban (14)**: street_lamp_01, street_lamp_02, modular_street_seating, metal_trash_can, fire_hydrant, security_camera_01, security_camera_02, rollershutter_door, rollershutter_window_01, utility_box_01, exterior_aircon_unit, modular_urban_apartments_facade (147 r / 118k tris → band-pruned to 27 r / 57,114 tris), covered_car, concrete_road_barrier_02
  - **Cafe / restaurant / interior (24)**: CoffeeCart_01, bar_chair_round_01, dining_chair_02, round_wooden_table_01, modern_coffee_table_01, mid_century_lounge_chair, sofa_03, sofa_02, metal_stool_01, steel_frame_shelves_01, modern_wooden_cabinet, drawer_cabinet, wall_clock, modern_ceiling_lamp_01, caged_hanging_light, mounted_fluorescent_lights, hanging_industrial_lamp, WetFloorSign_01, potted_plant_04, korean_public_payphone_01, coffee_table_round_01, plastic_monobloc_chair_01, ceiling_fan, ArmChair_01
- `E:\BEN10 GAME\My project\_Staging\PolyHaven_Heavy\` — **15 heavy models, 1,639.4 MB, all 1k** (>500k tris each -> NOT under Assets so Unity 7 never imports them; needs Blender decimation before use): pine_tree_01 (17.4M tris), fir_tree_01 (7.85M), pine_sapling_medium (9.78M), tree_small_02 (4.65M), island_tree_03 (4.76M), island_tree_01 (3.73M), fir_sapling_medium (2.31M), island_tree_02 (1.76M), searsia_burchellii (1.43M), grass_medium_01 (1.61M), grass_medium_02 (1.04M), searsia_lucida (842k), didelta_spinosa (695k), leipoldtia_schultzei (654k), othonna_cerarioides (652k).
- Not available without VPN (still on Asset Store -> user downloads with Unity): 11 locked items (217600, 239419, 264015, 229716, 304424, 303479, 165785, 288783, 178395, 371506, 181470) + trees (404640, 279431, 301037, 404662, 389712, 142076, 179492, 232166, 260312). PolyHaven trees are 150k-17M tris (too heavy without Blender) -> skipped.

## LOCKED — FREE core (11 items, $0, 6,368.5 MB)
| # | ID | Asset | Size | Role / notes |
|---|---|---|---|---|
| 10 | 217600 | Coffee Shop Environment (Leartes Studios) | 402.5 MB | **LOCKED 2026-12-26.** Photoreal enterable cafe: 42 unique meshes, 3 LODs on complex assets, 54 PBR textures (2048/1024/512: base, normal, smoothness, metal, AO, opacity), collision, example scenes; tables, chairs, booth sofas, counter, menu boards, pendant lights, daylight windows. 4.75* (4), U2020.3.28/2021.3.6, HDRP + URP + Built-in. Verify URP material variant on import. |
| 11 | 239419 | Fast Food Restaurant Kit (Brick Project Studio) | 108.6 MB | **LOCKED 2026-12-26.** Enterable fast-food/diner interior: 70+ modular prefabs (walls, floors, ceilings, furniture, props, openable doors) + FPS demo scene; counter, drink station, booths, toilet doors; textures 256-4096. 4.6* (5), U2020.3.40, Standard/Built-in -> convert to URP Lit. Clean semi-realistic (slightly stylised) style. |
| 1 | 264015 | vrbn Studios Free Buildings URP Bundle 001 | 5,290.1 MB | Free skyline/office filler: 1508 assets (prefab/mesh pieces), 4 LODs, PBR metal/roughness, up to 8K atlases (TGA), parallax-occlusion interiors, modern high-rise + curved glass office + low-rise blocks. Listed for Unity 2021.3 URP ("lightweight"); only 2 ratings (avg 0) -> unproven, re-author materials to URP Lit. 5.3 GB download. **Only free modern glass-tower set found; verify on import.** |
| 2 | 229716 | European Forests - Realistic Trees | 198.0 MB | 51 tree prefabs (chestnut, spruce, etc.), 4 LODs (LOD0 ~15-29k tris -> ~50% per LOD), wind-animated leaves/bark, URP/HDRP; tested to Unity 6000.6.8. 4.0* (11). Forest species; moderate counts. |
| 3 | 304424 | Free Quick Effects Vol. 1 | 19.9 MB | 30 Shuriken effects: fire, flamethrowers x2, explosions x3, lightning x2, electricity, shockwave, sparks, smoke, tornado, muzzle flashes x2, projectiles x2, portals x2, meteor rain x2, implosion, shield, heals x2, hyperdrive, loot drops x2, rains x2; URP/HDRP/Built-in. 5.0* (25). |
| 4 | 303479 | Zap VFX - URP | 24.4 MB | 7 lightning colors + crackle SFX, URP-only, Unity 2023+ (tested to 6000.0.23). 5.0* (4). Covers lightning/energy; no dedicated ice. |
| 5 | 165785 | Human Melee Animations FREE | 12.7 MB | 94 clips, same rig/author as the melee set: idle, run 8-dir, strafe run, combat idles, take damage, death, 5 attack types. 5.0* (21). Base melee animation set. |
| 6 | 288783 | RPG_Animations_Pack_FREE | 26.9 MB | 284 assets, Humanoid, root-motion + in-place, "attack motions can be linked into combos", souls-like/RPG set, URP source. 5.0* (14). |
| 7 | 178395 | Human Character Dummy | 2.5 MB | Humanoid base dummies (masc/fem, multiple colors), Unity 6000.0.59; hero/enemy placeholder + recolor variants. 5.0* (29). |
| 8 | 371506 | Stylized Player Character (Free) | 78.5 MB | 30,682 tris, Humanoid + Mixamo-compatible, 2K/4K PBR, URP materials included, 3 in-place anims (idle/walk/run), no LODs; 0 avg (2 reviews, new). Hero placeholder. |
| 9 | 181470 | Survivalist character | 204.4 MB | Modular humanoid: 14 skeletal meshes, 4 ready characters, 12-19k tris, 2K PBR, Humanoid, URP/HDRP, 8 basic anims, no LODs; 4.0* (26). Enemy/NPC placeholder variants (strip demo controller on import). |

Locked subtotal: 6,368.5 MB ($0).

## DOWNLOAD LIST — links for everything locked (+ recommended trees)
Open each link while logged in, click **Add to My Assets**, then Unity -> Window -> Package Manager -> My Assets -> Download.
Locked, small first: 178395 (2.5 MB) · 165785 (12.7 MB) · 304424 (19.9 MB) · 303479 (24.4 MB) · 288783 (26.9 MB) · 371506 (78.5 MB) · 239419 (108.6 MB) · 229716 (198.0 MB) · 181470 (204.4 MB) · 217600 (402.5 MB) · 264015 (5,290.1 MB).
URL pattern: `https://assetstore.unity.com/packages/slug/<ID>` (e.g. https://assetstore.unity.com/packages/slug/217600).
Free trees (proposed, $0): 404640 (27.2 MB) · 279431 (96.5 MB) · 301037 (166.5 MB) · 404662 (379.0 MB) · 389712 (228.6 MB) · 142076 (111.3 MB) · 179492 (64.5 MB) · 232166 (23.6 MB) · 260312 (8.0 MB).

## PROPOSED FREE ADDITIONS ($0) — fill the gaps left by removing paid items
These are free Asset Store items; they need "Add to My Assets" + download in Unity Editor before import. Nothing here costs anything.

### A. Buildings / street-level block (works with locked 264015)
| ID | Asset | Size | Rating / Unity / pipeline | Role & caveat |
|---|---|---|---|---|
| **16272** | NYC Block #6 (NoneCG) | 428.5 MB | 4.42* (190), U5.6.1, Built-in era -> URP Lit conversion | 579 assets: 8 detailed realistic NYC buildings in 1 block + road lights, street lights, street furniture, roof details, 3 trees; 1.6M tris / 2.0M verts total, no LOD stated. **Only free realistic street-level block found.** Heavy: use as one set-piece block or selected buildings, add LOD/distance culling; verify textures/shaders on import. |
| 104029 | Fake Interiors FREE (Amplify Creations) | 52.7 MB | 5.0* (42), U2022.3.22, URP/HDRP 17.6 + preview support 17.7 | Optional shader for fake window interiors (floor/ceiling/props/wall textures) on buildings without modeled interiors; uses Amplify Shader Editor (included/compiled). Reduces need for interior geometry. |
| 318193 | Urban Road Pack Lite - Clean & Weathered (Carthage Studio) | 217.9 MB | 0* (1), U6000.0.24/.30, URP/HDRP | Optional road kit: 46 modular road prefabs (2-lane/4-lane, curbs, crosswalks, intersections) in clean asphalt + weathered orange styles, 4K textures, 2 materials/merged atlas, no LOD. PolyHaven asphalt/pavement already covers base ground; use only if modular road pieces are needed. |
| 269772 | Demo City By Versatile Studio (Mobile Friendly) | 282.7 MB | 5.0* (48), U2021.3.9, Built-in materials -> URP upgrade | Optional night-city + highway backdrop: 38 FBX models, 43 PNG textures (256-2048), 51 prefabs, PBR, no LODs, occlusion-culling oriented. Background/distant skyline only. |

### B. Street props (replaces the 24-prop paid kit)
| ID | Asset | Size | Rating / Unity / pipeline | Role & caveat |
|---|---|---|---|---|
| **377016** | Urban Props Pack (Rozity) | 142.7 MB | 0* (0), U6000.2.15, URP + Built-in | 158 assets, 18 meshes/prefabs, 70 textures 2K PBR (base/normal/metal/rough/AO), 68-7,780 polys, no LOD. Props include fire hydrants, trash cans, street lights, traffic cones, bench, barriers/bollards. **Main free street-prop set**; 0 reviews -> inspect textures/material names and add LODs/culling in scene. |
| **141604** | Free Street Props | 6.0 MB | 5.0* (4), U5.6.6, Built-in -> URP | 5 props with 1-2 LODs and 1K/512 PBR: barricade (1264/640/348 tris), bollard x2, garbage bin, fire hydrant. Small reliable supplement. |
| **407504** | Traffic cones and barriers | 22.4 MB | 0* (1), U6000.5.0, Built-in/URP/HDRP | 6 prefabs / 6 meshes: 4 traffic barriers + 2 cones (road sign, metal base, wood border), up to 2K PNG, FBX. Good construction/street dressing. |
| 139515 | Photorealistic Fire Hydrants | 18.3 MB | 0* (2), U2018.2.14, Built-in -> URP | 2K textures, different stencils/styles + plain red hydrant, optimized mesh. Optional hydrant hero prop. |
| 289333 | Wooden Street Bench | 54.5 MB | 0* (0), U2022.3.35, URP/HDRP/Built-in | 1 bench, 2,106 verts / 1,998 faces, 2K texture. Realistic park/street bench; optional. |
| 221011 | Modern Bench Pack | 79.7 MB | 0* (1), U2020.3.16, Built-in/URP | 8 bench prefabs (484-1,572 tris), 2K/1K albedo only, Standard; optional simple park benches. |

### C. Vehicles (replaces the premium muscle car)
| ID | Asset | Size | Rating / Unity / pipeline | Role & caveat |
|---|---|---|---|---|
| **305319** | Realistic Mobile Car #26 (Demo) (Surdov Vadym) | 32.7 MB | 5.0* (5), U2023.2.14, Built-in Standard -> URP Lit | **Free hero car pick.** Unique original design (not a copy of a real brand), 4 exterior body styles (A-D) via bumpers/spoiler, 4 LODs (Car A LOD0 64,315 -> LOD3 3,641 -> LOD4 212 tris; Car B/C/D 50k-64k), wheels separate with own 5 LODs (Wheel A 2,970 -> 29 tris, B/D similar), 4K body 4096x2048 / paint 4096x4096 / AO 1K, albedo + metallic-smoothness + normal + emissive maps, separate doors, steering wheel, detailed interior, animatable dashboard, collision, emissive lights. 34 assets. Verify rig/wheel pivots after import; URP Lit conversion. |
| **322054** | 1950s Classic Car #6 Variant | 29.4 MB | 0* (1), U2021.3.26, Built-in + URP/HDRP listed | **Free classic/secondary car.** `.dae` model, 4 LODs (40,905 -> 35,131 -> 14,003 -> 9,435 tris), 4K body textures x2, 26 textures, 20 materials, separate doors/wheels/steering wheel, functional doors, detailed undercarriage, 3 interior colors, low-poly 50s interior. Native .dae; convert materials to URP Lit. |
| **317900** | American Sedans: Taxi, Police, Classic (High Matters) | 4.6 MB | 5.0* (3), U2021.3.35, Built-in + URP | 6 cars: standard + stylized versions of sedan (10,342 tris), police (11,086), taxi (10,614), plus ~6k-tri stylized variants. Openable doors/hood/trunk (standard models), rotating steering wheel, removable radio, taxi roof ad, police lightbar. Mid-poly, lighter realism -> **background traffic** only. |
| 185778 | HDRP Lab Car Free - Realistic Car Model | 835.8 MB | 5.0* (20), U6000.4.0, HDRP-only | NOT selected: HDRP-only pipeline, 835 MB, includes scripts/controller/studio (violates free-of-HDRP-only rule and bloats project). |

### D. Animations (extends locked 165785 + 288783)
| ID | Asset | Size | Rating / Unity | Contents & role |
|---|---|---|---|---|
| **215058** | FREE - 32 RPG Animations (Blink) | 7.5 MB | 5.0* (25), U2019.4 | 32 anims, explicitly includes Roll Forward/Left/Right/Backward, Punch L/R, 1H/2H melee, magic attack, cast loop, bow, get hit, block, stunned, death, jump/fall + locomotion. Humanoid + Generic. **Covers dodge/roll gap.** |
| **65284** | RPG Character Mecanim Animation Pack FREE | 9.5 MB | 5.0* (315), U2019.4.11 / 2022.3.61 / 6000.0.47 | 88 anims, 246 assets. Highest-rated free general RPG clip library; videos show clips not in the free version -> verify exact clip list in-package (likely roll/dodge/combat). |
| **76699** | Fighting Motions Vol.1 | 3.7 MB | 5.0* (42), U5.4.2 | 25 karate/kickboxing clips (punches, kicks, damage), FBX, Humanoid. Hand-to-hand combo supplement. |
| **291284** | MC Sample - Believable 3D Animations (MoCap Central) | 25.5 MB | 5.0* (9), U2022.3.62, URP required | 120+ mocap clips, 30 fps, native Humanoid character, root-motion + in-place variants for some, fantasy/combat/modern/dance. Best free mocap quality sample. |
| **154271** | Human Basic Motions FREE (Kevin Iglesias) | 15.3 MB | 5.0* (156), U6000.0.59 | 118 anim files / 148 assets: standing idles, fall, jump begin/land, 8-dir walk/run, sprint, turns, talk; masc+fem, Avatar Masks, root+in-place. **Locomotion polish.** |
| 340690 | Human Soldier Animations FREE (Kevin Iglesias) | 17.3 MB | 5.0* (3), U6000.0.59 | 128 files: aim/shoot/reload with rifle/handgun/assault/bazooka, grenade, 2 hit reactions, 3 deaths, 8-dir run/walk, masks. Armed enemy/security NPC option. |
| 305932 | Brawler Animations - Free (SainDeveloper) | 5.8 MB | 5.0* (3), U6000.0.37 | 24 root-motion brawler anims + 1 mesh; small melee supplement. |
| 259680 | Zombie Monster Animations FREE (Kevin Iglesias) | 1.5 MB | 5.0* (6), U2022.3.50 | Idle, idle action, walk, attack, damage, death. Creature/undead enemy placeholder. |
| 215962 | Giant Animations FREE (Kevin Iglesias) | 11.4 MB | 4.0* (5), U2022.3.50 | Idle, walk, run, attack, damage for big characters (alien brute base). |
| 157920 | Human Crafting Animations FREE (Kevin Iglesias) | 9.8 MB | 4.95* (21), U6000.0.59 | 118 files: farming/fishing/gathering/hammer/mining; low priority for action slice. |

Suggested animation set: 215058 + 65284 + 76699 + 291284 + 154271 (61.5 MB), plus 340690 + 305932 + 259680 + 215962 (36.0 MB) if armed/creature enemies are needed.

### E. Trees (extends locked 229716; 278852 single-tree is NOT chosen)
| ID | Asset | Size | Rating / Unity / pipeline | Role & caveat |
|---|---|---|---|---|
| **404640** | FREE PLANE TREE (ZNS3D) | 27.2 MB | 0* (0), U6000.5.4, pipeline not stated -> verify | 1 realistic plane tree, 11.6 m tall x 10.5 m canopy, 17,488 faces (trunk 10,512 + leaves 6,979), 4K trunk base/normal, 2K alpha leaf base, no LOD. **Best free street tree**; duplicate 2-3 instances + LODGroup/billboard. |
| **279431** | Big Oak Tree FREE (DE Environment) | 96.5 MB | 5.0* (18), U2021.3.8, Built-in Standard only -> URP Lit | Photoreal oak: LOD0 47,716 -> LOD3 16,836 + 4-tri billboard, colliders, 2Kx4K bark/branch, translucency. Leaf translucency needs own URP shader or is downgraded. Hero park oak. |
| **301037** | Big Poplar Tree FREE (DE Environment) | 166.5 MB | 0* (2), U2021.3.8, Built-in Standard only -> URP Lit | LOD0 20,248 -> LOD3 8,198 + billboard, colliders, 4K bark/branch. Tall avenue/park accent; same URP caveat. |
| **404662** | World Trees - Northern Woodland | 379.0 MB | 0* (0), U6000.4.0, URP/HDRP/Standard | 16 prefabs / 4 species (Birch, Aspen, Elm, Hazel) x4, 12-23 m, 3,636-11,184 tris, 2K PBR PNG, FBX, no LOD. Woodland/park variety, not hero downtown. |
| **389712** | Free URP Riverside Plants & Trees | 228.6 MB | 0* (2), U6000.4.6, URP | 3 birches (LOD0 535 / 17,828 / 67,117 tris, LODs), dandelion, common reed. Park/riverside accents. |
| 142076 | Conifers [BOTD] | 111.3 MB | 4.48* (157), U5.6.3-2022.3, Built-in + URP | 4 conifers from Unity Book of the Dead demo, optimized, LODs, wind, translucency, terrain support. Forest backdrop only. |
| 179492 | Japanese Garden Pack | 64.5 MB | 4.0* (13), U2020.3.16, Built-in -> URP | 6 sakura + 4 Japanese maple + 5 black pine + rocks/torii, LOD0/1 + billboard, SpeedTree7 wind. Park/garden accents. |
| 260312 | Free English Oak Set | 8.0 MB | 0* (0), U2022.3.1, Standard | 3 oaks (10,313 / 10,081 / 7,985 tris), 2K leaf/bark, no LOD; sparse previews -> filler only. |
| 232166 | Realistic Pine Tree Pack | 23.6 MB | 5.0* (11), U2021.2.8, Standard | 6 pines (9.6k-16.5k tris) + plants/flowers, 1K-2K PNG; park/garden pine only. |

Suggested tree set: 404640 + 279431 + 301037 + 404662 + 389712 (897.8 MB); add 142076 + 179492 (175.8 MB) for conifers/sakura.

### F. VFX (extends locked 304424 + 303479)
| ID | Asset | Size | Rating / Unity / SRP | Contents & role |
|---|---|---|---|---|
| **109565** | Cartoon FX Remaster Free (Jean Moreno) | 12.8 MB | 5.0* (467), U2020.3.12/2021.3, URP + Built-in | 490 assets; stylized all-round effects from all 4 CFX Remaster packs, optimized custom shader (UV distortion/dissolve/shadows), camera shake + animated lights, HDR for Bloom. |
| **127325** | Particle Pack (Unity Starter Assets) | 160.2 MB | 4.35* (357), U2021.3-6000.3, URP + Built-in | 449 assets: fire, explosions, ice, dissolve + extra examples. Official Unity pack; do NOT import project-settings overrides. |
| **247933** | Magic Effects FREE (Hovl Studio) | 36.4 MB | 4.98* (62), U2021.3.15/2022.3.12, Built-in/URP/HDRP via SRP upgrade | 164 assets: 4 magic circles, 7 auras, 7 hits, 4 portals, 11 AoE, 3 explosions, 18 sparks, 6 slashes, 3 shields, 9 smoke, 4 environment; 32-1024 textures. Best free magic/aura/slash coverage. |
| **266226** | Free Fire VFX - URP (Vefects) | 8.9 MB | 4.76* (38), U2021.3-6000.0, URP | 96 assets: small/medium/big fire + smoke + floor fire + looping fire SFX. |
| **242574** | Trails VFX - URP (Vefects) | 28.6 MB | 4.64* (11), U2021.3-6000.0, URP | 129 assets: fire/water/electric/void/cosmos elemental trails + SFX. |
| **375130** | Free Blood VFX - URP (Vefects) | 24.6 MB | 5.0* (3), U2023.1/6000.0, URP | 183 assets: directional/omni splashes, ground splashes, lit/unlit shaders, colour/intensity adjustable -> hit feedback (recolor for alien goo). |
| **257086** | Cinematic Explosions FREE (Mirza Beig) | 148.8 MB | 5.0* (8), U2022.3.16, URP (Forward+/Deferred advised) | 3 lit + 4 unlit explosion/light prefabs + lit smoke + impulse-based camera shake/force system. |
| **273644** | Distortion Shockwaves VFX (Mirza Beig) | 6.7 MB | 4.21* (19), U2022.3.16/6000.0.30, URP | 3 procedural shockwave prefabs + rain with collisions/ripples; requires URP Opaque Texture enabled; pairs with 257086. |
| **344340** | Hologram VFX URP | 57.1 MB | 5.0* (6), U6000.0.58, URP | 48 assets: Shader Graph + VFX Graph hologram materials + projector/demo meshes. Use original designs only. |
| **289450** | Status and Auras FREE (Matthew Guz) | 4.4 MB | 4.75* (4), U2022.3.10, URP + Built-in | 9 aura/status prefabs; post-processing needed. |
| **284613** | Hit Effects FREE (Matthew Guz) | 12.4 MB | 4.57* (7), U2022.3.10, URP + Built-in | 10 hit prefabs (4 basic + 6 enhanced): melee/magic/impact; post-processing needed. |
| **351846** | Rain Particles | 0.5 MB | 4.9* (10), U6000.0.60, URP + Built-in | Rain streaks + ground splashes/ripples + bonus snow. |
| **351840** | Fog Particles | 7.0 MB | 4.86* (7), U6000.0.60, URP + Built-in | Soft fog/cloud particle prefabs. |
| **395420** | Free - URP Flipbook VFX Bundle Lite (Vefects) | 101.4 MB | 0* (2), U2023.1/6000.0.23, URP + Unity 6 | Free lite sample of Flipbook VFX / Combat Flipbook VFX / Pixel Craft VFX (stylized flipbook/pixel effects); 235 assets. Optional 2D/2.5D-style flipbook layer. |
| 401072 | Distortion VFX - URP (Vefects) | 27.4 MB | 4.0* (3), U2022.3-6000.0, URP | 105 assets: shockwave/heat-haze/energy distortion shader + materials. |
| 398182 | Wind VFX - URP (Vefects) | 54.3 MB | 5.0* (3), U2022.3-6000.0, URP | 152 assets: gusts, swirls, wind sheets, speed lines. |
| 305098 | VFX URP - Fire Package (Wallcoe) | 2.1 MB | 5.0* (12), U2022.3.20, URP | 14 fire effects, 2K flipbooks. |
| 345212 | Free Game VFX Collection (URP) | 4.7 MB | 5.0* (5), U2022.3.45, URP | 10 magic VFX prefabs, 1K PNG/TGA. |
| 254771 | ORBS VFX PACK | 11.2 MB | 5.0* (3), U2021.3.22, custom/HD/LW/Standard | 106 assets, 2K orb particle systems (energy/glow). |
| 218385 | Hit Impact Effects FREE | 8.9 MB | 4.6* (10), U2019.4.35, Built-in -> URP | 4 hits + 1 guard, 5 prefabs, simple/TGA sheets. |
| 200233 | Stylized Slash VFX | 2.6 MB | 5.0* (9), U2020.2.4, URP only | 5 slashes, 6 materials, 1 shader, VFX Graph 10.3.2 -> verify VFX Graph upgrade in URP 17.7. |
| 67834 | Simple FX - Cartoon Particles (Synty) | 0.2 MB | 4.83* (187), U2021.3.17, URP + Built-in | Tiny stylized particle set (blood/dirt/dust/explosion/fireworks/fire/steam); filler only. |
| 263326 | HQ Explosions Pack FREE (SparkFlow) | 345.8 MB | 5.0* (4), U2021.3.17, Standard | 6 realistic explosions, 8K flipbook textures, 64 frames; heavy 8K VRAM -> optional later. |

Suggested VFX set: 109565 + 127325 + 247933 + 266226 + 242574 + 375130 + 257086 + 273644 + 344340 + 289450 + 284613 + 351846 + 351840 + 395420 (609.8 MB). Add 401072 + 398182 + 305098 + 345212 + 254771 (99.7 MB) if distortion/wind/fire/magic/orbs variety is wanted.

### G. Free alien picks (proposed; replaces all paid alien options)
| ID | Asset | Size | Rating / Unity / pipeline | Role & caveat |
|---|---|---|---|---|
| **215878** | Alien (Different Skins) and Glowing Sword | 103.8 MB | 0* (0), U2020.3.30, Built-in -> URP | Humanoid rigged alien, 27,348 tris (+1,726-tri sword), 4K body / 2K sword, 3 skins (pink/blue/zombie), colour-changeable glow sword, 6 prefabs. **No animations** -> use with 165785/288783/215058 etc. Best free Asset Store alien body. |
| **335052** | Arachnid-Alien Head Lite | 7.6 MB | 0* (0), U2021.3.29, URP + HDRP | 36 bones, 15,470 verts, 9 in-place anims, 1K texture. Small alien critter/head set piece. |

No paid alien/character is needed: 181470 + 371506 + 178395 + 215878 + 335052 cover player, enemies, dummies, alien body and critter for $0.

### H. Cafes & stores — enterable interiors + exterior storefronts (all FREE, proposed)
Found 2026-12-26 in free cafe/shop/store/restaurant searches (`research7.json` 49 queries + `research8.json` 41 queries). Previews: `Previews/shops_preview.jpg` (first 6 screenshots each of 217600, 239419, 422952, 422960).

**Immersive (enterable) — cafe / food / store interiors**
**LOCKED 2026-12-26 (moved to LOCKED table above):** `217600` Coffee Shop Environment (402.5 MB — photoreal enterable cafe) and `239419` Fast Food Restaurant Kit (108.6 MB — enterable fast-food/diner interior, Built-in -> URP Lit).
| ID | Asset | Size | Rating / Unity / pipeline | Role & caveat |
|---|---|---|---|---|
| **145042** | Bakery - interior and props (Mixall) | 119.9 MB | 0* (0), U2018.4.19, Built-in -> URP Lit | Small realistic bakery interior: 12 models (room, 3 tables, rack, armchair, desks, 2 doors, window, basket, croissant, lamp, scales), 200-5,900 polys, 38 PBR textures (1K-2K). Fits quota; good as small enterable shop. |
| 440594 | Boba Tea Shop - Simulator-Ready | 330.0 MB | 0* (0), U2022.3.19, Built-in only -> URP | 344 prefabs / 252 models: 23 signature drinks + layered cups, bar equipment, cafe interior, LOD1 on 116 models, colliders; mostly 1K textures, includes 12 runtime C# scripts (review/drop on import; no door animations, moved via scripts). Stylised/flat look in preview -> optional alternative. |
| 425360 | Free Sample - American Diner / Cafe / Restaurant | 877.4 MB | 0* (0), U2022.3.62, URP + HDRP | Realistic interior + exterior sample: 35 prefabs (33 meshes + 2 lamps), 12-27,563 tris (avg 3,781), 63 textures 4K/2K, 20 materials per pipeline. Huge download and explicitly a "preview sample" -> optional only if a realistic diner interior is a must. |
| 125792 | Department of the bank - interior and props (Mixall) | 56.5 MB | 0* (0), U2021.3.15, URP + Built-in | Small modern bank hall interior + props: 9 models / 8 prefabs (room 40.9k tris, waiting chairs, office tables, client chair, window, door, electronics), 36 PBR textures (850-2048). Built for URP (scene pink in Built-in -> switch pipeline). Cheap immersive bank branch. |
| 267101 | Fresh shelving (Enozone) | 3.2 MB | 0* (1), U2021.3.14, URP | 1 modular grocery shelf, 192-478 tris, 7 tiling materials, 512 textures, collider. Minor store dressing only. |

**Exterior storefronts / street set pieces**
| ID | Asset | Size | Rating / Unity / pipeline | Role & caveat |
|---|---|---|---|---|
| **422952** | Dine & Dash FREE - Retro American Diner Exterior with Neon and Parking Lot (RetroStyle Games) | 216.0 MB | 0* (0), U6000.3.22, Built-in + URP + HDRP variants (Shader Graph 17) | **Best exterior pick.** Night neon diner building + rooftop DINER sign + parking lot, 79 FBX (316 prefabs = 79 x 4 variants), 66,134 tris, 63 textures mostly 2K (some 4K, 8K x 1K painted interior card behind clear glass), emissive maps, colliders. **Exterior only** — windows are painted interiors, not enterable. Fits quota. New listing -> verify. |
| **422960** | Gas & Dash FREE - Modular Gas Station Convenience Store with Interior (RetroStyle Games) | 312.1 MB | 0* (0), U6000.0.77, Built-in + URP + HDRP | **Enterable convenience store + exterior.** Modular single-storey shop on 3 m wall grid: interior shelves, counter, cash register, ice freezers, shelf products + paving and wall lamps; 25 prefabs, 14,414 tris, 61 PNG textures 4-2048 px (base, metallic/smoothness, normal, emissive), colliders, no LOD. Slightly over 300 MB. New listing -> verify. |
| **282511** | Gungjeon Bakery (Gwangju Arts & Culture) | 117.1 MB | 0* (0), U2021.3.9, URP, PBR | Real Korean bakery shopfront (opened 1973, Chungjang-ro): 14k tris, 3 texture sets, no LOD. Exterior storefront for neighbourhood street variety. |
| **282535** | Samhui Restaurant (Gwangju Arts & Culture) | 51.1 MB | 0* (0), U2021.3.9, URP, PBR | Real 3-storey Korean restaurant facade: 19k tris, 4 texture sets, no LOD. Exterior storefront variety. |
| 282531 | Jeon Byung Won Tailor Shop (Gwangju Arts & Culture) | 41.2 MB | 0* (1), U2021.3.9, URP, PBR | Real tailor shop storefront (opened 1987): 21k tris, 3 texture sets, no LOD. Store exterior variety. |
| 282536 | Sinseong Hats (Gwangju Arts & Culture) | 47.1 MB | 0* (0), U2021.3.9, URP, PBR | Real hat shop storefront: 14k tris, 4 texture sets, no LOD. |
| 282537 | Arirang Hanbok (Gwangju Arts & Culture) | 43.7 MB | 0* (0), U2021.3.9, URP, PBR | Real traditional clothing shop storefront (opened 1983): 11k tris, 4 texture sets, no LOD. |

Locked cafe/store pair: **217600 + 239419** = 511.1 MB. Suggested additional free cafe/store items: **422952** (diner exterior, 216.0 MB) + **422960** (enterable convenience store, 312.1 MB) + **145042** (enterable bakery, 119.9 MB) = 648.0 MB. Exterior-only pick: **422952 + 282511 + 282535** = 384.2 MB. All $0.

> Free cafe/store searches also returned mostly low-poly/cartoon sets — rejected: CoffeeShop Starter Pack 160914, Book Store Front 274980, Simple Cafe 258876, Poly Fast Food 448538, CozyShops Lite 401100/434900/425076/411482, Bakery Props Starter Kit 373736, Retro Diner 391942, Stylized Coffee Shop Props 368786, Cute and Cozy Coffee Shop 349428, Record Shop Lite 426500, jewelry shop 261543, Lite Grocery Store Pack 378776, Restaurant Interior Full Pack 153273 (0.5 MB, one texture), 3D Props Bakery Object 17167, Cute Supermarket Lite 302941, Low Poly Cute Bakery Building 229785, plus Korean_Style_Bar 312656 / USA Building With Terrace 240247 (HDRP-only, 1K, no UV) / Hotel Room Collection 214335 (room decor, not shop); PSX Convenience Store 429006 = PS1 style.

## OPTIONAL FREE EXTRAS (only if the slice needs them)
- 104029 Fake Interiors FREE — 52.7 MB, fake parallax window interiors (URP 17.7 preview support).
- 318193 Urban Road Pack Lite — 217.9 MB, 46 road prefabs, 4K textures, clean + weathered.
- 269772 Demo City By Versatile Studio — 282.7 MB, 38 FBX night-city models + highway, 51 prefabs, PBR, no LOD -> distant backdrop.
- 353008 Car garage shop - Game environment — 4,401.9 MB, 711 assets, 5.0* (3), Built-in/URP/HDRP, 79 prefabs, rigged garage doors, car lifts, workshop props, 512-4096 textures, 1.1M polys. Realistic interior location; 4.4 GB, only if a garage/workshop interior is in scope.
- 403336 Japanese Local City Sample Building A — 104.3 MB, 0* (0), U6000.3.27, URP 17.3 + Built-in: 1 standalone Japanese low-rise building, High/Mid/Low detail FBX, editable signs/lighting/window coverings. High quality but wrong architecture for a modern North-American downtown; optional side-street building.
- 425462 Japan Street Modular Pack Lite: Narrow Alley — 8.4 MB, 0* (0), U6000.5.9, URP + Built-in: 22 assembled narrow Japanese shop-houses (372 meshes, 106k tris total, 1K atlas + 4K signage, Shader Graph, colliders). Clean toon-ish alley; wrong style for core downtown, cheap optional side alley.
- 289333 Wooden Street Bench — 54.5 MB, 2K, 1,998 faces.
- 407504 Traffic cones and barriers included above in props.
- 318193 / 401072 / 398182 / 305098 / 345212 / 254771 listed above as optional extras.

## REJECTED / NOT CHOSEN (free, but fails style or tech bar)
- **278852 Japanese zelkova** — 436.7 MB, 5.0* (3), 2022.3.7 URP package, 4K, 310k tris, no LOD: single hero tree only; user rejected a single-tree pack. Not locked.
- **185778 HDRP Lab Car Free** — HDRP-only, 835.8 MB, scripts/studio/controller; not URP-friendly.
- **239452 (HDRP) NYC-like City Buildings Set** — HDRP-only, 1K textures, 55 buildings with pieces up to 845k tris, no LOD, 4.17* (6); fails HDRP-only/size/texel bar.
- **322054** is accepted (free classic car), **250981 Car 01 Sport 1960** rejected: explicitly "Cartoon style '60 car", 2k faces body/wheels.
- **313 / low-poly city/car sets**: 328170, 234785, 166617, 239474, 414228, 64427, 58899, 100348, 169972, 68048, 306443, 201466, 380946, 307453, 318845, 412320, 415904, 199814, 413784, 324778, 195200, 22085, 282425, 184453, 327313, 291522, 142826, 161085, 97669, 106648, 175064 (CyberPunk toon), 317900* (kept as traffic only), 250981 (toon), 353008* (optional interior) — stylized/low-poly or wrong art direction.
- **264015 / 377016 / 16272 / 305319 / 215878 / 395420 / 279431 / 301037 / 404640 / 404662 / 389712** have 0-2 reviews: free but unproven -> import test required.
- **Free stylized nature** 176906, 374760, 437534, 318366, 426260, 403082, 168396, 309458, 66155, 103208: 2-99 low-poly/cartoon/stylized trees, not realistic street trees.
- **405052 SpeedTree** — promo listing (0 MB / 1 asset), not a package.
- **327670 Japanese Garden 2 Free** — 2,104.4 MB bamboo/plants set, SpeedTree8, 4K; huge and not downtown.
- **130318 Urban building** — single small 2,082-tri brick building, 2022.2; not a street kit.
- **303398 Versatile Building Kit** — 15 medium-poly models, 4.2M tris total, 0 textures, no UV? flat blocky look.
- **441012 Urban Street Props Lite** — 292-572 tris, 1K color atlas, 5 props, Built-in only; too low-detail vs 377016.
- **289028 Urban Skyscrapers** — 126 simple towers, 2K standard textures, 0* (2); insufficient quality vs 264015.
- **425462 Japan Street Modular Pack Lite** — Japanese toon-ish narrow alley, not core.
- **330002 Furniture Mega Pack** — 1.7 GB interior furniture, URP, 2K, no LOD; not street props.
- Sketchfab CC-BY/CC0 realistic trees/cars: account needed, outputs glTF/FBX, no LOD/wind and IP/fan-art risk; PolyHaven models are 300k-17M polys (not real-time without Blender); PolyHaven textures/HDRIs already imported.
- Any Cartoon Network / Ben 10 / Omnitrix / alien IP names, logos or designs: prohibited; only original/generic placeholders.

## How to get the free items (no payment, no card)
1. Open `https://assetstore.unity.com/packages/slug/<ID>` (e.g. `/packages/slug/16272`) in a browser logged into the Unity account.
2. Click **Add to My Assets** for each free item.
3. In Unity Editor: Window -> Package Manager -> My Assets -> Download (and Import, or tell me the cache path / drop the `.unitypackage`).
4. Free Asset Store packages are cached under `%LOCALAPPDATA%\Unity\cache\AssetStore-5.x\<publisher>\...` after download; I can import + convert + verify in Unity 7.

## Import / verification checklist (after download)
- Import to `Assets/Art/Models/...`, `Assets/Art/Textures/...`, `Assets/VFX/...`, `Assets/Audio/...`; never overwrite existing scripts.
- Convert Built-in/Standard materials to URP Lit (alpha-clipped leaves, emission for lights/holograms, opaque textures for distortion).
- Verify Unity 7 batch compile + scene load, FPS/draw calls; replace PolyHaven-only blockout; enable Surface Cache GI, SSR, GTAO, ACES, subtle Bloom; fix `DestructibleProp` in Lock-On `FindTarget()`/`IsValidTarget` and cursor re-lock in `TargetLockCamera`.
- 16272 and 305319/322054 are from older/non-URP pipelines: test shaders, LODGroups, wheel pivots, lightmap UVs and material slots first.
