# Lamplit: handoff for the next Claude

Read `CHAT_MEMORY.md` first (the owner and how to work with him), then this, `ROADMAP_FA.md` (done and left, part by part), `CLAUDE.md` (pipeline rules) and `GAME_DESIGN_FA.md` (world, story, systems). It tells you what the owner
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
| Effects | Embers and connected effects. **Coloured rings are ugly**: never draw them. Large, high, exaggerated: "more than a bit of animation on the asphalt" |
| Effects and strength | The exaggeration is **only** in animation, effects, objects and show. No element may become stronger by it. The balance is to be tested by playing |
| Interface | Dark, deep, rich. Emblem, bars and frames are one piece of metal that each being takes over |
| Palace | Iranian: ziggurat, very wide stair, throne arch, columns, windcatchers, fire on top. Not Chinese or Japanese |
| Palace, King alive | In between: still beautiful, clearly wrong. The all-black version with a cage of thorns was too much |
| Palace, King dead | The beautiful lamp-lit version. Light climbs the stair and burns the darkness off |
| Hero, clothes | Black trench coat, secret-agent feeling, tall black boots. The long blue wool coat was rejected |
| Hero, hair | Straight, a little longer, black |
| Hero, face | Handsome, serious, defined jaw. Brows close to the eyes. **Hunter eyes: open, sharp, piercing, gripping. Never drooping or sleepy** |
| Hero, face and hair | **Final since 2026-12-30: do not touch.** Narrower cheekbones, a little cheek, hair choice d |
| Interface | The approved design is in the whole game: lozenges, portraits, small lamps for on and off, no slider switches. The frame changes smoothly from its crest downwards |
| Effects, colours | No red or green flashes. Every light is an ember or a being's own light |
| Beings and Magic | Magic 0: one being beside him, 3: two, 6: three, 8: he can become one, 10: awaken. Each one present holds 17% of his light |
| Crowds | Few people, few cars; no cars moving in districts the King holds |
| People | Held districts: very few, lying on the ground, sitting in despair, or walking slowly and slumped. Freed districts: alive. Near the palace: courtiers who live well |
| Way to the palace | Asphalt, square, bridge over black water, wall and great gate, court of broken columns, then the stair. The owner asked for it |
| Animation | **First priority.** Smooth, complete, many frames: Kian and the husks are made at 165 keys a second, the crowd at 60 |
| Powers | They grow by use, five ranks. Basic at first, without solid objects; spectacular at the end. Old Night is pure black and sharp, **no eyes** |
| Speed for others | An RX 580 should hold 60 at 1920 x 1080. Do not lower the effects without need: use the graphics page |
| Enlarging the world | **Stopped by the owner on 30 December, 18:37**, until he says otherwise |
| Map | Wanted like GTA 5 or The Witcher: large living nature and four cities, each with its own character, no two houses alike. Winding alleys, details of its own in every region. Parked |
| Whole look | The palace and city were "a bit cartoonish" on 2026-12-30. Stone, windows and hero were redone since; not yet approved |
| World | Living districts and weight-based hunters are approved. The large green area is the King's Garden, west of the city: it is alive because the Court pours the stolen life there |
| Hero, eyes | Number 5, the wolf eyes. Built into `Tools/kian` and the game model |
| Kitewright, Reefbound, Palimpsest | Redone after the owner's notes: Kitewright darker, busier, colder; Reefbound has eyes; Palimpsest is an ancient ibex of scrolls and clay. New pictures shown, not yet approved |

