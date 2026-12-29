# Pending $0 Asset Store Slots (drop-in manifest)

**Status:** the playable vertical slice is already fully visual with CC0 assets on disk
(AmbientCG 21 sets, PolyHaven 15 texture sets, 4 HDRIs, 75 models re-authored to URP Lit).
Nothing in this file is required for the game to run. It lists the **20 optional free Asset Store
items** the user still has to click "Add to My Assets" for (Asset Store returns HTTP 403 without
VPN/login), and exactly where each one plugs in when it arrives.

Every item below is **$0**. No paid assets, no HDRP-only packages, no raw glTF, no Sketchfab IP models.

---

## 1. Quick contract for every imported pack

1. Create `Assets/Art/ThirdParty/AssetStore/<ID>/` and import the package there (keep URP variants,
   delete HDRP/Built-in duplicate scenes and demo cameras/lights if Unity asks).
2. FBX/props → drop under `Assets/Art/ThirdParty/AssetStore/<ID>/Models/<asset_id>/<asset_id>.fbx`
   plus a `textures/` sibling folder using PolyHaven naming (`*_diff_2k`, `*_nor_gl_2k`, `*_rough_2k`,
   `*_metal_2k`, `*_ao_2k`, optional `*_alpha_2k`). `Ben10ArtPipeline` already scans that layout.
3. Run `Ben10` → `Art Pipeline + Rebuild Scene` (or batchmode `-executeMethod Ben10ArtPipeline.BuildAll`).
   The pipeline fixes texture importers (normal maps / linear masks), authors URP Lit materials, strips
   LOD1+ and builds prefabs into `Assets/Art/Generated/Prefabs/<asset_id>.prefab` + `CityArtCatalog`.
4. If the pack needs custom placement, add it in the marked slot in
   `Assets/Scripts/City/DenseVerticalSliceBuilder.cs` (one file; method names below are unique) and in the slot table below. Keep the shared helpers:
   - `P(id, at, yaw, scale, collide)` / `PRaw(id, at, yaw, scale, false)` – bottom-centre aligns any catalog prefab.
   - `PlaceFacadeHero(id, side, inner, zCenter, width, height, depth)` + `BuildHeroTower(...)` – applies a thin
     facade strip (local Z = depth, front = local −Z) flush on the street face of a row-0 slot, with a textured box body.
   - `WallDecal(...)`, `FlatDecal(...)`, `Box(...)`, `Solid(...)`, `Blocker(...)`, `PointLight(...)`.
   Useful anchors: Smoothy plaza = east row 0 index 2 (`BuildSmoothyPlaza`); hero kits = east row 0 index 1
   (`modular_urban_apartments_facade`) and west row 0 index 1 (`modular_factory_facade`); park = west side
   `z −11.5 … 15`, `x −16 … −11`. Columns `row` 0..2, `perRow = 10`, two 4 m alleys on row 0 (`i == 2`, `i == 6`).

**Hard rules that must not be broken when adding assets**

| Rule | Why |
|---|---|
| Root of prop prefab at bottom-centre, Y up, +Z forward, real-world metres | `P()` and all gameplay anchors assume it |
| Materials → `Universal Render Pipeline/Lit` (or our `Bellwood/UIAdditive` for UI) | anything else renders pink in URP 17.7 |
| No `LODGroup` with broken LODs; pipeline strips `*_LOD1..n` children | keeps triangle budget |
| Keep road lanes, spawn `(0, 0.1, -54)`, vehicles `(±4, 0, -48)`, NPC/venue spots and `ParkActivities` apple cart `(-13.5, 0.15, 13)` clear | gameplay colliders/spawns |
| `jacaranda_tree` stays the only >400k-tri hero; `modular_urban_apartments_facade` / `modular_factory_facade` max 1 copy each | triangle + draw-call budget |
| Characters need a separate visual child (capsule replaces it) and wheeled cars need wheel pivots as children | controllers drive those transforms |

**Controls reference (unchanged):** `WASD` move, `Space` jump / hold to fly (alien), `C` descend,
`F` interact / talk / shop / arcade (unified), `H` gift, `1-0` Omnitrix dial, `Tab`/`Esc` menus,
`O` skip 3 hours, `G` cycle weather.

---

## 2. Character + animation slots (currently capsule placeholders)

