import os
import math
import random
from PIL import Image, ImageDraw, ImageFilter

BASE_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX_OUT = os.path.join(BASE_DIR, "Assets", "Models", "Custom", "Materials", "Textures")


def hash2d(x, y, seed):
    n = (x * 374761393 + y * 668265263 + seed * 1442695041) & 0x7FFFFFFF
    n = (n ^ (n >> 13)) * 1274126177
    return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0


def value_noise(x, y, scale, seed):
    gx = x / scale
    gy = y / scale
    x0 = int(math.floor(gx))
    y0 = int(math.floor(gy))
    fx = gx - x0
    fy = gy - y0
    fx = fx * fx * (3.0 - 2.0 * fx)
    fy = fy * fy * (3.0 - 2.0 * fy)
    v00 = hash2d(x0 % 1024, y0 % 1024, seed)
    v10 = hash2d((x0 + 1) % 1024, y0 % 1024, seed)
    v01 = hash2d(x0 % 1024, (y0 + 1) % 1024, seed)
    v11 = hash2d((x0 + 1) % 1024, (y0 + 1) % 1024, seed)
    a = v00 + (v10 - v00) * fx
    b = v01 + (v11 - v01) * fx
    return a + (b - a) * fy


def fbm(x, y, seed, octaves=3):
    val = 0.0
    amp = 0.5
    freq = 32.0
    norm = 0.0
    for i in range(octaves):
        val += value_noise(x, y, freq, seed + i * 17) * amp
        norm += amp
        amp *= 0.5
        freq *= 0.5
    return val / max(1e-5, norm)


def height_to_normal(heights, size, strength):
    nrm = Image.new("RGB", (size, size))
    px = nrm.load()
    for y in range(size):
        ym = (y - 1) % size
        yp = (y + 1) % size
        for x in range(size):
            xm = (x - 1) % size
            xp = (x + 1) % size
            dx = (heights[y * size + xp] - heights[y * size + xm]) * strength
            dy = (heights[yp * size + x] - heights[ym * size + x]) * strength
            nx, ny, nz = -dx, -dy, 1.0
            inv = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
            px[x, y] = (
                int(max(0, min(255, (nx * inv * 0.5 + 0.5) * 255))),
                int(max(0, min(255, (ny * inv * 0.5 + 0.5) * 255))),
                int(max(0, min(255, (nz * inv * 0.5 + 0.5) * 255))),
            )
    return nrm


