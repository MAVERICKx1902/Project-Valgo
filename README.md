# Project BOP (Valgo-HDRP) — v1.0.0

A tactical 3D first-person shooter built with **Unity 6 (`6000.3.8f1`) High Definition Render Pipeline (HDRP 17.3.0)**, featuring custom multi-material Blender/HDRP weapon & operator models, 128-tick sub-tick movement, spring-damped ballistics, volumetric smoke, NavMesh-driven tactical bots, and a full `de_dust2` arena.

---

## Download & Play (Windows x64 — v1.0.0)

1. Open [**GitHub Releases**](https://github.com/MAVERICKx1902/Project-Valgo/releases/latest).
2. Download **`ProjectBOP-v1.0.0-Windows-x64.zip`**.
3. Extract the `.zip` anywhere on your PC and double-click **`ProjectBOP.exe`**.

> Requirements: Windows 10/11 64-bit with a DirectX 11 / DirectX 12 GPU.

---

## Features

- **10-Weapon Arsenal + Tactical Gloved FPS Hands:** `AK-47`, `M4A4`, `AWP Magnum`, `Desert Eagle .50 AE`, `Butterfly Knife`, `MP5-SD`, `P90`, `SPAS-12`, `USP-S`, and `Karambit` with Hooke's Law spring sway, staged reloads, wall avoidance, wood wallbanging, and bullet drop beyond 25m.
- **128-Tick Movement Kinematics:** Counter-strafing deceleration, coyote jump & jump buffering, tactical sprint (double-tap `Shift`), crouch/slide, dolphin dive, wall-running & wall-kick, `Q`/`E` leaning, and cover mounting (`MMB`).
- **Volumetric Utility & Destructible Cover:** Frag grenades, flashbangs, HDRP `LocalVolumetricFog` smoke (with bullet hole carving & HE dispersion), Sticky Recon Camera (`T` PIP feed), 3D ping wheel (`Left Alt`), and destructible doorway barricades.
- **NavMesh Tactical Bots & Economy:** 6 articulated Tactical Operators (`Practice`, `Easy`, `Normal`, `Hard`), sound-reactive investigation (`SoundEventBus`), cover evaluation, radial buy menu (`B`) with buy-phase refunds, radar minimap, killfeed, and arcade killstreaks.
- **PC Performance Presets:** Choose **Competitive (Max FPS)**, **Balanced HDRP**, or **Ultra HDRP** in Settings alongside Resolution, HDRP Upscaler (DLSS/FSR2/TAA), FOV, V-Sync, and Sensitivity.

---

## Default Controls

| Action | Default Key |
| --- | --- |
| Move / Jump / Crouch | `W A S D` / `Space` / `Left Ctrl` (`C`) |
| Sprint / Tac-Sprint | `Left Shift` (double-tap for Tac-Sprint) |
| Lean Left / Right | `Q` / `E` |
| Fire / Aim (ADS) | `LMB` / `RMB` |
| Reload / Inspect | `R` / `Y` |
| Plant Bomb / Pick Up Weapon | `F` |
| Switch Weapons / Quick-Switch | `1`–`0` / `` ` `` |
| Drop Weapon | `Z` |
| Throw Grenade / Cycle / Jump-Throw | `G` / `X` / `V` |
| Armory Buy Menu | `B` |
| Mount Cover / Recon Cam / Ping Wheel | `Middle Mouse` / `T` / `Left Alt` |
| Scoreboard / Pause | `Tab` / `Esc` |

*All controls can be rebound in **Settings → Controls & Keybinds**.*

---

## Development (Unity 6 + JetBrains Rider)

- **Open Project in Unity:** Run `Open_Unity_Editor.bat` (uses Unity `6000.3.8f1` on `Valgo-HDRP/`).
- **Open C# Solution in JetBrains Rider:** Open `Valgo-HDRP/Valgo-HDRP.sln` directly in JetBrains Rider (`com.unity.ide.rider` is pre-installed).
- **Build Standalone Player:** In Unity menu bar run **Project BOP → Build Standalone (`ProjectBOP.exe`)**, or via CLI:
  ```powershell
  Start-Process -FilePath "C:\Program Files\Unity\Hub\Editor\6000.3.8f1\Editor\Unity.exe" `
    -ArgumentList '-batchmode -quit -projectPath "D:\Project Valgo\Valgo-HDRP" -executeMethod Valgo.Editor.ValgoSceneSetup.BuildStandalone' -Wait
  ```
- **Run EditMode Tests:** Run via JetBrains Rider's Unit Tests window or Unity CLI `-runTests -testPlatform EditMode`.
- **Regenerate Blender HQ Models & PBR Maps:**
  ```powershell
  python Valgo-HDRP/tools/generate_pbr_textures.py
  & "D:\SteamLibrary\steamapps\common\Blender\blender.exe" --background --python Valgo-HDRP/tools/build_hq_models.py
  ```
