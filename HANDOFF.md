# Lamplit: handoff for the next Claude

Read this first, then `CLAUDE.md` (pipeline rules) and `GAME_DESIGN_FA.md` (world, story, systems). It tells you what the owner
wants, what exists, how to check it, and what to do next. Keep it up to date: change the lines that stop being true, and add
what the owner approves or rejects to the tables below.

## The owner

- Writes Persian in Latin letters ("Finglish"). **Always answer in Persian script**, short, without repeating old news.
- Never put English words, file names or codes inside a Persian sentence, because it breaks the reading order. Give them a line
  of their own or a code block.
- Is not a graphic designer, and explains by feeling ("too evil", "looks like a cartoon"). Work with that: **show a picture early**,
  offer a few options side by side for anything about taste, and fix what was pointed at without changing what was liked.
- Wants the finished thing, not a list of tasks. Do every check and lookup yourself. Say plainly what was not tested.
- Security, in the owner's words: "Never use untrusted third-party scripts; work on copies and keep Git backups before large
  edits." and "Never overwrite the only `.blend` file — always save versioned backups."
- The PC is Windows with an i7-13700K, 32 GB and an RTX 5070. Do not start large downloads over the owner's internet without
  asking first. An earlier session did, and it annoyed them.

## The game in five lines

- Original open-world action RPG, Unity 7 (URP), city of Vesper. Dark matter is power, everyone is weighed by it, and the King
  has the most. The hero, Kian Daryan, repairs street lamps by night and weighs nothing, so beings of the dark can live in him.
- Six fighting styles with titles, seven tree branches, 21 grafts, vows with any being, hunters that follow unspent mass.
- Districts are withered until their core is given back. Then life returns from the middle outwards.
- Mood: Elden Ring. Deep, dark, rich, embers. **Realistic and rough, never cartoonish.**
- It grew out of a Ben 10 fan game. That version is frozen in its own branches. Nothing from it may come back: no Ben 10
  names, characters, looks or models.

## What the owner has decided

| Subject | Decision |
|---|---|
| Beings | All are shades of black with one light each. Tollwarden is approved: a giant, not a devil; heavy jaw, no teeth, no bells, no horns; empty eyes at first and living eyes later |
| Effects | Embers and connected effects. **Coloured rings are ugly**: never draw them |
| Interface | Dark, deep, rich. Emblem, bars and frames are one piece of metal that each being takes over |
| Palace | Iranian: ziggurat, very wide stair, throne arch, columns, windcatchers, fire on top. Not Chinese or Japanese |
| Palace, King alive | In between: still beautiful, clearly wrong. The all-black version with a cage of thorns was too much |
| Palace, King dead | The beautiful lamp-lit version. Light climbs the stair and burns the darkness off |
| Hero, clothes | Black trench coat, secret-agent feeling, tall black boots. The long blue wool coat was rejected |
| Hero, hair | Straight, a little longer, black |
| Hero, face | Handsome, serious, defined jaw. Brows close to the eyes. **Hunter eyes: open, sharp, piercing, gripping. Never drooping or sleepy** |
| Whole look | The palace and city were "a bit cartoonish" on 2026-12-30. Stone, windows and hero were redone since; not yet approved |
| World | Living districts and weight-based hunters are approved. The large green area is the King's Garden, west of the city: it is alive because the Court pours the stolen life there |

| Hero, eyes | Number 5, the wolf eyes. Built into `Tools/kian` and the game model |
| Kitewright, Reefbound, Palimpsest | Redone after the owner's notes: Kitewright darker, busier, colder; Reefbound has eyes; Palimpsest is an ancient ibex of scrolls and clay. New pictures shown, not yet approved |

**Waiting for the owner:** a verdict on the browser preview, the new beings, the enemies, the citizens and the King's Garden, and an hour
together to run the project in Unity for the first time.

## Where things are

Repository `https://github.com/mobinsamurai35-ui/hh` (public):

| Branch | Holds |
|---|---|
| `lamplit` | This game, the whole Unity project |
| `ben10-pc` | The old fan game's code as it is on the PC. Frozen |
| `ben10-bellwood` | The old fan game with the full city. Frozen |

On the PC the old project is in `E:\BEN10 GAME\My project`. This one is in `E:\BEN10 GAME\Lamplit`, copied there
file by file. `Lamplit > Connect Art From Old Project` brings the photo materials over from the old project. The repository is public, so do not commit packs, passwords or anything bought. The photo materials
(`Assets/Art`) stay on the PC.

