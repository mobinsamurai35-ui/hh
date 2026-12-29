"""Finds floating parts. Plain Python, no Blender needed.

  python Tools/check_gaps.py                     every file in Tools/assets_specs
  python Tools/check_gaps.py FILE.json --math    one file, with the height table

Every part must touch the part named in "on"; "ground" means Z = 0. Limit: 0.01 mm.
"""
import pathlib
import sys

import spec_shapes as shapes

LIMIT_MM = 0.01


def check(path, show_math):
    spec = shapes.load(path)
    parts = {p["name"]: p for p in spec["parts"]}
    bad = 0
    lows, highs = zip(*(shapes.bounds(p) for p in spec["parts"]))
    size = [max(h[i] for h in highs) - min(l[i] for l in lows) for i in range(3)]
    print(f"\n{spec['name']}: {size[0]:.2f} wide x {size[1]:.2f} deep x {size[2]:.2f} high (m)")
    for part, low, high in zip(spec["parts"], lows, highs):
        support = part.get("on")
        if support == "ground":
            air = abs(low[2]) * 1000   # Sinking into the floor is as wrong as floating.
        elif support in parts:
            air = max(0.0, shapes.gap(part, parts[support]) * 1000)
        else:
            air = float("inf")
        floating = air > LIMIT_MM
        bad += floating
        if show_math or floating:
            print(f"  {'GAP ' if floating else 'ok  '}{part['name']:<20} z {low[2]:6.3f} to {high[2]:6.3f}"
                  f"  on {support}  air {air:.2f} mm")
    low = min(l[2] for l in lows)
    if abs(low) * 1000 > LIMIT_MM:
        bad += 1
        print(f"  GAP  lowest point is at z = {low:.4f}, not on the ground")
    target = spec.get("target_size")
    if target:
        off = [abs(size[i] - target[i]) for i in range(3)]
        print(f"  target {target}  largest difference {max(off) * 1000:.0f} mm")
    print(f"PARTS {len(spec['parts'])} GAPS {bad}")
    return bad


def main():
    arguments = [a for a in sys.argv[1:] if not a.startswith("--")]
    folder = pathlib.Path(__file__).parent / "assets_specs"
    files = [pathlib.Path(a) for a in arguments] or sorted(folder.glob("*_parts.json"))
    sys.exit(1 if sum(check(f, "--math" in sys.argv) for f in files) else 0)


main()
