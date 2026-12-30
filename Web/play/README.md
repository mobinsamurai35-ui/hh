# Browser preview

A playable piece of the Gardens district. The code is here; the data it loads is made by the project's own tools.

| Folder | Made by |
|---|---|
| `world/` | `Tools/preview_game/world` (C#, the game's own city and palace builders), then gzip into `.bin` |
| `models/` | `Tools/people/export_web.py MOVES.blend OUT.glb 1024` |
| `sound/` | `Tools/checks/sound` renders the WAVs, ffmpeg makes MP3 |
| `tex/` | façade pictures from the same C# export, plus the CC0 pictures of `Tools/preview_city` |
| `lib/` | three.js 0.170 and its GLTF, post-processing and skeleton helpers |

Serve the folder over HTTP and open `index.html`.
