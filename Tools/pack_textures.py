"""把下載的素材轉成 HDRP 需要的格式並放進專案。
用法: python pack_textures.py <Poly Haven 目錄> <ambientCG 目錄> <專案 Assets/OceanRaft/ThirdParty>
輸出: <名稱>_BC (底色, alpha=透明度) / <名稱>_N (法線 GL) / <名稱>_M (R 金屬 G AO B 1 A 平滑)
"""
import os
import re
import shutil
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image

KIND = [
    ("bc", r"(diff|diffuse|color)"), ("n", r"nor_gl"), ("arm", r"arm"), ("rough", r"(rough|roughness)"),
    ("metal", r"(metal|metallic|metalness)"), ("ao", r"ao"), ("op", r"(opacity|alpha|mask)"),
]
SKIP = {"decorative_book_set_01"}


def load(path, mode):
    if path.lower().endswith(".exr"):
        import OpenEXR
        with OpenEXR.File(path) as f:
            ch = f.channels()
            if "RGB" in ch:
                a = ch["RGB"].pixels
            elif "RGBA" in ch:
                a = ch["RGBA"].pixels[..., :3]
            else:
                a = next(iter(ch.values())).pixels
        a = np.clip(np.nan_to_num(np.asarray(a, dtype=np.float32)), 0, 1)
        if a.ndim == 2:
            a = np.repeat(a[..., None], 3, 2)
        im = Image.fromarray((a * 255 + 0.5).astype(np.uint8), "RGB")
    else:
        im = Image.open(path)
        if im.mode.startswith("I"):
            im = Image.fromarray((np.asarray(im).astype(np.float32) / 257).astype(np.uint8))
    return im.convert(mode)


def classify(fn):
    stem = re.sub(r"_[124]k$", "", os.path.splitext(fn)[0], flags=re.I)
    for k, rx in KIND:
        m = re.search(r"_" + rx + r"$", stem, flags=re.I)
        if m:
            return stem[: m.start()], k
    return None, None


def pack(job):
    name, src, out = job
    os.makedirs(out, exist_ok=True)
    try:
        size = None
        if "bc" in src:
            bc = load(src["bc"], "RGB")
            size = bc.size
            if "op" in src:
                bc.putalpha(load(src["op"], "L").resize(size))
                bc.save(os.path.join(out, name + "_BC.png"))
            else:
                bc.save(os.path.join(out, name + "_BC.jpg"), quality=95)
        if "n" in src:
            n = load(src["n"], "RGB")
            size = size or n.size
            n.save(os.path.join(out, name + "_N.png"))
        if size and ("arm" in src or "rough" in src):
            one = np.full((size[1], size[0]), 255, np.uint8)
            if "arm" in src:
                arm = np.asarray(load(src["arm"], "RGB").resize(size))
                ao, ro, me = arm[..., 0], arm[..., 1], arm[..., 2]
            else:
                g = lambda k, d: np.asarray(load(src[k], "L").resize(size)) if k in src else d
                ao, ro, me = g("ao", one), g("rough", one), g("metal", one * 0)
            Image.fromarray(np.dstack([me, ao, one, 255 - ro]), "RGBA").save(os.path.join(out, name + "_M.png"))
        return None
    except Exception as e:  # noqa: BLE001
        return f"{name}: {e}"


def collect(folder):
    sets = {}
    for root, _, files in os.walk(folder):
        for f in files:
            if f.lower().endswith((".jpg", ".png", ".exr")):
                base, kind = classify(f)
                if base and kind not in sets.setdefault(base, {}):
                    sets[base][kind] = os.path.join(root, f)
    return sets


def main(ph, acg, out):
    jobs = []
    for mid in sorted(os.listdir(os.path.join(ph, "models"))):
        if mid in SKIP:
            continue
        src, dst = os.path.join(ph, "models", mid), os.path.join(out, "Models", mid)
        os.makedirs(dst, exist_ok=True)
        shutil.copyfile(os.path.join(src, mid + ".fbx"), os.path.join(dst, mid + ".fbx"))
        jobs += [(n, s, dst) for n, s in collect(src).items()]
    for tid in sorted(os.listdir(os.path.join(ph, "textures"))):
        jobs += [(n, s, os.path.join(out, "Textures")) for n, s in collect(os.path.join(ph, "textures", tid)).items()]
    for aid in sorted(os.listdir(acg)):
        d = os.path.join(acg, aid)
        if not os.path.isdir(d):
            continue
        s, a = {}, lambda k: os.path.join(d, f"{aid}_1K-JPG_{k}.jpg")
        for k, v in (("bc", "Color"), ("n", "NormalGL"), ("rough", "Roughness"), ("metal", "Metalness"), ("op", "Opacity")):
            if os.path.exists(a(v)):
                s[k] = a(v)
        jobs.append((aid, s, os.path.join(out, "Textures")))
    with ProcessPoolExecutor(6) as ex:
        errs = [e for e in ex.map(pack, jobs, chunksize=2) if e]
    print("sets", len(jobs), "errors", errs)


if __name__ == "__main__":
    main(*sys.argv[1:4])
