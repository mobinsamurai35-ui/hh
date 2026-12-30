# Lamplit: 3D asset and Unity 7 pipeline rules

Read `CHAT_MEMORY.md`, then `HANDOFF.md`: who the owner is, what he decided, what exists, how to check it and what comes next.

## Environment
- PC: Windows, Intel Core i7-13700K, 32 GB RAM, NVIDIA RTX 5070 (12 GB VRAM).
- Engine: Unity 7.0 Beta (URP, Direct3D 12, Jolt Physics).
- 3D: Blender 5.3.1. Headless through `.venv\Scripts\python` with `bpy==5.3.1`, or live through the add-on on port 9876.
  Only one add-on may use that port at a time.
- Never overwrite the only `.blend` file. Save versioned backups.
- `opusplan`: Opus 5.6 designs references, `parts.json`, core geometry and critique. Sonnet 5.6 runs approved plans,
  variants, LODs, renames and batch exports.

## Design rule
- Everything made for this game is original: its own name, shape and colours.
- Every being is a shade of black with one light in it. No being has a bright body.
- Packs in the project are used as they are, through `Lamplit > Link Character Packs` and
  `Lamplit > Link Selected City Buildings`. Never edit a pack's own files.

## Coordinates and export
- Blender: X = width, Y = depth (front = -Y), Z = up, ground = 0, metres, origin at the bottom centre.
- Apply all transforms before exporting `.glb` or `.fbx`.
- Cars keep separate wheels: `Wheel_FL`, `Wheel_FR`, `Wheel_RL`, `Wheel_RR`. Heroes carry a `WristMount` socket.

## Code or sculpt
- Hard surface, in code from `parts.json`: buildings, shops, street props, cars, the wrist device.
- Organic: sculpted or existing models, then cleaned, rigged and retargeted. Capsule maquettes are for proportions only.

## Build and QA
1. Write `Tools/assets_specs/NAME_parts.json` before any geometry. Every part has `shape`, its size and place, `on`
   (what holds it up, or `ground`) and `material`. Show the height math and wait for OK.
2. One object at a time, in stages: `grey`, `bevel`, `final`. No next stage without approval.
3. After every change:
   - `python Tools/check_gaps.py` (limit 0.01 mm).
   - Render a preview with `Tools/preview_specs.py`, open it and look at it.
   - Report the number of gaps, the triangle count, and the WORST visible problem.
4. At most 3 fix rounds per part, one problem per round, then stop and ask.
5. Heavy props get LOD0, LOD1 and LOD2 with `Tools/decimate_lods.py`.
6. No untrusted third-party scripts. Work on copies and commit before large edits.
7. One phase at a time. Stop for approval before the next.

## Moves
- Kian and the husks are exported at 165 keys a second (`KEYS=165`), the crowd at 60. Animation is the owner's first priority.
- After every change: `Tools/people/check_moves.py MOVES.blend`, then look at the sheet (`--sheet only=NAME,NAME`).
- Cloth that hangs beside a hand must not follow it. `Tools/people/free_hem.py` shows how to find and cut such ties.

## Effects
- Large, high and spectacular, never a flat picture on the asphalt. No coloured rings.
- **Show only.** An effect never changes damage, reach or cost, and no element may become stronger than another by it.

## Combat feel
- Gameplay owns timing. `CombatMotion` stretches clips so the blow lands when the hitbox opens.
- Every attack has a coil, a held beat, a snap and a recovery long enough to punish.