**Waiting for the owner:** "Add to My Assets" on the free packs below; a verdict on music, sounds, the way to the palace, weapons, beings, people and
the new effects; his voice recordings; and whether to start his save afresh (see 30 December, evening).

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
| Beings in the game | `Assets/Models/Beings`, made by `Tools/people/game_beings.py` from the sculpts of `Tools/sculpt_beings.py`; `Combat/BeingSoul.cs` lights them |
| Weapons and styles | `Tools/people/arm_kian.py` (shapes, sizes in `Tools/assets_specs/kian_weapons_parts.json`), `Tools/people/style_moves.py` (moves), `Combat/KianArms.cs` |
| Life on top of clips | `Combat/LivingBody.cs`: feet on real ground, leaning, looking, breath, cloth and wings that trail |
| Way to the palace | `City/KingsGate.cs`, a third part of `CityDistricts`; the walkable stair is in `KingPalace.PalaceStairs` |
| Self test | `Editor/LamplitSelfTest.cs` and `Editor/LamplitSpeed.cs`: `Lamplit > Play And Photograph` plays the game by itself, with a save of its own. `README_QA.md` lists the parts |
| Effects | `Resources/LampElement.hlsl` and `.shader`, `LampSpire.shader` (solid crystal, horn, slab), `Combat/Elements.cs` |
| People | `World/CitizenAndNPCSpawner.cs` (who, how many, in what state), `World/CrowdBody.cs`, `World/RoyalCourt.cs`; bodies by `Tools/people/game_citizens.py` |
| Speed | `City/LightMeshes.cs` with `Lamplit > Make Light Meshes`, `City/PropLod.cs` |
| Big map, parked | `World/Land.cs` makes the terrain. Not used by the game. `Tools/preview_land` draws it. `Tools/preview_land/Towns.cs` plans Tallow, Merrow, Pelleh and six villages: type-checked, **never run once** |
| Powers by rank | `Progression/PowerMastery.cs`; `Elements.Grown(rank)`; simulated fire in `Resources/Fire`, made by `Tools/fire` |
| Fires that stand | `City/CityFire.cs`: bowls on the palace way and the stair |
| Graphics page | `Core/GraphicsChoice.cs`, `FullMenusUI.BuildGraphics` (F1) |
| Developer mode | `Core/DeveloperMode.cs` (F10) |
| Recorded steps | `Tools/people/recorded.py` with `Tools/people/steps` (CMU motion capture, free to use) |
| Old game | `_Old_Game/`: everything that came from the Ben 10 project, as text, outside the build |
| Sound | Files made by `Tools/music`, in `Resources/Audio`. `Core/WorldSound.cs` places them, `Core/AudioManager.cs` plays them, `Core/VoiceBook.cs` speaks, `Core/SoundForge.cs` is the fallback in code |
| King's Garden | `City/KingsGarden.cs`, a second half of `CityDistricts` |
| Hero, picture model | `Tools/kian/`: `recipe.py` (face), `head.py` (skin, eyes, hair), `clothes.py` (cloth simulation), `kian.py` (outfit, light, camera), `eyes.py` (options) |
| Other beings | `Tools/sculpt_beings.py NAME OUT` |
| Web pages | `Web/interface` and `Web/feedback_board`. Published copies: https://claude.ai/artifact/VxunjbiQk8RWvcZS4Y4QMC and https://claude.ai/artifact/Fv13CXTyniGwA3j8zWaPb2 (private to the owner's account) |

## State of each part, 30 December 2026, evening

| Part | State |
|---|---|
| Code | 95 scripts. Type-checks with 0 errors against Unity 7000.0.0b2 |
| Unity | Runs on the PC, 0 errors. Numbers under "evening" below. Tested by the self test only; the owner has not played it for long. No build has been made |
| Hero | Game body with final face and hair, five weapons, 63 clips. Hair does not move yet and he does not blink |
| Seven beings | In the game: 16,000 to 29,000 triangles, own skeletons, 11 clips each, called and worn |
| Tollwarden | Finished and animated |
| Cars | Three, with wheels and three detail levels |
| Enemies | Latch raider, kiln brute and needle warden: bodies, textures, 13 clips each |
| People | Man, woman, elder, worker, lord and lady. Good for a crowd, not for a close-up. Named characters still use these bodies |
| Human bosses | Stand-ins |
| Effects | Every power has things that rise from the ground, solid pieces, rubble, light and a shaken camera |
| Sound, music | In the game. Never judged by a person |
| Voices | All lines written, booth ready, nothing recorded. A microphone was never tried |
| Balance | Never tuned by playing |
| Browser preview | Older moves of Kian. **Speed on a real graphics card was not measured** |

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

`ROADMAP_FA.md` has every part with its state, and my proposals. In short:

1. Ask how walk, blows and powers feel; fix what he names. Then the free grass packs, once he has pressed "Add to My Assets".
2. A build outside the editor, and its speed. Then the GPU Resident Drawer (off now; the city makes 5,700 draw calls and the picture waits for the processor, not the card), light instancing, 165 pictures a second.
3. Clips for starting, stopping and turning. Hair that moves, blinking, a face that reacts.
4. The Auctioneer as a real boss: body, moves, fight. Then the other three. The King must be fought in the palace, not at the harbor (`QuestAndStoryManager`, chapter 8, `Place`).
5. Faces for the named people. Reefbound, Palimpsest and Stillheron at the level of the fire.
6. The Gardens without repetition: alleys, insides of houses, grass that bends. The large world only when he says so.