| Slot ID | Asset Store ID | Free item | Target files | What the slot expects | Verification |
|---|---|---|---|---|---|
| `CHR_PLAYER` | **371506** | Stylized Player Character (Free) | `Models/371506/player_371506.fbx` | Humanoid rig, 30.7k tris, 2K/4K PBR, idle/walk/run in place. Drop as `visualRoot` child of `Player` in place of the capsule body; keep capsule scale off the visual | Animator has Humanoid avatar; no root motion drift; materials URP Lit |
| `CHR_NPC` | **181470** | Survivalist character | `Models/181470/survivalist_*.fbx` | 4 ready modular characters, 12–19k tris, Humanoid, 8 basic anims. Replace `CitizenAndNPCSpawner` capsule visuals | Strip demo controller/scripts; strip LOD-less duplicates to 2–3 variants per street |
| `CHR_DUMMY` | **178395** | Human Character Dummy | `Models/178395/dummy_*.fbx` | 2.5 MB humanoid dummies, recolorable. Use for pedestrians / crowd / enemy grunt poses until 181470 is in | URP materials after conversion |
| `ANIM_MELEE` | **165785** | Human Melee Animations FREE | `Animations/165785/*.controller` + clips | 94 clips: idle, 8-dir run, strafe, combat idle, hit, death, 5 attacks. Retarget to the Humanoid rigs above | Loop flags, no missing avatar, root motion off |
| `ANIM_RPG` | **288783** | RPG_Animations_Pack_FREE | `Animations/288783/*.controller` | 284 Humanoid assets (root + in-place, combos). Use for alien/boss movesets | Avatar mask for upper body on attacks |
| `CHR_ALIEN` | *(optional, already in locklist)* 215878 | Alien (Different Skins) and Glowing Sword | `Models/215878/...` | Humanoid alien body 27.3k tris, 4K/2K, 3 skins. Maps to `UltimatrixFormManager` non-human forms | 0 star item → import-test first |

Controller hook: `ActionPlayerController.visualRoot` (set in builder `SpawnPlayer`) — swap the two
capsule `AddMesh` calls for `P("CHR_PLAYER", ...)` under `visualRoot` and skip `forms.FormChanged`
recolor for non-capsule visuals. Enemy meshes: `SpawnEnemy` `AddMesh(go.transform, capsule, ...)`.
Keep `CharacterController` dimensions (height 2, radius 0.4; enemy 2×size) regardless of mesh.

---

## 3. VFX slots (currently `CombatVfx` procedural beams/bursts)

| Slot ID | Asset Store ID | Free item | Target | What it covers | Notes |
|---|---|---|---|---|---|
| `VFX_QUICKFX` | **304424** | Free Quick Effects Vol. 1 | `Assets/Art/ThirdParty/AssetStore/304424/Prefabs/` | 30 Shuriken effects: fire, flamethrower ×2, explosion ×3, lightning ×2, electricity, shockwave, sparks, smoke, tornado, muzzle flash ×2, projectile ×2, portal ×2, meteor rain ×2, implosion, shield, heal ×2, hyperdrive, loot ×2, rain ×2 | URP variants included; keep particle materials URP/Particles/Unlit |
| `VFX_ZAP` | **303479** | Zap VFX – URP | `.../303479/Prefabs/` | 7 lightning colours + crackle SFX | URP only, Unity 2023+ (tested 6000.0.23) → verify in Unity 7 |

Drop-in point: `CombatVfx` (procedural) is called from `AlienAbilityController`, `TestEnemySouls`,
`AtmosphereAndWeather` lightning. Create `Assets/Scripts/Combat/VfxCatalog.cs` (Resources) that maps
`Beam/Burst/Explosion` calls to instantiated prefabs, falling back to current procedural code when
absent. **No changes needed today** – procedural VFX are tinted correctly and do not use URP pink shaders.

---

## 4. Skyline / building shells (currently 60 procedural URP towers + 2 real hero kits)

| Slot ID | Asset Store ID | Free item | Target | Placement | Budget rule |
|---|---|---|---|---|---|
| `BLD_SKYLINE` | **264015** | vrbn Studios Free Buildings URP Bundle 001 | Convert to prefabs → `CityArtCatalog` | Row 1 + row 2 skyline (the lightweight `AC_Facade006` / `AC_Facade024A` box towers, `BuildBackTower`) and optionally row 0 non-hero slots via `BuildTower` | 5.3 GB, 1508 pieces, 4 LODs; keep LOD0 or LOD1 ONLY, prefer 1 prefab per massing slot, ≤ ~35k tris per tower; must stay URP Lit re-author |
| `INT_CAFE` | **217600** | Coffee Shop Environment (Leartes) | Interior prefab set | Replace the procedural Smoothy terrace/backdrop (`BuildSmoothyPlaza`, east row 0 index 2: glass front at x = 15.8, terrace x = 11…15.8) or place as enterable café behind a row 0 lobby | 42 meshes, 3 LODs, 54 PBR textures; verify URP variant on import; keep 1 interior instance |
| `INT_FASTFOOD` | **239419** | Fast Food Restaurant Kit | Interior prefab set | Second storefront interior (west row 0 index 4 or east row 0 index 4) behind a glass front | 70+ prefabs Built-in → batch-convert to URP Lit with pipeline; 1 instance |

