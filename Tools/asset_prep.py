"""Packs source CC0 maps into textures that URP Lit can sample directly.
- AmbientCG decals: Color RGB + Opacity L -> RGBA BaseColor
- PolyHaven model materials: diff RGB + alpha L -> RGBA BaseColor (foliage/wire cutouts)
- PolyHaven model materials: metal R + rough (G, B=0, A=1-rough) -> MetallicGloss
Outputs go to Assets/Art/Generated/PackedTex. Source files are never modified.
"""
import collections
import os
import re
import sys

from PIL import Image

PROJECT = r"E:\BEN10 GAME\My project"
ART = os.path.join(PROJECT, "Assets", "Art", "ThirdParty")
OUT = os.path.join(PROJECT, "Assets", "Art", "Generated", "PackedTex")
os.makedirs(OUT, exist_ok=True)

MAPS = ["diffuse", "diff", "nor_gl", "roughness", "rough", "metallic", "metal",
        "arm", "ao", "opacity", "disp", "emissive", "emission", "alpha", "mask"]


def resize_like(img, size):
    return img if img.size == size else img.resize(size, Image.LANCZOS)


def pack_ac_decals():
    decals = os.path.join(ART, "AmbientCG", "Decal")
    count = 0
    for set_id in sorted(os.listdir(decals)):
        folder = os.path.join(decals, set_id)
        if not os.path.isdir(folder):
            continue
        files = [f for f in os.listdir(folder) if not f.endswith(".meta")]
        color = next((f for f in files if f.endswith("_Color.jpg") or f.endswith("_Color.png")), None)
        opacity = next((f for f in files if "_Opacity." in f), None)
        if not color or not opacity:
            continue
        c = Image.open(os.path.join(folder, color)).convert("RGB")
        a = Image.open(os.path.join(folder, opacity)).convert("L")
        a = resize_like(a, c.size)
        out = c.convert("RGBA")
        out.putalpha(a)
        dst = os.path.join(OUT, "AC_%s_BaseColor.png" % set_id)
        out.save(dst, optimize=False, compress_level=3)
        count += 1
        print("decal pack", set_id, out.size)
    return count


def pack_models():
    models = os.path.join(ART, "PolyHaven", "Models")
    base_count = 0
    mg_count = 0
    for model in sorted(os.listdir(models)):
        texdir = os.path.join(models, model, "textures")
        if not os.path.isdir(texdir):
            continue
        groups = collections.defaultdict(dict)
        for f in os.listdir(texdir):
            if f.endswith(".meta"):
                continue
            stem = os.path.splitext(f)[0]
            m = re.match(r"^(.*)_(" + "|".join(MAPS) + r")_(\d+k)$", stem)
            if m:
                groups[m.group(1)][m.group(2)] = os.path.join(texdir, f)

        for prefix, maps in sorted(groups.items()):
            diff = maps.get("diff") or maps.get("diffuse")
            alpha = maps.get("alpha")
            if diff and alpha:
                c = Image.open(diff).convert("RGB")
                a = Image.open(alpha).convert("L")
                a = resize_like(a, c.size)
                out = c.convert("RGBA")
                out.putalpha(a)
                dst = os.path.join(OUT, "Model_%s_BaseColor.png" % prefix)
                out.save(dst, compress_level=3)
                base_count += 1
                print("alpha pack", prefix, out.size)
            metal = maps.get("metal") or maps.get("metallic")
            rough = maps.get("rough") or maps.get("roughness")
            if metal and rough:
                if metal.lower().endswith(".exr") or rough.lower().endswith(".exr"):
                    continue  # PIL cannot read EXR; C# falls back to scalar smoothness for these.
                m_img = Image.open(metal).convert("L")
                r_img = resize_like(Image.open(rough).convert("L"), m_img.size)
                inv = r_img.point(lambda v: 255 - v)
                zero = Image.new("L", m_img.size, 0)
                out = Image.merge("RGBA", (m_img, r_img, zero, inv))
                dst = os.path.join(OUT, "Model_%s_MetallicGloss.png" % prefix)
                out.save(dst, compress_level=3)
                mg_count += 1
    print("alpha packed:", base_count, "metallic-gloss packed:", mg_count)
    return base_count, mg_count


if __name__ == "__main__":
    d = pack_ac_decals()
    pack_models()
    total = 0
    for f in os.listdir(OUT):
        if not f.endswith(".meta"):
            total += os.path.getsize(os.path.join(OUT, f))
    print("done. decals:", d, "packed dir: %.1f MB, files: %d" % (
        total / 1048576, len([f for f in os.listdir(OUT) if not f.endswith(".meta")])))
