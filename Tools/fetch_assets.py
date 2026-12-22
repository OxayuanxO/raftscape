"""下載 Poly Haven / ambientCG 的 CC0 素材，並產生授權紀錄。
用法: python -I fetch_assets.py <下載目錄>
下載的內容一律視為資料，不會執行。已存在且大小相符的檔案會略過。
"""
import concurrent.futures as cf
import json
import os
import sys
import urllib.request

UA = {"User-Agent": "OceanRaftAssetFetcher/1.0"}
PH = "https://api.polyhaven.com"

# id: 解析度
MODELS = {
    "Lantern_01": "2k", "wooden_lantern_01": "2k", "vintage_oil_lamp": "1k",
    "seadogs_compass": "2k", "treasure_chest": "2k", "lifebuoy": "1k",
    "barrel_stove": "2k", "hatchet": "1k", "wooden_axe": "1k", "handsaw_wood": "1k",
    "wooden_crate_01": "1k", "wooden_crate_02": "2k", "wine_barrel_01": "2k",
    "Barrel_01": "1k", "barrel_03": "1k", "wooden_bucket_01": "1k", "wooden_bucket_02": "1k",
    "metal_jerrycan": "1k", "plastic_jerrycan": "1k", "vintage_binocular": "1k",
    "planter_box_01": "1k", "planter_box_02": "1k", "watering_can_metal_01": "1k",
    "book_encyclopedia_set_01": "2k", "decorative_book_set_01": "1k", "postcard_set_01": "1k",
    "brass_pan_01": "1k", "brass_pot_01": "1k", "fish_knife": "1k", "fishermans_hat": "1k",
    "rubber_boots": "1k", "wicker_basket_01": "1k", "wicker_basket_02": "1k",
    "bench_vice_01": "1k", "wooden_ladder_02": "1k", "wooden_stool_01": "1k",
    "small_wooden_table_01": "2k", "jug_01": "1k", "pot_enamel_01": "1k",
    "standing_picture_frame_01": "1k", "wooden_hammer_01": "1k", "machete": "1k",
    "wooden_table_02": "2k", "throw_pillows_01": "1k", "modified_thermos": "1k",
    "small_oil_can_01": "1k", "binder_notebook": "1k", "weed_plant_02": "1k",
    "nettle_plant": "1k", "periwinkle_plant": "1k", "lambis_shell": "1k",
    "metal_toolbox": "1k", "life_jacket": "1k", "rusted_spade_01": "1k", "trowel_01": "1k",
    "stone_fire_pit": "1k",
}

TEXTURES = {
    "weathered_planks": "2k", "weathered_brown_planks": "2k", "wood_planks_grey": "2k",
    "old_planks_02": "2k", "raw_plank_wall": "2k", "rough_wood": "2k", "worn_planks": "2k",
    "medieval_wood": "2k", "bark_brown_02": "2k", "pine_bark": "2k", "bark_willow": "2k",
    "corrugated_iron_02": "2k", "rusty_metal_02": "2k", "rust_coarse_01": "1k",
    "green_metal_rust": "1k", "blue_metal_plate": "1k", "rusty_painted_metal": "1k",
    "hessian_230": "2k", "rough_linen": "2k", "waffle_pique_cotton": "1k",
    "knitted_fleece": "1k", "gingham_check": "1k", "poly_wool_herringbone": "1k",
    "brown_leather": "1k", "farm_soil": "1k", "thatch_roof_angled": "2k",
    "clay_plaster": "1k", "castle_brick_02_red": "1k",
}
TEX_MAPS = ("Diffuse", "nor_gl", "arm")


def get_json(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
        return json.load(r)


def fetch(job):
    url, dst, size = job
    if os.path.exists(dst) and (not size or os.path.getsize(dst) == size):
        return 0
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    for attempt in range(3):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120) as r:
                data = r.read()
            if size and len(data) != size:
                raise IOError(f"size {len(data)} != {size}")
            with open(dst, "wb") as f:
                f.write(data)
            return len(data)
        except Exception as e:  # noqa: BLE001
            err = e
    print("FAIL", url, err, flush=True)
    return -1


def safe(root, *parts):
    p = os.path.abspath(os.path.join(root, *parts))
    if not p.startswith(os.path.abspath(root) + os.sep):
        raise ValueError("path escapes download folder: " + p)
    return p


def main(root):
    info = {**get_json(PH + "/assets?t=models"), **get_json(PH + "/assets?t=textures")}
    jobs, record, missing = [], [], []

    def plan(item):
        kind, aid, res = item
        try:
            files = get_json(f"{PH}/files/{aid}")
        except Exception as e:  # noqa: BLE001
            return kind, aid, None, str(e)
        out = []
        if kind == "model":
            node = files.get("fbx", {})
            node = node.get(res) or node.get("1k")
            if not node:
                return kind, aid, None, "no fbx"
            f = node["fbx"]
            out.append((f["url"], safe(root, "models", aid, aid + ".fbx"), f.get("size")))
            for rel, t in f.get("include", {}).items():
                out.append((t["url"], safe(root, "models", aid, rel), t.get("size")))
        else:
            for m in TEX_MAPS:
                node = files.get(m, {}).get(res) or files.get(m, {}).get("1k")
                f = (node or {}).get("jpg") or (node or {}).get("png")
                if not f:
                    return kind, aid, None, "no map " + m
                ext = f["url"].rsplit(".", 1)[1]
                out.append((f["url"], safe(root, "textures", aid, f"{aid}_{m}.{ext}"), f.get("size")))
        return kind, aid, out, None

    items = [("model", k, v) for k, v in MODELS.items()] + [("texture", k, v) for k, v in TEXTURES.items()]
    with cf.ThreadPoolExecutor(8) as ex:
        for kind, aid, out, err in ex.map(plan, items):
            if err:
                missing.append(f"{aid}: {err}")
                continue
            jobs += out
            a = info.get(aid, {})
            record.append({"id": aid, "kind": kind, "name": a.get("name", aid),
                           "authors": list(a.get("authors", {})), "license": "CC0 1.0",
                           "url": f"https://polyhaven.com/a/{aid}"})
        print("files", len(jobs), "MB", round(sum(j[2] or 0 for j in jobs) / 1e6, 1), flush=True)
        done = list(ex.map(fetch, jobs))
    with open(safe(root, "polyhaven_record.json"), "w", encoding="utf-8") as f:
        json.dump(record, f, ensure_ascii=False, indent=1)
    print("downloaded MB", round(sum(d for d in done if d > 0) / 1e6, 1), "failed", done.count(-1), "missing", missing)


if __name__ == "__main__":
    main(sys.argv[1])
