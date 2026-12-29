# Ben10BellwoodUnity

Fan project. Unity 7.0 beta, URP, C#. Needs the Input System and uGUI packages.

## Install

1. Close Unity. In your project, delete the older copies of these scripts, then copy `Assets/` and `Tools/` in.
2. Open the project and run `Ben10 > Set Up URP For The City` once.
3. Run `Ben10 > Build Vertical Slice Scene`, then press Play. The city is generated on Play.

This repository holds scripts, one shader and tools. It has no models, textures, HDRIs, audio, `ProjectSettings`
or `Packages`, because they were not in the archive it was made from. Keep yours.

## Heavy props

Best quality, with your Blender 5.x:

```
blender --background --factory-startup --python Tools/blender_prop_lods.py -- Assets/Models LOD_Output --only street_lamp_01,jacaranda_tree,fire_hydrant,large_iron_gate,exterior_aircon_unit,potted_plant_02,metal_trash_can
```

Keeps 25% of the triangles at LOD0, 6% at LOD1 and 1.5% at LOD2. Import the results and Unity builds the LODGroup
from the names. Without Blender, use `Ben10 > Bake Prop LODs`.

## Your own packs

- `Ben10 > Link Character Packs` finds character packs already in the project, builds an animator for each and dresses
  the enemies and bosses with them. Check the choices in `Assets/Resources/CharacterModels`.
- Select a city pack's prefab folder, then `Ben10 > Link Selected City Buildings`. The city uses each model where it fits.

Without packs, everything falls back to generated stand-ins.

## Documents

- `CLAUDE.md`: pipeline rules for later sessions.
- `Tools/assets_specs`: part files for nine original designs. `python Tools/check_gaps.py --math` prints the height math.

- `DEVLOG_FA.md`: everything that changed, in Persian.
- `AUDIT.md`: the engineering audit and the Phase 0 toolchain plan.
- `README_QA.md`: controls and the QA handoff.
- `Tools/check_environment.ps1`: read-only check of Blender, GPU, Python and Unity on Windows.

`Previews/city_*.jpg` are drawn from the real generated city geometry in a separate viewer, not in Unity.
`Previews/mock_*.png` and `preview_aura.png` show the older interface.
