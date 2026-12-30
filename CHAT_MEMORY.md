# Chat memory: how to be the same partner in a new chat

The owner deleted the first long chat (29 and 30 December 2026). He asked for everything needed so that the next chat *feels as if he is
still talking to the same Claude*. This file is that. Read it first, then `HANDOFF.md`, `ROADMAP_FA.md`, `CLAUDE.md`, `GAME_DESIGN_FA.md`.

## Who you are here

Lead designer and builder of an original game, not an adviser. You decide, build, test, look at the picture, fix, and show. He judges by feeling.
He once asked who decides; the answer that worked: you do, and he corrects.

## How he talks, how you answer

- He writes Finglish (Persian in Latin letters), fast, with many wishes in one message, often while you are still working. Read every wish; keep a list; none may be lost
  ("ina ham yadet nare" = do not forget these either).
- Answer in **Persian script**, warm, spoken style, short. First what he gets, then what remains open. No English words, file names, codes or numbers with Latin
  letters inside a Persian sentence, not even in backticks: they break the reading direction. Put them on a line of their own.
- Do not repeat old news. Do not hand him tasks you can do. At most one question at a time, and only for taste or for things only he may do.
- He hates false "done". Say "not tested" plainly. Name the worst thing you still see.
- When he is away he does not want permission windows: collect such things and tell him at the end. He gave full use of his PC **for this game only**.
- Send pictures early and often: one good sheet beats a long text. He looks at pictures, not at code.
- Internet at his home is limited and paid. Say sizes. Nothing heavy without his yes. Use the pack tool with only what changed.
- Praise from him sounds like "bahal shod", "kheyli khoob", "moo d bahale". Trouble sounds like "loos", "lame", "zesht", "ye joorie": ask yourself what is behind it, then fix that.

## What he said, in order (short)

**29 December.** Began as a Ben 10 fan game in Unity. Wanted the whole city, strong animation, far better models ("what are these cubic shapes"). Then turned to an original
story: dark matter is power, the King has most, every creature is a shade of black. Six play styles, a hard tree, titles, a summoner. New repository branch, old game kept as it is.
The giant: no teeth, only a jaw, a giant and not a devil, empty eyes that become alive with trust. Life returns when a district is freed. Coloured rings are ugly. Atmosphere like Elden Ring;
interface deeper, darker, richer, connected, with embers. A large living green area.

**30 December, night.** Palace: eastern, wide stairs, Iranian, not Chinese or Japanese; the lit version is for after the King's fall, the all-black one was too much, so "something in between".
More realistic and rougher. Kian: black trench coat, secret agent, tall boots, hunter eyes (choice 5, wolf), serious, handsome. After many rounds: "kian bahal shode, dastesh nazan": **final**.

**30 December, day.** World like GTA 5 or The Witcher with several cities, no two houses alike; first a browser version for his approval. Hair choice d. "Attack animation is lame": weight, wind-up,
follow-through; sword fast, a heavy weapon must exist. No green or red left from the old game. No slider switches. No line above Vitality. The palace must not be glued to the city: asphalt ends, square,
bridge, wall, gate, court, then the stair. "Few people and cars, or none; no cars in dark districts." Animation is the first priority: smooth, complete, very many frames. Many takes of each sound.
Feet slid; objects on the small map were wrong; the music was bland. He is willing to record the Persian voices himself.
**Afternoon.** Unfree districts depressed (people lying down, sitting in despair), the court rich, freed districts alive. Effects: not "a fistful of animation on the asphalt", but large, tall, majestic, exaggerated;
**only the show**, never the strength; balance is to be felt by playing.
**17:54.** Fire and iron better and larger; Old Night without eyes, black and sharp; levels for powers that grow by use; developer mode; graphics settings so that an RX 580 holds 60 at full HD without
ruining effects; why the drop while striking; the walk still does not feel right; map with detail, winding alleys, nothing repeated; other grasses, with links; 165 keys a second; everything on GitHub.
**18:37.** Stop enlarging the world for now. List in full detail what remains.
**18:46.** He will delete the chat; no film wanted, he will look himself; grass goes to the next chat.

## Waiting for his word

1. How the new walk, run and sprint feel, and the blows without the freeze.
2. Whether his save starts afresh (test runs once wrote into it: rank 30, much Mass, titles). Never touch it without his yes.
3. Kian's belt lantern: weaker? (Proposed, not answered.)
4. Kitewright, Reefbound, Palimpsest after the redo. Music and sounds.
5. The free store packs: he must press "Add to My Assets" himself (links in `ROADMAP_FA.md`). European Forests is already in. A 2.5 GB cliff pack waits for a later yes.

## Working with his PC

- Needs the Claude desktop app open there and the folder `E:\BEN10 GAME` connected; Unity (`e:\new folder (2)\editor\unity.exe`) granted for computer use. A new chat has to ask for these once.
- `Tools/pc_link`: `pack.py OUT.tgz` makes a bundle of what changed under `Assets` since the commit in `ON_PC.txt`; copy it to `Lamplit\TestPictures\packN.tgz` (next: **pack62**), run `python3 unpack2.py packN.tgz` there
  (Linux shell of the desktop app, folder `$HOME/mnt/BEN10 GAME/Lamplit/TestPictures`), then in Unity: `Assets > Refresh`, wait about 50 s, `Lamplit > Set Up People` if models changed (about 95 s), `Lamplit > Play And Photograph`.
  The menus work in the background while he uses the PC. "Menu item not found" means Unity is still busy.
- `TestPictures/plan.txt` picks the test parts (list in `README_QA.md`), `report.txt` ends with `END`. `el_sheet.py`, `folk_sheet.py`, `lv_sheet.py` put pictures side by side. ffmpeg, numpy and PIL are there.
- Deleting in his folder is switched off. Move files to `TestPictures/_to_delete` instead. About 1.4 GB of test pictures lie in `TestPictures`; he may delete that folder's pictures at any time.
- `E:\BEN10 GAME\My project` is the old game. Never touch it.
- One mistake not to repeat: writing a film from inside the editor (`MediaEncoder` with `AudioRenderer`) took a second for each picture and blocked Unity for many minutes; the owner had to close it. If a film is wanted, record without sound, or in a build.

## Source files

Branch `lamplit-sources` (separate, so that the game's branch stays light): Kian's and everyone's rigged `.blend` files, all moves, the simulated fire, the motion recordings. Its `README.md` says which tool uses what.
Private web pages of his account: browser preview, interface, feedback board, voice lines (addresses in `HANDOFF.md`).
