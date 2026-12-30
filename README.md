# Lamplit

An open-world action RPG. Unity 7.0 beta, URP, C#. Needs the Input System and uGUI packages.

In Vesper, dark matter is power, and everyone is weighed by it. The King carries more than anyone alive.
Kian Daryan was born weighing nothing, which leaves room for the beings of the dark to live in him.

## Install

1. Clone this branch and open the folder in Unity 7 as a project of its own. Project settings and packages are included.
   Do not mix it with the Ben 10 version: several class names are the same.
   For the photo materials, copy `Assets/Art` (with every `.meta` file) from the older project into this one's `Assets`.
   Without it the city falls back to plain colours.
2. Run `Lamplit > Set Up URP For The City` once.
3. Run `Lamplit > Build Vertical Slice Scene`, then press Play. The city is generated on Play.

Tollwarden is the first finished being, with eleven clips: run `Lamplit > Set Up Tollwarden`. The three cars in `Assets/Resources/Cars` need no
set-up. Kian, the three husks and four citizens are in `Assets/Models`: run `Lamplit > Set Up People`. Sound is made in code and needs nothing. Everything else falls back to generated stand-ins. To use packs you own: `Lamplit > Link Character Packs` and `Lamplit > Link Selected City Buildings`.

## Status

- Type-checked against Unity 7000.0.0b2's public C# source: 0 errors, 0 warnings in 67 files.
- Progression, the tree, vows, grafts, hunters' rewards and saving were tested outside Unity. So was the city's geometry.
- **Not yet run in the Unity Editor.** The feel of the styles, the new menu page and the frame rate are untested.

## Documents

- `HANDOFF.md`: start here to continue the work: decisions, state, checks and next steps.
- `GAME_DESIGN_FA.md`: world, story, systems and open ideas, in Persian.
- `README_QA.md`: controls and what to test first.
- `CLAUDE.md`: pipeline rules.
- `WHAT_IS_WHERE_FA.md`: which branch and folder holds what, in Persian.
- Cars: `build_car.py`. The hero: `Tools/kian/clothes.py` drapes his clothes, then `Tools/kian/kian.py final` dresses and renders him. His body starts from the MakeHuman base mesh in `Tools/human_base` (public domain, CC0; only its data is used). `sculpt_kian.py` is his first sketch. The other seven beings: `sculpt_beings.py NAME OUT`.
- The palace is built in code: `City/PalaceMesh.cs` (both states) and `City/KingPalace.cs`. Its weathered stone: `Resources/LampStone.hlsl`. The interface's metal: `Resources/LampForge.hlsl`.
- Tollwarden's tools, in order: `sculpt_tollwarden.py`, `tollwarden_stages.py`, `game_tollwarden.py`, `animate_tollwarden.py`.
