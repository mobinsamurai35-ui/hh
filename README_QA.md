# Lamplit: QA handoff

## Controls

| Key | Action |
|---|---|
| LMB / RMB / MMB | attack / guard and parry / lock-on |
| Ctrl or Space | roll (Space climbs and C descends while flying) |
| Z | next fighting style |
| C | call beings to fight beside you (on foot), again to send them home |
| Hold X + W A S D | write a sign, let go to cast |
| E / Q | being's ability / special |
| Tab / T | being wheel / return to yourself |
| U or R | awaken (needs trust 5) |
| P | body: styles, tree, grafts, signs, beings and vows |
| K J M B | skills, bonds, map, being roster |
| F / H | talk, shop, use / gift |
| V / Y | open the Ember Rift (level 5) / Sable follows or holds |
| F1 / F2 / Esc | interface settings / hide HUD / free cursor |
| F6 F7 F8 | debug: level, heal, money |

## Signs

| Letters | Sign | Needs |
|---|---|---|
| W D | Black Needle | nothing |
| A S | Soot Veil | nothing |
| D D S | Binding Coil | Slate |
| W W S | Falling Lamp | Slate |
| A D A | Hollow Twin | Ink |
| S A S D | Event Horizon | Pitch, Shinobi |
| W A S D | Ninefold Night | Abyss, Shinobi |

## Test first

1. Each of the six styles: do swings land when they look like they land? Is Titan too slow or Phantom too safe?
2. Write a sign while enemies are close. Get hit halfway: the sign must break and movement must return.
3. P > BEINGS: vow to a being, then press C on foot. It should follow, pick fights, and leave when its time is up.
4. Carry 150 unspent Mass for about 8 minutes: a warning, then hunters. Spend it during the warning: the trail goes cold.
5. Finish chapter 4 and choose GIVE IT BACK while standing in Lantern Park. Leaves, grass, lamps, crows and cats should
   recover outward from the middle, and The Greenhouse should open.
6. Do it again with KEEP IT. The park stays grey, and its middle offers "Give the core back" for the same Mass.
7. Save and reload in both cases: no wave, just the right state.
8. P > TREE at 1920x1080 and 1280x720: 35 cells, check for text that overlaps.
9. Frame rate in Lantern Park. Trees now have about 2,000 triangles each up close.
10. `Lamplit > Set Up Tollwarden`, then call or wear it. It must face forward, stand on the ground and cast a shadow.
    Below trust 2 it has flat, empty eyes. From trust 2 the living eyes open and follow the camera.
    The Console should say `11 of 11 clips linked`.
11. Watch its feet while it walks and runs: they should not slide. Then check that each blow lands on the frame its fist arrives.
12. The King's palace should stand to the north from every street, dark, half its lamps out and a few black thorns over it. At night,
    threads of darkness rise from the roofs of districts that are not free yet, and stop when a district is.
    When the King dies (chapter 8), light should climb the stair for 16 seconds, burn the darkness off and leave the free
    palace with its lamps lit. Load a save made after that: the free palace should be there at once, with no show.
    Its stone should show blocks, rain streaks and moving mist, and its towers should throw shadows on the terraces. This is the
    dearest shader in the game: note the frame time with the palace in view and with your back to it.
13. Walls, roads and shop windows need `Assets/Art` for their photos. If the walls are plain, it was not copied, or its
    `.meta` files were left behind.
14. Cars: wheels must touch the ground, spin forwards and steer. Walk away from one: three detail levels, no pop.
15. A wind-up draws embers in, the strike throws them out, and some linger. Nothing in the game should draw a coloured ring.
16. In a built player (not the Editor), check that brick still shows on the walls: `_DETAIL_MULX2` is switched on in code,
    so Unity may strip that shader variant from builds.