Until they arrive: Smoothy plaza (`BuildSmoothyPlaza`) is built from `PH_concrete_pavers_02`,
`AC_Terrazzo013`, glass (`GlassGreen`/`GlassBlue`), `EmitPink`/`EmitTeal` neon, `CoffeeCart_01`, tables and potted
plants; rows 1–2 are boxy URP Lit towers using Facade006/Facade024A + PH facade/brick/concrete textures.
Real hero kits on row 0, **one copy of each**: `modular_urban_apartments_facade` (east, index 1, opposite spawn side
of the Smoothy plaza) and `modular_factory_facade` (west, index 1) — both placed by `PlaceFacadeHero`/`BuildHeroTower`
so the two facades frame the street right where the player spawns.

---

## 5. Trees (currently 1 decimated PolyHaven jacaranda hero + quiver trees/shrubs)

| Slot ID | Asset Store ID | Free item | Tri budget | Where |
|---|---|---|---|---|
| `TREE_HERO` | **404640** | FREE PLANE TREE (ZNS3D) | 17.5k | 1 more hero street tree at park north end; replaces extra jacaranda copies |
| `TREE_OAK` | **279431** | Big Oak Tree FREE | 47.7k LOD0 → 16.8k LOD3 | second park hero canopy (west side) |
| `TREE_POPLAR` | **301037** | Big Poplar Tree FREE | 20.2k LOD0 | avenue accent along the park edge |
| `TREE_WOODLAND` | **404662** | World Trees – Northern Woodland | 3.6–11.2k × 16 | row 0 back planters + plaza trees |
| `TREE_RIVERSIDE` | **389712** | Free URP Riverside Plants & Trees | 17.8k / 67k / 535 | park shrubs + birches |
| `TREE_CONIFER` | **142076** | Conifers [BOTD] | with LODs | distant filler beyond world bounds only |
| `TREE_JAPANESE` | **179492** | Japanese Garden Pack | LOD0/1 | optional park accent |
| `TREE_PINE` | **232166** | Realistic Pine Tree Pack | 9.6–16.5k | optional |
| `TREE_ENGLISH_OAK` | **260312** | Free English Oak Set | 8–10.3k | optional filler |
| `TREE_FOREST` | **229716** | European Forests – Realistic Trees | 15–29k LOD0 | replaces remaining procedural tree cards |

Most are Built-in or Standard → convert to URP Lit; leaf translucency is optional. Existing hero:
`jacaranda_tree` decimated with Blender to 463,659 polys at
`Assets/Art/Generated/Models/jacaranda_tree_decimated.fbx` (one copy, park centre).

---

## 6. Vehicle slot (currently 2 procedural vehicles from `ArcadeVehicleController`)

The DX and Kevin arcade cars are built in code (`ArcadeVehicleController.BuildBody`) with the fixed
correct colours (DX = green body + black stripe, Kevin = black body + green stripe). To drop a real
car model: instantiate under the vehicle root, add child wheel transforms named `WheelFL/FR/RL/RR`
at wheel centres, and let `ArcadeVehicleController` rotate those pivots; remove the body primitives.
A free Asset Store candidate should be added to `ASSET_LOCKLIST.md` (wheel pivots already separated).

---

## 7. Verification checklist after any drop-in

1. `Ben10 → Art Pipeline + Rebuild Scene` completes with zero `[PIPE] WARN` misses for new IDs.
2. `Ben10 → Validate Play Mode` (or `-executeMethod Ben10Validation.RunFromBatch`): **PINK = NONE**,
   new prefabs appear under "Top triangle contributors", triangles stay under the agreed budget.
3. Play 60 s: walk street, enter park, talk (`F`) to 2 NPCs, break apple cart (`H` gift still works),
   buy at Smoothy, play arcade (`F`), check `O` (time) and `G` (weather) still swap HDRI sky + lamps.
4. Delete failed imports from `Assets/Art/ThirdParty/AssetStore/<ID>/` and re-run pipeline; it rebuilds
   `Assets/Art/Generated/Materials`, `Prefabs` and `Assets/Resources/Generated/CityArtCatalog.asset` from scratch.