def generate_set(name, base_rgb, metallic, smoothness, pattern, seed, normal_strength=2.2, size=512):
    os.makedirs(TEX_OUT, exist_ok=True)
    albedo = Image.new("RGB", (size, size))
    mask = Image.new("RGBA", (size, size))
    apx = albedo.load()
    mpx = mask.load()
    heights = [0.5] * (size * size)

    # Precompute 1D directional brush streaks for fast brushed metal
    rng = random.Random(seed)
    row_streaks = [rng.uniform(-0.08, 0.08) for _ in range(size)]

    for y in range(size):
        for x in range(size):
            h = 0.5
            ao = 0.88
            var = 0.0
            local_m = metallic
            local_s = smoothness

            if pattern == "brushed":
                n = value_noise(x * 0.25, y * 2.5, 8.0, seed)
                h = 0.45 + row_streaks[y] + (n - 0.5) * 0.25
                var = (h - 0.5) * 0.14
                local_s = smoothness + (h - 0.5) * 0.14
            elif pattern == "stipple":
                # Diamond tactical grip checkering
                u = (x + y) % 10
                v = (x - y) % 10
                ridge = 1.0 if (u < 5 and v < 5) or (u >= 5 and v >= 5) else 0.15
                n = value_noise(x, y, 24.0, seed)
                h = ridge * 0.75 + n * 0.25
                ao = 0.55 + 0.45 * ridge
                var = (h - 0.5) * 0.16
                local_s = smoothness * (0.7 + 0.4 * ridge)
            elif pattern == "wood":
                warp = fbm(x, y, seed, 3) * 18.0
                ring = math.sin((y * 0.16 + warp) * 0.65) * 0.5 + 0.5
                grain = value_noise(x * 0.2, y * 1.8, 12.0, seed + 5)
                h = ring * 0.6 + grain * 0.4
                ao = 0.68 + 0.32 * h
                var = (h - 0.5) * 0.34
                local_s = smoothness + (ring - 0.5) * 0.10
            elif pattern == "weave":
                # Ripstop ballistic nylon / tactical sleeve weave
                wx = 1.0 if ((x // 4) % 2 == 0) else 0.55
                wy = 1.0 if ((y // 4) % 2 == 0) else 0.55
                grid = 0.15 if (x % 16 == 0 or y % 16 == 0) else 0.0
                n = value_noise(x, y, 28.0, seed)
                h = 0.45 * (wx * wy) + 0.35 * n + grid
                ao = 0.72 + 0.25 * (wx * wy)
                var = (h - 0.5) * 0.18
            elif pattern == "corrugated":
                # Industrial metal panels with vertical ribbing + subtle wear
                wave = math.sin((x / size) * math.pi * 16.0) * 0.5 + 0.5
                wear = fbm(x, y, seed, 3)
                h = wave * 0.72 + wear * 0.28
                ao = 0.58 + 0.42 * wave
                var = (wear - 0.5) * 0.22 + (wave - 0.5) * 0.08
                if wear > 0.78:
                    # Subtle edge paint wear exposing bare metal
                    local_m = min(1.0, metallic + 0.28)
                    local_s = min(1.0, smoothness + 0.18)
            elif pattern == "leather":
                cell = abs(math.sin(x * 0.35 + value_noise(x, y, 10.0, seed) * 2.0) *
                           math.cos(y * 0.35 + value_noise(x, y, 10.0, seed + 3) * 2.0))
                h = cell * 0.7 + 0.15
                ao = 0.65 + 0.35 * cell
                var = (h - 0.5) * 0.14
                local_s = smoothness * (0.8 + 0.35 * cell)
            else:
                n = fbm(x, y, seed, 2)
                h = n
                var = (n - 0.5) * 0.08

            heights[y * size + x] = h
            r = int(max(0, min(255, base_rgb[0] * (1.0 + var))))
            g = int(max(0, min(255, base_rgb[1] * (1.0 + var))))
            b = int(max(0, min(255, base_rgb[2] * (1.0 + var))))
            apx[x, y] = (r, g, b)

            m_b = int(max(0, min(255, local_m * 255)))
            ao_b = int(max(0, min(255, ao * 255)))
            s_b = int(max(0, min(255, local_s * 255)))
            mpx[x, y] = (m_b, ao_b, 128, s_b)

    nrm = height_to_normal(heights, size, normal_strength)
    albedo.save(os.path.join(TEX_OUT, f"{name}_Albedo.png"))
    nrm.save(os.path.join(TEX_OUT, f"{name}_Normal.png"))
    mask.save(os.path.join(TEX_OUT, f"{name}_MaskMap.png"))
    print(f"[PBR] Generated {name} ({size}x{size})")


def pack_m4_maskmap():
    m4_tex = os.path.join(BASE_DIR, "Assets", "Models", "Custom", "M4A4", "textures")
    out_m4 = os.path.join(m4_tex, "M4_MaskMap.png")
    m4_d = os.path.join(m4_tex, "M4_D.png")
    if os.path.exists(m4_d):
        with Image.open(m4_d).convert("L") as lum:
            w, h = lum.size
            # Build crisp HDRP MaskMap from luminance contrast
            r_met = lum.point(lambda p: int(min(255, max(85, p * 0.85 + 60))))
            g_ao = lum.point(lambda p: int(min(255, max(120, p * 0.5 + 125))))
            b_det = Image.new("L", (w, h), 128)
            a_sm = lum.point(lambda p: int(min(220, max(70, p * 0.6 + 65))))
            Image.merge("RGBA", (r_met, g_ao, b_det, a_sm)).save(out_m4)
            print(f"[PBR] Packed M4_MaskMap.png ({w}x{h})")

    glove_spec = os.path.join(m4_tex, "Glove_Specular.png")
    if os.path.exists(glove_spec):
        with Image.open(glove_spec).convert("L") as gs:
            w, h = gs.size
            r_met = Image.new("L", (w, h), 20)
            g_ao = Image.new("L", (w, h), 220)
            b_det = Image.new("L", (w, h), 128)
            Image.merge("RGBA", (r_met, g_ao, b_det, gs)).save(os.path.join(m4_tex, "Glove_MaskMap.png"))
            print(f"[PBR] Packed Glove_MaskMap.png ({w}x{h})")


def main():
    specs = [
        ("BluedSteel", (58, 63, 72), 0.88, 0.58, "brushed", 101, 2.0),
        ("StainlessSteel", (196, 202, 208), 0.95, 0.78, "brushed", 102, 1.6),
        ("DarkGunMetal", (36, 38, 43), 0.86, 0.48, "brushed", 103, 2.2),
        ("PolymerStippled", (30, 32, 36), 0.05, 0.34, "stipple", 104, 3.0),
        ("TanPolymer", (134, 114, 84), 0.04, 0.36, "weave", 105, 1.8),
        ("OlivePolymer", (64, 84, 58), 0.06, 0.42, "weave", 106, 1.8),
        ("LaminateWood", (118, 72, 40), 0.00, 0.44, "wood", 107, 2.4),
        ("TitaniumBlade", (175, 184, 194), 0.96, 0.85, "brushed", 108, 1.4),
        ("OpticGlass", (22, 68, 86), 0.15, 0.96, "smooth", 109, 0.4),
        ("TacticalFabric", (54, 62, 54), 0.02, 0.24, "weave", 110, 2.6),
        ("LeatherGlove", (34, 34, 37), 0.08, 0.42, "leather", 111, 2.8),
        ("SkinTone", (176, 130, 102), 0.00, 0.32, "smooth", 112, 0.8),
        ("ArmorPlate", (68, 76, 62), 0.16, 0.40, "weave", 113, 2.5),
        ("VisorGlow", (20, 175, 225), 0.90, 0.92, "smooth", 114, 0.5),
        ("CorrugatedOlive", (58, 78, 56), 0.55, 0.44, "corrugated", 115, 3.4),
        ("CorrugatedDoor", (56, 66, 78), 0.78, 0.50, "corrugated", 116, 2.8),
    ]
    for args in specs:
        generate_set(*args, size=512)
    pack_m4_maskmap()


if __name__ == "__main__":
    main()
