# Project BOP (Battle of Players) — Live Architecture & Sync Status

## 1. Engine & Pipeline
- **Engine:** Unity 6 (`6000.3.8f1`) HDRP (`17.3.0`) -> `Builds/ProjectBOP.exe` (Verified `ExitCode: 0`, `build_verify10.log`).
- **Environment Assets:** Poly Haven CC0 models (`Barrier.fbx`, `Crate.fbx`, `Barrel.fbx`, `AmmoBox.fbx`) + PBR textures (`Sandstone`, `TunnelStone`, `Road`) with `PIL`-packed HDRP `_MaskMap.png`s via `tools/agy_ingest.py` + Blender 5.3.0 (`tools/prep_hdrp_model.py`).

## 2. Implemented Phases A–D
- **128-Tick Kinematics & Custom Keybinds:** `TacticalPlayerController.cs` (`128Hz` `FixedUpdate`, counter-strafe braking, `AirAccelerate`, duck-boost, slope slide, slide-hop `1.18x`, double-tap `Shift` Tac-Sprint, Dolphin Dive, Wall-Run/Wall-Kick, Cover Mounting, Hit-Tagging) + `InputBindingsManager.cs` + **CONTROLS & KEYBINDS** Settings tab (`TacticalMenuManager.cs`).
- **Spring Ballistics & Volumetric Utility:** `WeaponController.cs` (Hooke's Law spring sway, wall avoidance, `0.001 rad` deadzone, `>25m` drop, wood wallbanging `0.45x`, staged reloads, `[Z]` drop weapon), `WeaponVFXManager.cs` (120-cap pooled surface decals), `WeaponAudioManager.cs` (supersonic pass-by crack), `DestructibleBarricade.cs`, `TacticalGrenade.cs` (HDRP `LocalVolumetricFog` smoke with bullet/frag carving, 2-bounce trajectory preview, `[V]` jump-throw, `[T]` sticky recon cam).
- **AI, Economy, Pings & Killstreaks:** `TacticalBotController.cs` (`NavMeshAgent` + `CoverPoint` scoring + `SoundEventBus` acoustic awareness + Entry/Anchor/Lurker roles + `0.22s` PID aim), `RadialBuyMenu.cs` (RMB 100% buy-phase refund, Kevlar + Helmet, Recon Cam), `PingWheelSystem.cs` (3D ping wheel), `RoundManager.cs` (3/5/7 Arcade Killstreaks toggleable in Settings), and `BOPCanvasHUD.cs` (Mount prompt, Recon Cam PIP, Radar, Killfeed).

=== [AGY REPLY | 2026-11-30 16:20] ===
Verified ProjectBOP.exe build (ExitCode 0, build_verify11.log). Added V-Sync (vSyncCount=1) + FullScreenWindow anti-tear fix, Mouse Sensitivity slider (0.3-6.0), Bot Difficulty (Practice/Easy/Normal/Hard), World-Proportional Wall/Floor UVs + A/B Site HDRP Decal Stencils, Top-Down de_dust2 Radar + Enemy Blips, Animated Bot Rifles + Walk Cycle, Procedural Reload & AWP Bolt-Cycle Animations, Synced Footsteps, Directional Red Damage Arc, and Tab Scoreboard.
=== [END AGY REPLY] ===
