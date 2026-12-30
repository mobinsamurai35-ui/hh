# Lamplit

An open-world action RPG. Unity 7.0 beta, URP, C#. Needs the Input System and uGUI packages.

In Vesper, dark matter is power, and everyone is weighed by it. The King carries more than anyone alive.
Kian Daryan was born weighing nothing, which leaves room for the beings of the dark to live in him.

## Install

1. Clone this branch and open the folder in Unity 7 as a project of its own. Project settings and packages are included.
   Do not mix it with the Ben 10 version: several class names are the same.
2. For the photo materials run `Lamplit > Connect Art From Old Project`, or copy `Assets/Art` (with every `.meta` file) from the
   older project. Without it the city falls back to plain colours.
3. Run these once, in this order:

| Menu | What it does |
|---|---|
| `Lamplit > Set Up URP For The City` | Light, sky, shadows and after-effects |
| `Lamplit > Set Up Tollwarden` | The giant and his eleven clips |
| `Lamplit > Set Up People` | Kian, three husks, seven beings, citizens and courtiers become prefabs. Again after a model changes |
| `Lamplit > Make Light Meshes` | Lighter detail levels for the city's heavy props. Stays on the PC. Again after new props |
| `Lamplit > Build Vertical Slice Scene` | The scene, saved as `Assets/Scenes/Lamplit.unity` on the PC. Later it opens by itself with Unity. Then press Play: the city is generated on Play |

Sound, music and voices need no set-up. `Lamplit > Voice Booth` records the Persian voices.
To use packs you own: `Lamplit > Link Character Packs` and `Lamplit > Link Selected City Buildings`.

## Status, 30 December 2026

- Runs in Unity 7000.0.0b2 on the owner's PC (RTX 5070), without errors.
- 103 to 136 frames a second in the editor at 1920 x 886, 90 to 96 in a fight with eight enemies. No build has been made yet.
- Played by the automatic test only. The balance and the feel of the fight have not been tuned by a person yet.
- 95 script files. They type-check with 0 errors against Unity's public C# source.

## Documents

| File | For |
|---|---|
| `NEXT_CHAT_FA.md` | **For the owner:** the message that starts a new chat, in Persian |
| `CHAT_MEMORY.md` | **For Claude, first:** the owner, his words, how to work with him and his PC |
| `HANDOFF.md` | Decisions, state, checks, next steps |
| `ROADMAP_FA.md` | What is done, what is left, proposals, links to free plants, in Persian |
| `GAME_DESIGN_FA.md` | World, story, systems and open ideas, in Persian |
| `README_QA.md` | Controls, what to test first, and the automatic test |
| `CLAUDE.md` | Rules for making models and moves |
| `WHAT_IS_WHERE_FA.md` | Which branch and folder holds what, in Persian |
| `Web/play/README.md` | The browser preview |
| `Tools/human_base/LICENSE.md` | Licence of the base body the people were made from (CC0) |

## Where the parts are made

| Part | Tool |
|---|---|
| Kian, his face and clothes | `Tools/kian/` |
| Game bodies, weapons and all moves | `Tools/people/` |
| Simulated fire and molten iron | `Tools/fire/` |
| Beings | `Tools/sculpt_beings.py`, then `Tools/people/game_beings.py` |
| Tollwarden | `sculpt_tollwarden.py`, `tollwarden_stages.py`, `game_tollwarden.py`, `animate_tollwarden.py` |
| Cars | `Tools/build_car.py` |
| Music and sound effects | `Tools/music/` |
| City and palace | In code: `Assets/Scripts/City/` |
| Effects of the powers | `Assets/Resources/LampElement.hlsl`, `LampSpire.shader`, `Assets/Scripts/Combat/Elements.cs` |
| Interface | `Assets/Scripts/UI/`, `Assets/Resources/LampForge.hlsl` |
