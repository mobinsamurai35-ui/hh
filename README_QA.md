# Lamplit: QA handoff

## Controls

| Key | Action |
|---|---|
| LMB / RMB / MMB | attack / guard and parry / lock-on |
| Ctrl or Space | roll (Space climbs and C descends while flying) |
| Z | next fighting style |
| Hold X + W A S D | write a sign, let go to cast |
| E / Q | being's ability / special |
| Tab / T | being wheel / return to yourself |
| U or R | awaken (needs trust 5) |
| P | body: styles, grafts, signs, beings |
| K J M B | skills, bonds, map, being roster |
| I / H | talk / gift |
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
| S A S D | Event Horizon | Pitch, Signhand |
| W A S D | Ninefold Night | Abyss, Signhand |

## Test first

1. Each of the six styles: do swings land when they look like they land? Is Colossus too slow or Swift too safe?
2. Write a sign while enemies are close. Get hit halfway: the sign must break and movement must return.
3. Buy a graft, overload past the Strain limit, check that max health drops, save, reload.
4. Finish chapter 4 and check that the core choice opens after the fight.
5. Finish chapter 8 once keeping cores and once giving them back: two endings.
6. Check the P page at 1920x1080 and 1280x720 for text that overlaps.