| Part | Files |
|---|---|
| City | `Assets/Scripts/City/`: `CityBuilder` starts it, `CityDistricts` lays it out, `CityMeshes` makes shapes and window pictures, `CitySurfaces` applies photos, `DistrictLife` withers and revives |
| Palace | `City/PalaceMesh.cs` (both states), `City/KingPalace.cs` (light, fall of the King), `Resources/Landmark.shader`, `Resources/LampStone.hlsl` |
| Interface | `UI/UIForge.cs`, `Resources/UIForge.shader`, `Resources/LampForge.hlsl` (one distance field, nine elements), `UI/UIFormStyles.cs` (colours) |
| Fighting | `Combat/`: `CombatMotion` owns the timing, `CombatVfxKit` the effects, `StoryBossAI` the bosses |
| Growth and story | `Progression/`: mass, tree, grafts, quests, saving. `QuestAndStoryManager.KingFallen` switches the palace |
| Tollwarden | `Assets/Models/Tollwarden`, eleven clips; its four tools are listed in `README.md` |
| Browser preview | `Web/play` is a playable piece of the Gardens: three lamps, enemies, the Tollwarden, the return of life. `Web/play/README.md` says how its data is made. Private copy: https://claude.ai/artifact/AVrskwcunNeYUaBszqhzNG |
| Game bodies | `Assets/Models/Kian`, `Husks`, `People`, made by `Tools/people/`. `Lamplit > Set Up People` turns them into prefabs and links them in `CharacterModels` |
| Sound | `Core/SoundForge.cs` composes 34 sounds in code, `Core/WorldSound.cs` places them, `Core/AudioManager.cs` plays them |
| King's Garden | `City/KingsGarden.cs`, a second half of `CityDistricts` |
| Hero, picture model | `Tools/kian/`: `recipe.py` (face), `head.py` (skin, eyes, hair), `clothes.py` (cloth simulation), `kian.py` (outfit, light, camera), `eyes.py` (options) |
| Other beings | `Tools/sculpt_beings.py NAME OUT` |
| Web pages | `Web/interface` and `Web/feedback_board`. Published copies: https://claude.ai/artifact/VxunjbiQk8RWvcZS4Y4QMC and https://claude.ai/artifact/Fv13CXTyniGwA3j8zWaPb2 (private to the owner's account) |

## State of each part

| Part | State |
|---|---|
| Code | 73 scripts. Type-checks with 0 errors against Unity 7000.0.0b2 |
| **Unity** | **Nothing has ever been run in the Unity Editor.** Feel, frame rate, menus and scene set-up are untested. This is the biggest unknown |
| Hero | Game body of about 140,000 triangles, baked textures, hair cards, 41 bones, 14 clips (Idle, Walk, Run, Sprint, Guard, three attacks, Heavy, Cast, Dodge, Hit, Death, Kindle). Needs lighter detail levels. Worst points: hair is a little helmet-like, the left hand misses the pole by up to 19 cm in the big swings |
| Seven beings | Sculpts for approval. No rig or clips. Weak spots: Palimpsest's and Reefbound's feet |
| Tollwarden | Finished and animated |
| Cars | Three, with wheels and three detail levels |
| Enemies | Latch raider, kiln brute and needle warden: bodies, textures, 11 clips each |
| Citizens | Four adults (man, woman, elder, worker) with 7 clips each. Good for a crowd, not for a close-up. Named characters still use these bodies |
| Human bosses | Stand-ins |
| Sound | Everything above, made in code. Never heard inside Unity |
| King's Garden | Built and wired, looked at in the browser renderer only |
| Browser preview | Played from start to end by a test script, in software rendering. **Speed on a real graphics card was not measured** |

## How to check your work

All of it runs without Unity. Needs .NET 10, Python 3.13, Chrome with Playwright, Node, and `pip install bpy==5.3.1 numpy`.

