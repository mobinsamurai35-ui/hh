"""Make LOD0, LOD1 and LOD2 for heavy props with Blender's edge-collapse decimator.

Run it with your own Blender (5.x), from the project folder:
  blender --background --factory-startup --python Tools/decimate_lods.py -- IN_FOLDER OUT_FOLDER

IN_FOLDER   .fbx, .glb, .gltf or .obj files. Originals are only read, never changed.
OUT_FOLDER  NAME_LOD0.glb, NAME_LOD1.glb and NAME_LOD2.glb. Unity needs the glTFast package to read .glb.
            With --format fbx: one NAME_LOD.fbx instead, which Unity turns into an LODGroup by itself.

Options after OUT_FOLDER:
  --only street_lamp_01,jacaranda_tree   only files whose name contains one of these ("heavy" = the known seven)
  --min 8000                             skip props with fewer triangles than this
  --ratios 0.25,0.06,0.015               share of triangles kept at LOD0, LOD1 and LOD2
"""
import argparse
import os
import pathlib
import sys

import bpy

HEAVY = ("street_lamp_01,jacaranda_tree,fire_hydrant,large_iron_gate,exterior_aircon_unit,potted_plant_02,"
         "metal_trash_can")
KINDS = {".fbx", ".glb", ".gltf", ".obj"}


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if path.suffix.lower() == ".fbx":
        bpy.ops.import_scene.fbx(filepath=str(path))
    elif path.suffix.lower() == ".obj":
        bpy.ops.wm.obj_import(filepath=str(path))
    else:
        bpy.ops.import_scene.gltf(filepath=str(path))
    return [o for o in bpy.context.scene.objects if o.type == "MESH"]


def triangles(objects):
    return sum(len(p.vertices) - 2 for o in objects for p in o.data.polygons)


def bounds(objects):
    points = [o.matrix_world @ v.co for o in objects for v in o.data.vertices]
    return [max(p[i] for p in points) - min(p[i] for p in points) for i in range(3)]


def join(meshes, name):
    """One object with applied transforms, so every LOD shares the same pivot and scale."""
    bpy.ops.object.select_all(action="DESELECT")
    for item in meshes:
        item.hide_set(False)
        item.select_set(True)
        if item.data.users > 1:
            item.data = item.data.copy()
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    if len(meshes) > 1:
        bpy.ops.object.join()
    whole = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    whole.name = name
    return whole


def reduced(whole, name, ratio):
    copy = whole.copy()
    copy.data = whole.data.copy()
    copy.name = copy.data.name = name
    bpy.context.collection.objects.link(copy)
    bpy.ops.object.select_all(action="DESELECT")
    copy.select_set(True)
    bpy.context.view_layer.objects.active = copy

    # Importers split vertices at UV and normal seams. Weld them first, or decimation tears the surface.
    weld = copy.modifiers.new("Weld", "WELD")
    weld.merge_threshold = max(copy.dimensions) * 1e-5
    slim = copy.modifiers.new("Decimate", "DECIMATE")
    slim.ratio = ratio
    slim.use_collapse_triangulate = True
    for modifier in ("Weld", "Decimate"):
        bpy.ops.object.modifier_apply(modifier=modifier)
    return copy


def select(items):
    bpy.ops.object.select_all(action="DESELECT")
    for item in items:
        item.select_set(True)
    bpy.context.view_layer.objects.active = items[0]


def process(path, out, minimum, ratios, kind):
    meshes = load(path)
    before = triangles(meshes)
    if not meshes or before < minimum:
        print(f"SKIP {path.name}: {before} triangles")
        return
    size = bounds(meshes)
    whole = join(meshes, "source")
    levels = [reduced(whole, f"{path.stem}_LOD{i}", r) for i, r in enumerate(ratios)]
    drift = max(abs(a - b) for a, b in zip(size, bounds([levels[0]])))

    if kind == "fbx":
        select(levels)
        bpy.ops.export_scene.fbx(filepath=str(out / f"{path.stem}_LOD.fbx"), use_selection=True, object_types={"MESH"},
                                 apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                                 mesh_smooth_type="FACE", use_mesh_modifiers=True, path_mode="RELATIVE")
    else:
        for item in levels:
            select([item])
            bpy.ops.export_scene.gltf(filepath=str(out / f"{item.name}.glb"), export_format="GLB", use_selection=True)
    counts = " / ".join(str(triangles([o])) for o in levels)
    print(f"DONE {path.name}: {before} -> {counts} triangles, LOD0 size drift {drift:.4f}")


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("source", type=pathlib.Path)
    parser.add_argument("out", type=pathlib.Path)
    parser.add_argument("--only", default="")
    parser.add_argument("--min", type=int, default=8000)
    parser.add_argument("--ratios", default="0.25,0.06,0.015")
    parser.add_argument("--format", choices=("glb", "fbx"), default="glb")
    options = parser.parse_args(arguments)

    ratios = [float(r) for r in options.ratios.split(",")]
    wanted = [w.strip().lower() for w in (HEAVY if options.only == "heavy" else options.only).split(",") if w.strip()]
    options.out.mkdir(parents=True, exist_ok=True)
    for path in sorted(options.source.rglob("*")):
        if path.suffix.lower() not in KINDS or path.stem.rstrip("012").endswith("_LOD"):
            continue
        if wanted and not any(w in path.stem.lower() for w in wanted):
            continue
        try:
            process(path, options.out, options.min, ratios, options.format)
        except Exception as error:   # One broken model should not stop the batch.
            print(f"FAIL {path.name}: {error}")


main()
sys.stdout.flush()
if not bpy.app.binary_path:
    os._exit(0)   # bpy as a module can hang while shutting down.
