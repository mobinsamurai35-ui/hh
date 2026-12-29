# Ben10BellwoodUnity: QA handoff

Unity 7.0 beta, URP, C#. Needs the Input System and uGUI packages. No other external packages.
Status: not yet run in Unity (see Check status). Treat the first import as part of QA.

## Install
1. Copy `Assets/` into the project.  Remove older copies of these scripts first (duplicate classes).
2. Keep the shader at `Assets/Resources/UIAdditive.shader`.
3. Menu: Ben10 > Build Vertical Slice Scene (adds the Enemy tag and the Player/Enemy layers).
4. Images in `Previews/` are not Unity screenshots. README.md says how each was made.

## Where things are
The original street is the core. CityDistricts builds 96 more blocks around it from the layout in CityMap.
Story places are fixed points in CityMap: harbor yard (chapter 2), park (4), Old Town court (5), civic square (6),
foundry yard (Rex). Thugs are in the back lot west of the core. Scout Bots stay north of Burger Shack.
Contacts talk with I (gift with H); F is for vehicles, selfies, Ship, the cashier and park activities.

## Check status
Type-checked against Unity's 7000.0.0b2 C# reference source: 0 errors, 0 warnings. See AUDIT.md.
Not run in the Unity Editor yet, and the shader has not been compiled.

## Test first
1. Press Play and note the load time and frame rate at street level, by day and by night.
2. Walk into both parked cars, drive one, get out while rolling, and walk into it again.
3. Break the apple cart, talk to Baumann, gift him, save, reload.
4. Fast travel to all twelve places. Start chapter 2 and check for three knights in the harbor yard.
5. Fly over the city and look for blocks popping in.

## Controls
LMB attack, RMB guard/parry, MMB lock-on, [ ] switch target, Tab dial, T revert, U/R ultimate,
B playlist, E/Q abilities, Space climb and C descend when flying, I talk, H gift, K skills, J bonds, M map, O time, G weather, N mute,
V Rex event (level 5+), X Rex follow, F1 interface settings, F2 hide HUD, Esc free cursor.
Debug: F6 +1 level, F7 full heal, F8 +$100.
