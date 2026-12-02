import io
import json
import os
import shutil
import subprocess
import sys
import urllib.request
import zipfile
from PIL import Image

BLENDER_EXE = r"D:\SteamLibrary\steamapps\common\Blender\blender.exe"
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PREP_SCRIPT = os.path.join(os.path.dirname(__file__), "prep_hdrp_model.py")
HEADERS = {"User-Agent": "ProjectBOP-Ingest/1.0"}


def fetch_bytes(url):
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=30) as resp:
        return resp.read()


def download_file(url, dest):
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    with open(dest, "wb") as f:
        f.write(fetch_bytes(url))


def pack_arm_to_hdrp_maskmap(arm_path, out_mask_path):
    """Poly Haven ARM: R=AO, G=Roughness, B=Metallic -> HDRP MaskMap: R=Metallic, G=AO, B=0, A=1-Roughness."""
    with Image.open(arm_path).convert("RGB") as arm_img:
        r_ao, g_rough, b_metal = arm_img.split()
        b_detail = Image.new("L", arm_img.size, 0)
        a_smooth = Image.eval(g_rough, lambda x: 255 - x)
        mask_map = Image.merge("RGBA", (b_metal, r_ao, b_detail, a_smooth))
        mask_map.save(out_mask_path)
    print(f"[Project BOP] Packed HDRP MaskMap: {os.path.basename(out_mask_path)}")


def fetch_polyhaven_prop(asset_id, target_name):
    print(f"[Project BOP] Fetching Poly Haven model '{asset_id}' -> {target_name}...")
    meta = json.loads(fetch_bytes(f"https://api.polyhaven.com/files/{asset_id}").decode("utf-8"))

    raw_dir = os.path.join(PROJECT_ROOT, "Assets", "_RawDownloads", target_name)
    out_dir = os.path.join(PROJECT_ROOT, "Assets", "Models", "Custom", target_name)
    os.makedirs(raw_dir, exist_ok=True)
    os.makedirs(out_dir, exist_ok=True)

    gltf_entry = meta.get("gltf", {}).get("1k", {}).get("gltf") or meta.get("gltf", {}).get("2k", {}).get("gltf")
    if not gltf_entry:
        print(f"[Project BOP] No gltf entry for {asset_id}")
        return False

    gltf_path = os.path.join(raw_dir, f"{asset_id}.gltf")
    download_file(gltf_entry["url"], gltf_path)

    arm_local = None
    for rel_path, info in gltf_entry.get("include", {}).items():
        inc_dest = os.path.join(raw_dir, rel_path)
        download_file(info["url"], inc_dest)
        lower = rel_path.lower()
        if lower.endswith((".png", ".jpg", ".jpeg")):
            base = os.path.basename(rel_path)
            if "_arm_" in lower:
                arm_local = inc_dest
            else:
                # Rename nor_gl -> _Normal for HDRPMaterialPostprocessor
                out_name = base
                if "_nor_gl_" in lower:
                    out_name = f"{target_name}_Normal.png"
                elif "_diff_" in lower:
                    out_name = f"{target_name}_Albedo.png"
                tex_dest = os.path.join(out_dir, out_name)
                shutil.copy2(inc_dest, tex_dest)

    if arm_local and os.path.exists(arm_local):
        pack_arm_to_hdrp_maskmap(arm_local, os.path.join(out_dir, f"{target_name}_MaskMap.png"))

    out_fbx = os.path.join(out_dir, f"{target_name}.fbx")
    if os.path.exists(BLENDER_EXE):
        subprocess.run([BLENDER_EXE, "--background", "--python", PREP_SCRIPT, "--", gltf_path, out_fbx], check=True)
    else:
        print(f"[Project BOP] Blender not found at {BLENDER_EXE}")
        return False
    return True


def fetch_polyhaven_texture(tex_id, target_name):
    print(f"[Project BOP] Fetching Poly Haven 2K texture '{tex_id}' -> {target_name}...")
    meta = json.loads(fetch_bytes(f"https://api.polyhaven.com/files/{tex_id}").decode("utf-8"))
    out_dir = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Textures", "Environment", target_name)
    os.makedirs(out_dir, exist_ok=True)

    for map_key, out_suffix in [("Diffuse", "Albedo"), ("nor_gl", "Normal"), ("arm", "ARM")]:
        entry = meta.get(map_key, {}).get("1k", {}).get("png") or meta.get(map_key, {}).get("1k", {}).get("jpg")
        if not entry:
            continue
        dest = os.path.join(out_dir, f"{target_name}_{out_suffix}.png")
        if out_suffix == "ARM":
            raw_arm = os.path.join(out_dir, f"{target_name}_raw_arm.png")
            download_file(entry["url"], raw_arm)
            pack_arm_to_hdrp_maskmap(raw_arm, os.path.join(out_dir, f"{target_name}_MaskMap.png"))
            os.remove(raw_arm)
        else:
            download_file(entry["url"], dest)


def fetch_kenney_characters():
    url = "https://kenney.nl/media/pages/assets/animated-characters-1/7f21667007-1677661853/kenney_animated-characters-1.zip"
    out_dir = os.path.join(PROJECT_ROOT, "Assets", "Models", "Custom", "Characters", "KenneyBot")
    os.makedirs(out_dir, exist_ok=True)
    print("[Project BOP] Fetching Kenney CC0 Animated Characters 1...")
    try:
        data = fetch_bytes(url)
        with zipfile.ZipFile(io.BytesIO(data)) as zf:
            zf.extractall(out_dir)
        print(f"[Project BOP] Extracted Kenney characters to {out_dir}")
    except Exception as ex:
        print(f"[Project BOP] Kenney fetch warning: {ex}")


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "polyhaven":
        fetch_polyhaven_prop(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else sys.argv[2])
    else:
        for asset_id, name in [
            ("concrete_road_barrier", "Barrier"),
            ("wooden_military_crate", "Crate"),
            ("barrel_03", "Barrel"),
            ("ammo_box", "AmmoBox"),
        ]:
            try:
                fetch_polyhaven_prop(asset_id, name)
            except Exception as e:
                print(f"[Project BOP] Prop {asset_id} failed: {e}")

        for tex_id, name in [
            ("clay_plaster", "Sandstone"),
            ("chipped_concrete", "TunnelStone"),
            ("asphalt_02", "Road"),
        ]:
            try:
                fetch_polyhaven_texture(tex_id, name)
            except Exception as e:
                print(f"[Project BOP] Texture {tex_id} failed: {e}")

        fetch_kenney_characters()
