# Lamplit: what to test

## Controls

| Key | Action |
|---|---|
| LMB / RMB / MMB | attack / guard and parry / lock-on |
| Ctrl or Space | roll (Space climbs and C descends while flying) |
| Z | next fighting style |
| C | call beings to fight beside you (on foot), again to send them home |
| Hold X + W A S D | write a sign, let go to cast |
| E / Q | power / special power |
| Tab / T | being wheel / return to yourself |
| U or R | awaken (needs trust 5) |
| P | body: styles, tree, grafts, signs, beings and vows |
| K J M B | skills, bonds, map, being roster |
| F / H | talk, shop, use / gift |
| V / Y | open the Ember Rift (level 5) / Sable follows or holds |
| F1 / F2 / Esc | interface settings / hide HUD / free cursor |
| O / G | testing: three hours later / next weather |
| F6 F7 F8 | testing: level, heal, money |
| Left Alt | walk slowly, again to run |
| F1, then Graphics | presets, shadows, reflections, frame limit |
| F10 | developer mode: arrows choose power and rank, E and Q cast, 1 dummies, 2 slow, 3 later, 4 show everything, 5 heal |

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

## Only a person can judge these

1. **Balance.** Is any style or element clearly stronger than the others? The effects were made far bigger on 30 December, but
   their damage, reach and cost were not touched. If one *feels* stronger, say which.
2. **The fight.** Do swings land when they look like they land? Is Titan too slow, or Phantom too safe?
3. **Sound and music.** None of it has been heard by a person inside the game.
4. **The voices.** Record a few lines in `Lamplit > Voice Booth`, then hear them in a fight. A microphone was never tried.
5. **The people.** Do the held districts feel hopeless, and the court rich?

## Walk through once

1. Write a sign while enemies are close. Get hit halfway: the sign must break and movement must return.
2. P > BEINGS: vow to a being, then press C on foot. It should follow, pick fights, and leave when its time is up.
   Magic 0 calls one, 3 two, 6 three; from 8 Kian can become one, from 10 awaken.
3. Carry 150 unspent Mass for about 8 minutes: a warning, then hunters. Spend it during the warning: the trail goes cold.
4. Finish chapter 4 and choose GIVE IT BACK in Lantern Park. Leaves, grass, lamps and animals recover outward from the middle,
   and the people who lay on the ground get up. Do it again with KEEP IT: the park stays grey, and its middle offers
   "Give the core back" for the same Mass.
5. Light a lamp beside someone who sits against a wall: they should look up and stand.
6. Save and reload in both cases: no wave, just the right state.
7. When the King dies (chapter 8), light climbs the stair for 16 seconds and burns the darkness off. The courtiers are gone.
8. In a built player (not the Editor), check that brick still shows on the walls: `_DETAIL_MULX2` is switched on in code, so
   Unity may strip that shader variant from builds. **No build has been made yet.**

## The automatic test

`Lamplit > Play And Photograph` plays the game by itself and writes pictures and `report.txt` into `TestPictures`.
It uses its own save (`lamplit_selftest.json`), never the player's.

`TestPictures/plan.txt` picks the parts, separated by spaces:

| Part | Shows |
|---|---|
| `measure` | Sizes of all bodies |
| `hero` `styles` `casting` `asides` | Kian: moves, weapons, powers, and what he does while he waits |
| `enemies` `bodies` `beings` | Everyone he fights or becomes |
| `folk` `citizens` | People in held and freed streets, the court |
| `elements` | Every power, at three moments |
| `way` `places` `hours` `menus` | The palace road, districts, times of day, every menu page |
| `feet` | How far feet slide, in centimetres for each metre |
| `powers` | Each power alone: pictures a second, longest frame |
| `levels` | Each power at ranks 1, 3 and 5 |
| `stage` | The great fire in four open places |
| `music` `voices` | Which layers play, who says what |
| `speed` | Frame time in nine places, a sprint and a fight, with the dearest work, meshes and memory |
| `hitch` | Only the sprint and the fight, with the cause of each long frame |
| `heavy` | With `speed`: the city without its light meshes, to compare |