The PC is reached through the desktop app: bundles go to `TestPictures/packN.tgz` and `unpack2.py` there puts files in place, leaving alone what the owner edited (`CHAT_MEMORY.md` has the steps).

### Free Unity assets that fit (found, **not** downloaded, ask first)

| What | Asset Store package | Size |
|---|---|---|
| Trees | European Forests, Realistic Trees 229716 | 198 MB |
| Plants | Free URP Riverside Plants and Trees 389712 | 229 MB |
| Conifers | Conifers BOTD 142076 (proposed to the owner) | 111 MB |
| Grass and flowers | Grass Flowers Pack Free 138810 (proposed) | 55 MB |
| Rocks | Customizable Rocks and Cliffs PBR Sample 305629 (proposed; a review says its URP materials need fixing) | 125 MB |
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

## 30 December 2026, afternoon: feet, marks, sound, mist, store packs
- **Feet.** `LivingBody` holds the ball of a foot where it touched the ground (`Hold`), lifts a foot that is on its way, and takes a small step instead of dragging. `Steer` turns the hips towards where he goes while the chest stays on the enemy; `CombatMotion.StepBack` plays the walk the other way round. `ActionPlayerController.Gather` gives him real starts and stops; locked on, backwards is slower than forwards. Test part `feet` measures it: 0 to 1.2 cm of sliding per metre at a steady pace, up to 10 cm in all while starting (a first, cruder measurement halfway through the work gave 8 to 59 per metre; the state before it was never measured).
- **Small map.** Marks are drawn signs with their own light: `mark_self`, `mark_foe` (two eyes), and the goal is the lamp flame, also in the world. `CityMap.Surroundings` also covers the garden and the way to the palace.
- **Mist** round lamps: `LampMist` with `Resources/LampMist.shader`. Light motion blur and deeper contact shadow are on.
- **Sound.** Eight takes of every frequent sound, shuffled so none comes twice in a row; separate ones per weapon and ground.
- **Store packs.** `Lamplit > Download / List / Import Chosen Store Packs`. European Forests is in `Assets/Realistic Tree` (not in git). The other packs need the owner to press "Add to My Assets"; the 2.5 GB cliff pack waits for his later yes.
- Hit light and the enemy's parry cue are weaker and warmer: they whitened the whole picture.
- **Music** is written and calculated in `Tools/music` (`band.py` the instruments, `score.py` the notes): `python3 score.py OUTDIR`, then ffmpeg to `Assets/Resources/Audio/*.ogg`. One theme (D A | Bb A | G F G | A) in six pieces: `city`, `city_hunt` (drums over the same chords), `city_free` (same tune, warm chords), `boss`, `rival_battle`, `palace`. `AudioManager.PlayNight` runs the three city layers side by side, so the drums come in on any beat when an enemy hunts him. Test part `music`. A file of the same name replaces a piece. If a file is missing, `SoundForge` still makes the old one.

## 30 December 2026, later: wrists, elements, foley, voices
- **Moves.** `Tools/people/check_moves.py MOVES.blend` reads finished clips: order of hips, chest and hand; joints that pop; elbows and knees past their limit; loop seams; the weapon inside the body. It found that hands turned over by 150 degrees in one frame in nearly every armed blow. `animate_human.py` now has a true grip axis per hand (`thumb`), picks the easiest elbow over the whole clip (`settle`), limits forearm and wrist, rolls the edge by angle (`edge`), carries the weapon round the body (`clear`) and calms the free arm (`free_arm`). Worst jump: before 9842 deg/s per frame, now 1858. Still open: in 13 clips the weapon touches the body for a few frames. Armed body: `/home/claude/game/kian_e/kian_game_v05.blend` (its own `Lantern` joint; `LivingBody` lets it swing).
- **Elements.** `Resources/LampElement.hlsl` draws nine kinds of matter (what flies, a line, a mark on the ground, a shell, bent air); `Scripts/Combat/Elements.cs` places them. `Ability.Style` decides which. Preview without Unity: the same file runs as GLSL. Test part `elements`.
- **Foley.** `Tools/music/foley.py OUTDIR` builds every sound effect in layers, then ogg to `Resources/Audio/Sfx/KEY_N.ogg` with `index.txt`. Nothing is taken from other games. `SoundForge` stays as the fallback.
- **Voices.** `Resources/Voice/lines.txt` holds all lines (id, who, takes, English, Persian, how). `Lamplit > Voice Booth` records them into `Resources/Voice/fa/ID_N.wav`; `VoiceBook` says them. The page with all lines is made by `Tools/voice_page.py` (`Web/voices`), private copy: https://claude.ai/artifact/5QcbbF99Vpru6MRr73Sg5H. Recordings are the owner's voice: ask before putting them into the public repository. Test part `voices`.

