# Lamplit

An open-world action RPG. Unity 7.0 beta, URP, C#. Needs the Input System and uGUI packages.

In Vesper, dark matter is power, and everyone is weighed by it. The King carries more than anyone alive.
Kian Daryan was born weighing nothing, which leaves room for the beings of the dark to live in him.

## Install

1. Start from an empty Unity 7 URP project and copy `Assets/` and `Tools/` in. Do not mix it with the Ben 10 version:
   several class names are the same.
2. Run `Lamplit > Set Up URP For The City` once.
3. Run `Lamplit > Build Vertical Slice Scene`, then press Play. The city is generated on Play.

Tollwarden is the first finished being, with eleven clips: run `Lamplit > Set Up Tollwarden`. There are no other models yet, and no audio, `ProjectSettings` or `Packages`. Everything falls back to generated
stand-ins. To use packs you own: `Lamplit > Link Character Packs` and `Lamplit > Link Selected City Buildings`.

## Status

- Type-checked against Unity 7000.0.0b2's public C# source: 0 errors, 0 warnings in 63 files.
- Progression, the tree, vows, grafts, hunters' rewards and saving were tested outside Unity. So was the city's geometry.
- **Not yet run in the Unity Editor.** The feel of the styles, the new menu page and the frame rate are untested.

## Documents

- `GAME_DESIGN_FA.md`: world, story, systems and open ideas, in Persian.
- `README_QA.md`: controls and what to test first.
- `CLAUDE.md`: pipeline rules.
- Tollwarden's tools, in order: `sculpt_tollwarden.py`, `tollwarden_stages.py`, `game_tollwarden.py`, `animate_tollwarden.py`.
