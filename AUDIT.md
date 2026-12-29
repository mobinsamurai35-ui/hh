# Engineering audit: Phase 0 and Phase 1

## How it was checked

- All 49 C# files were type-checked against Unity's published 7000.0.0b2 C# reference source, plus the URP, Input
  System and uGUI sources: 0 errors, 0 warnings. The original 36 files had 0 errors and 14 obsolete-API warnings.
- Pack buildings: 310 test models placed outside Unity, none overlapping or leaving their block.
- The city generator ran outside Unity: 96 blocks, about 109,000 triangles, 0 inverted or degenerate faces,
  nothing solid sticking into a road.
- The Blender script ran in Blender 5.3.1 on a generated 367,208-triangle lamp: 91,802 / 22,032 / 5,508 triangles,
  size, UVs and materials kept.
- **Not done:** no Unity Editor was available. Play mode, frame rate, the shader compile and Jolt behaviour still
  need a run on the target PC.

## Requested fixes

| Item | Cause | Fix |
|---|---|---|
| Car colours | The two paint and stripe pairs were swapped | `DxMark10` is emerald with a black stripe, `KevinMuscleCar` charcoal with a green stripe |
| `BaumannApplesBroken` | `Bond <= 0` compared the level, which is 0 for any new player, so he was angry from the start | A saved flag. Set when Ben breaks the cart, cleared by a gift or by finishing his quest |
| Parked cars | The body was always dynamic and could be shoved | Kinematic while parked, dynamic from entry until it rolls to a stop, always one solid non-trigger box |
| Spawns in traffic | Grunts stood in the lanes; bosses on the centre line | Everyone moved clear, and spawns search for a free spot |
| Prop LODs | No LODGroup on dense props | Blender script, editor bake, and an automatic fallback on load |
| Shadow casters | Every batch cast shadows, road paint included | Off for flat and glowing surfaces, and at far LODs |
| Unity 7 warnings | `FindObjectsSortMode`, and shadow settings that moved to a volume | `SceneQuery`, `ShadowsVolumeOverride` |
| `UIAdditive.shader` | Glows wrote alpha, no linear vertex colour, no alpha clip | Fixed |

## Also found and fixed

- `GameDirector` scanned every type in the assembly twice a second to find cars. It now uses the type directly.
- Chapter 2 counted the street grunts, so its knights often never spawned.
- `F` made fliers climb and interact at the same time. Climbing is Space only.
- Dead enemies stayed in the scene for the whole session, each with a light.
- Bosses chased forever. They now go home after 65 m.
- Fast travel was blocked by nearby bins and crates.
- The lightning light asked for shadows that URP cannot give it.

## Phase 0: which tools to use

Your PC could not be reached from here. Run `Tools/check_environment.ps1` and send the output.

| Tool | Verdict | Why |
|---|---|---|
| `blender-skills` | Install | MIT, made for Blender 5.2 and 5.3, headless export and QA tools |
| `mcp-for-blender` | Install | Live Blender control from Claude Code on your PC. GPL v3, run with `uvx`. Lets an agent run code in Blender, so save first |
| Mesh2Motion | Use when characters exist | MIT code, CC0 rigs and animations, runs in the browser |
| MeshLab | Only for broken meshes | Blender already covers decimation |
| TripoSG | Later, for original designs | Needs 8 GB VRAM and Python 3.10. Its background remover, RMBG 1.4, is non-commercial |
| Blosm | Skip | The city is generated from `CityMap.cs` |
| TRELLIS.2, Kimodo | Skip | By your notes they need 24 GB and 17 GB of VRAM, and you have 12 GB |

## Known limits

- The city uses procedural materials. Your facades and CC0 props are not placed in the new districts yet.
- Surface Cache GI is a separate menu item. It replaces baked GI and is costly, so measure before keeping it.
- Citizens follow the pavement but do not cross roads. Ring traffic has no traffic lights.