## 30 December 2026, 16:15: Kian had lost his moves, and casting
- **What went wrong.** Running `Set Up People` a second time deleted and rebuilt `Kian.controller`. Unity's imported copy of his prefab then had no controller, so from about 15:15 (Tehran), perhaps a little earlier, to 15:57 he stood frozen in one pose in the game. Beings, enemies and townspeople were never touched by it: they get their controller from the library in code.
- **What stops it now.** `CharacterModelLibrary.Move` hands every body its moves when it appears and logs an error if there are none; the setup refills the same controller file; the self test starts with the line `moves of Kian: N clips`. A foot test that measured nothing says NOT MEASURED instead of 0.0.
- **LivingBody** looks at all meshes, not the first one, to know whether a body is on screen (the first may be a weapon that is put away).
- **Casting.** The `Cast` clip existed but nothing played it. `CombatMotion.Gesture` plays it with every power: whole body when standing, a second layer from the spine up (`Kian Above.mask`) when moving. A being uses its own blow. Test part `casting`.
- Feet on the final build: 0.0 to 0.6 cm for each metre while going, up to 10 cm in the first step off.

## 30 December 2026, evening: speed, people, moves, tall effects
- **The self test used to write into the owner's save.** Until about 16:30 on 30 December every test run saved into his file (rank 30, a large Mass, titles he never earned). It now has
  its own, `lamplit_selftest.json`. His file was left alone; he may want to start afresh and has to say so.
- **Speed**, in the editor at 1920 x 886, average frames a second, before and after:

| Place | Before | After, first and last run | Million triangles before, after (hours differed) |
|---|---|---|---|
| Start street | 108 | 112, 106 | 14.2, 8.6 |
| Gardens | 132 | 116, 112 | 2.3, 1.9 |
| Old town | 117 | 118, 109 | 7.5, 4.3 |
| Civic square | 129 | 131, 115 | 1.9, 4.0 (long shadows of a low sun) |
| Harbor | 126 | 136, 120 | 1.8, 2.2 |
| Heights | 120 | 120, 113 | 4.3, 2.7 |
| Palace way, now with its court | 138 | 121, 111 | 2.1, 3.1 |
| King's garden, nothing changed there | 133 | 131, 126 | 3.7, 3.8 |
| Fight with eight | 85 | 94, 90 | |

  So the average did not get better, and drifts down by a few frames the longer the editor has been open. Same hour, light meshes on or off: 8.6 against 13.1 million triangles in the
  start street, card 2.39 against 2.73 ms, frames a second equal. Memory in use 2512, now about 2330 MB; moves 254, now 68 MB although there are 90 more.
  The longest frame of a fight was 787 ms. In eight later runs it was 14 to 320 ms. The long ones are now `Idle` or `WaitForGPU`: the editor or the card waiting. What the game itself
  still does late is 10 to 29 ms, once each, probably Mono compiling a method at first use; a build with IL2CPP would not. **Next step for speed: make a build and measure that.**
  What was wrong: about ten sounds of each fight were read from disk while it ran (now `Resources.LoadAsync`, `AudioManager.Shelve`); effects were built in the middle of the first
  blow (now while the city loads: `CombatVfxKit.Warm`, `Elements.Stock` and `Rehearse`); every line nobody has
  recorded was looked for on the disk at the moment it should be said (`VoiceBook.Recorded`); the save was written while the picture waited (`SaveManager.Write`, now beside the game); moves were kept nearly uncompressed; heavy props were drawn in full from any distance. What did not change: the average outside of fights. There the processor's own work in the editor is the limit, the
  card waits (2 to 3 ms of 8). `Lamplit > Make Light Meshes` must be run again after new props.