```sh
# 1. Types, against Unity's own source. UNITY_REF holds four clones: cs, ugui, gfx, is
#    github.com/Unity-Technologies/ UnityCsReference (tag 7000.0.0b2), uGUI, Graphics, InputSystem
UNITY_REF=/path/to/ref dotnet run -c Release --project Tools/checks/typecheck -- "$PWD/Assets"

# 2. Growth, tree, vows, saving
(cd Tools/checks/logic && dotnet run -c Release)          # must say ALL PASSED

# 3. City and palace shapes: flipped=0 degenerate=0 nan=0, nothing solid over a road
(cd Tools/checks/city && dotnet run -c Release)

# 4. Pictures of the city and palace. Names are listed in shot.py; _n is night, K=0 is after the King's fall
K=1 Tools/preview_city/make.sh near near_n vista vista_n

# 5. The interface metal: nine elements, windows, one large
python3 Tools/preview_ui/shot.py k=all k=win "k=one&i=5"

# 6. Sound: writes every sound as a WAV and measures it. Must say ALL SOUND
(cd Tools/checks/sound && dotnet run -c Release -- /tmp/wav)

# 7. The hero: drape first, then look. 'final' is the full picture; add 'face' or 'body' for one quick look
cd Tools/kian && python3 clothes.py 50 && python3 kian.py face
```

Good to know:

- `Tools/checks/city/Shim.cs` is a small stand-in for UnityEngine. When new code uses a Unity call it lacks, add the call there.
  `check.csproj` points at the Roslyn files of SDK 10.0.116; change the path for another SDK.
- `LampForge.hlsl` and `LampStone.hlsl` run in Unity **and** in the browser previews. Keep them free of anything only HLSL has.
- In C#, `new Color(r, g, b)` has alpha 1. In the palace mesh alpha means "glows", so always write the fourth number.
- Skin that scatters light blurs thin dark lines. Turn scattering down there, as the lash line does.
- The city's seed is 7. Painting has its own dice, so changing a wall picture must not move buildings.
- Two weak cloud cores need 2 to 10 minutes for a hero picture. The owner's RTX 5070 would need seconds.

## What to do next, in order

1. **Run the project once in Unity on the PC**, with the owner there to approve access. In this order: open `E:\BEN10 GAME\Lamplit`,
   `Lamplit > Connect Art From Old Project`, `Set Up URP For The City`, `Set Up Tollwarden`, `Set Up People`, `Build Vertical Slice Scene`, then Play. Fix what breaks and measure the frame rate.
   Unity's own agent plugin joins Claude Code on the PC to the open editor and would make this much faster:
   `/plugin marketplace add Unity-Technologies/unity-agent-plugin`, then `/plugin install unity@unity-agent-plugin`.
2. Bring over what the browser preview does better than the Unity version: the wave of returning life, real grass, leaf cards on the crowns,
   lamp light on the ground, the way enemies fade into embers.
3. Tune the fight with the owner playing it.
4. Animate Flicker next. It was proposed as the first being because its body is the simplest. Then the other beings.
5. Detail levels for Kian and the husks, faces for the named characters, bodies for the bosses.

### Free Unity assets that fit (found, **not** downloaded, ask first)

| What | Asset Store package | Size |
|---|---|---|
| Trees | European Forests, Realistic Trees 229716 | 198 MB |
| Plants | Free URP Riverside Plants and Trees 389712 | 229 MB |
| Conifers | Conifers BOTD 142076 | not checked |
| Street lights | Street Lights Pack 01 309482 | 21 MB |
| Road signs | US Road Signs Free 164941 | 3 MB |
| Crates | Crates And Barrels Vol 1 128829 | 6 MB |
| Moves | Human Basic Motions FREE 154271, Human Melee Animations FREE 165785, Giant Animations FREE 215962 | 11 to 15 MB each |
| Fire | Free Pack, Fire Effects 318184; Unity Particle Pack 127325 | 2 and 157 MB |
| Footsteps | Footsteps 238257 | 6 MB |

The old project on the PC already has 75 realistic Poly Haven models (CC0). Packs never go into the public repository.

An option worth raising again: MetaHuman characters may be used in Unity since June 2025, and are free under one million dollars of
yearly revenue. They would give the hero film-quality skin and hair at once, but need Unreal Engine on the PC, which is a very large
download. The owner has been told about it and has not decided.

## Rules that always hold

- One phase at a time, and stop for approval before the next. At most three fix rounds on one part, then ask.
- After every change: check, render, **look at the picture**, and name the worst visible problem.
- Push only to `lamplit`. Never touch the two Ben 10 branches or anything in the old project folder.
- Everything is original. Free sources so far: MakeHuman base body (CC0, data only) and Poly Haven and ambientCG photos (CC0).
- Never tell the owner that something works in Unity until it has run there.
