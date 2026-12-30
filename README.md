# Lamplit: source files

Work files behind the models of the game (branch `lamplit`, folder `Tools`). They are kept apart so that the game's branch stays light.
Everything here is made for this game. Base body: MakeHuman (CC0). Motion recordings: CMU database, free to copy, change and use.

| Folder | Holds | Used by |
|---|---|---|
| `hero/kian_game_v06.blend` | Kian's game body with skeleton, weapons and cured cloth. **The latest.** v04 and v05 are earlier steps | `KEYS=165 python3 Tools/people/animate_human.py hero/kian_game_v06.blend OUT keeper` |
| `hero/kian_moves.blend` | The same body with all 63 moves at 165 keys a second | `Tools/people/check_moves.py` |
| `hero/kian_v05.blend`, `drape.blend` | The large picture model with hair, face and light. Face and hair are final | `Tools/kian` (its `work` folder) |
| `people/NAME_game_v02.blend` | Man, woman, elder, worker (set `citizen`); lord, lady (set `court`) | `animate_human.py` |
| `husks/NAME_game_v01.blend` | Raider (set `husk`), brute (`brute`), needle (`needle`), with their pictures | `animate_human.py` with `KEYS=165` |
| `beings/NAME_game_v01.blend` | The seven beings. The Tollwarden is made by `Tools/game_tollwarden.py` | `Tools/people/game_beings.py` |
| `fire/*.png` | Simulated fire, iron and a burst, without loss. The game holds them as JPG in `Resources/Fire` | `Tools/fire/burn.py`, `pour.py`, `look.py` |
| `motion_capture/*.bvh` | All recordings that were looked at. The four in use are also in `Tools/people/steps` | `Tools/people/recorded.py` |
| `pc_link` | How models were sent to the PC as differences. `Tools/pc_link` on `lamplit` is the simpler way | |

Never overwrite the only copy of a `.blend`: save the next version beside it.