- **People.** `CitizenAndNPCSpawner` decides by district: held (5 people: `Slumped Grieve Lying Rock Beg OnBack`, or `SadWalk`), the last living street (6, tired), freed (18).
  Those who are down get up when their district is freed or Kian lights a lamp beside them; those who walked bent straighten up. `RoyalCourt` has 20 fixed places on the square and in
  the court of columns; they are gone once the King has fallen.
- **Cloth and hands.** In the rest pose a coat's skirt hangs beside the hand. Part of it was tied to the hand and flew up with it, and Kian drew a strip of leather after every raised
  hand. `Tools/people/free_hem.py IN OUT` cuts these ties. Bodies now: Kian `game/kian_e/kian_game_v06.blend`, people `game/people_d/NAME_game_v02.blend` (work files, not in git).
- **New moves.** Kian: `Idle2` to `Idle4` (looks round, glove, lantern), `Sheathe` (weapon goes home with a hand on it). Husks: `Notice` (a scream when they first see him from
  more than 6 m; they stand still for about a second meanwhile), `Idle2`. `CombatMotion.PlayAside` and `Scream` play them. Test part `asides`.
- **Effects** stand up out of the ground: `Elements.Eruption`, `Later`, `Stand` (drawn, `LampElement` shape 5) and `Raise` (solid, `LampSpire`). A throw opens the road behind him and
  along its way. **Show only**: no damage, reach or cost was changed, and none may be.
- **Interface.** Notices wait in line when there is no room, instead of covering the name of the place.
- **Reflections** run at full resolution: at half, still water showed steps.
- Open: named characters and bosses still wear crowd bodies; the lantern at Kian's hip lights his chest very strongly in dark streets; pairs of townspeople stand close together.

## 30 December 2026, 18:55: ranks, simulated fire, recorded steps, settings, developer mode
- **Fire** is simulated (`Tools/fire/burn.py`, 3D fluid; `pour.py`, molten iron): sheets of 64 pictures, red how hot, green how much it covers, blue the light on the soot. `LampElement.shader`, `_Sheeted` 1 fire, 2 iron over fire,
  3 a fire that never ends. A fire lights the street as long as it burns (`Elements.Shine`, `hold`). Seen in Unity: good.
- **Ranks.** Uses 0, 10, 30, 70, 150 give ranks 1 to 5. Size, height, number of pieces, bursts and solid objects grow; damage, reach and cost do not.
- **"Fps drop while striking".** Measured: a power costs 0 to 6 of 105 pictures a second. What he felt was the hit pause: `Time.timeScale` 0.05 for 45 to 120 ms at every blow. It is off now (`Hitstop.Whole`, in the graphics page);
  only the striking arm sticks and the victim shudders (`Hitstop.Bite`). Measured, but not yet judged by him.
- **Steps.** Walk 1.75, run 4.6, sprint 7.4 m/s come from recordings, fitted to his legs. Hips and shoulders turn against each other (`twist`). `StrideSync.Sprints`, `CombatMotion` state `Sprint`; Left Alt strolls at 1.85 m/s.
  The controller runs at 4.7 and sprints at 7.8. Feet: 0.0 cm for each metre while going; **starting a sprint 25 cm, starting diagonally backwards 52 cm in all**. `check_moves.py` still names 16 clips, mostly a weapon that brushes the body.
- **165 keys**: `KEYS=165 python3 Tools/people/animate_human.py BODY.blend OUT keeper` (or `husk`, `brute`, `needle`). Kian.fbx is 32 MB, GitHub's limit is 100.
- **Graphics page**: seen in Unity. The four presets were **not** measured; that Medium holds 60 on an RX 580 is a calculation (that card is about 4.6 times weaker; ours needs 2.4 to 2.9 ms).
- **Developer mode**: works. After the last picture its text was moved so that lines do not overlap; that was not seen again.
- Last code on the PC: see `Tools/pc_link/ON_PC.txt`.
- **Not yet seen in Unity:** packs 60 and 61 (self test without the film writer; `LamplitSceneMenu.OpenWithTheEditor`, which opens or builds the scene when Unity starts on an empty page). They type-check only.
  First thing in the next chat: open Unity, look for errors in `Logs/Editor.log`, run the test parts `menus powers feet`.
