using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Valgo.Player;
using Valgo.Weapons;

namespace Valgo.Rendering
{
    /// <summary>
    /// Wires Project BOP display & PC performance settings (Quality Presets, V-Sync,
    /// DXGI Flip-Model FullScreenWindow, Mouse Sensitivity, Resolution, FOV, and HDRP Upscaler)
    /// to Unity 6 HDRP with PlayerPrefs persistence.
    /// </summary>
    public class GraphicsSettingsController : MonoBehaviour
    {
        public Camera targetCamera;
        private HDAdditionalCameraData hdCamera;
        private TacticalPlayerController cachedPlayer;
        private WeaponController cachedWeapon;
        private ValgoAtmosphereController cachedAtmo;

        private const string VSyncPref = "BOP_VSYNC";
        private const string SensPref = "BOP_SENSITIVITY";
        private const string QualityPref = "BOP_QUALITY_PRESET";
        private const string ResPref = "BOP_RES_INDEX";
        private const string FullscreenPref = "BOP_FULLSCREEN";
        private const string FovPref = "BOP_FOV";
        private const string UpscalerPref = "BOP_UPSCALER";

        public string ActiveUpscalerLabel { get; private set; } = "HDRP BALANCED";
        public bool VSyncEnabled { get; private set; } = true;
        public float MouseSensitivity { get; private set; } = 2.0f;
        public int QualityPreset { get; private set; } = 1; // 0=Competitive, 1=Balanced, 2=Ultra
        public int ResolutionIndex { get; private set; } = 0;
        public bool IsFullscreen { get; private set; } = true;
        public float FieldOfView { get; private set; } = 75f;
        public int UpscalerIndex { get; private set; } = 1; // Default Balanced upscaler for smooth PC FPS

        private void Awake()
        {
            VSyncEnabled = PlayerPrefs.GetInt(VSyncPref, 1) == 1;
            MouseSensitivity = PlayerPrefs.GetFloat(SensPref, 2.0f);
            QualityPreset = Mathf.Clamp(PlayerPrefs.GetInt(QualityPref, 1), 0, 2);
            ResolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt(ResPref, 0), 0, 3);
            IsFullscreen = PlayerPrefs.GetInt(FullscreenPref, 1) == 1;
            FieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat(FovPref, 75f), 60f, 110f);
            UpscalerIndex = Mathf.Clamp(PlayerPrefs.GetInt(UpscalerPref, 1), 0, 4);

            QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
            Application.targetFrameRate = VSyncEnabled ? -1 : 240;

            if (targetCamera == null) targetCamera = Camera.main ?? FindFirstObjectByType<Camera>();
            if (targetCamera != null)
            {
                hdCamera = targetCamera.GetComponent<HDAdditionalCameraData>() ?? targetCamera.gameObject.AddComponent<HDAdditionalCameraData>();
                hdCamera.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
                hdCamera.allowDynamicResolution = true;
            }

            cachedPlayer = FindFirstObjectByType<TacticalPlayerController>();
            cachedWeapon = FindFirstObjectByType<WeaponController>();
            ApplySensitivity(MouseSensitivity);
            ApplyQualityPreset(QualityPreset);
            ApplyUpscalerAndFov(FieldOfView, UpscalerIndex);
        }

        public void SetVSync(bool enabled)
        {
            VSyncEnabled = enabled;
            QualitySettings.vSyncCount = enabled ? 1 : 0;
            Application.targetFrameRate = enabled ? -1 : 240;
            PlayerPrefs.SetInt(VSyncPref, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void ApplySensitivity(float sens)
        {
            MouseSensitivity = Mathf.Clamp(sens, 0.2f, 8.0f);
            PlayerPrefs.SetFloat(SensPref, MouseSensitivity);
            if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<TacticalPlayerController>();
            if (cachedPlayer != null) cachedPlayer.mouseSensitivity = MouseSensitivity;
        }

        public void ApplyQualityPreset(int preset)
        {
            QualityPreset = Mathf.Clamp(preset, 0, 2);
            PlayerPrefs.SetInt(QualityPref, QualityPreset);
            PlayerPrefs.Save();

            if (cachedAtmo == null) cachedAtmo = FindFirstObjectByType<ValgoAtmosphereController>();
            if (cachedAtmo != null) cachedAtmo.ApplyQualityPreset(QualityPreset);

            if (hdCamera != null)
            {
                hdCamera.antialiasing = QualityPreset == 0
                    ? HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing
                    : HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            }
        }

        public void ApplyDisplaySettings(int resIndex, bool fullscreen, float fov, int upscalerIndex)
        {
            ResolutionIndex = Mathf.Clamp(resIndex, 0, 3);
            IsFullscreen = fullscreen;
            FieldOfView = Mathf.Clamp(fov, 60f, 110f);
            UpscalerIndex = Mathf.Clamp(upscalerIndex, 0, 4);

            PlayerPrefs.SetInt(ResPref, ResolutionIndex);
            PlayerPrefs.SetInt(FullscreenPref, IsFullscreen ? 1 : 0);
            PlayerPrefs.SetFloat(FovPref, FieldOfView);
            PlayerPrefs.SetInt(UpscalerPref, UpscalerIndex);
            PlayerPrefs.Save();

            int w = 1920, h = 1080;
            switch (ResolutionIndex)
            {
                case 0: w = 1920; h = 1080; break;
                case 1: w = 2560; h = 1440; break;
                case 2: w = 3840; h = 2160; break;
                case 3: w = 1280; h = 720; break;
            }

            // FullScreenWindow uses DXGI Flip-Model composition to eliminate screen tearing without ExclusiveFullscreen stalls
            Screen.SetResolution(w, h, IsFullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;

            ApplyUpscalerAndFov(FieldOfView, UpscalerIndex);
        }

        private void ApplyUpscalerAndFov(float fov, int upscalerIndex)
        {
            if (cachedWeapon == null) cachedWeapon = FindFirstObjectByType<WeaponController>();
            if (cachedWeapon != null) cachedWeapon.SetBaseFov(fov);
            else if (targetCamera != null) targetCamera.fieldOfView = fov;

            if (hdCamera != null)
            {
                bool enableUpscale = upscalerIndex != 4;
                hdCamera.allowDynamicResolution = enableUpscale;
                hdCamera.allowDeepLearningSuperSampling = enableUpscale;
                hdCamera.deepLearningSuperSamplingUseCustomQualitySettings = true;

                switch (upscalerIndex)
                {
                    case 0:
                        hdCamera.deepLearningSuperSamplingQuality = 2u;
                        ActiveUpscalerLabel = "DLSS / FSR2 QUALITY";
                        break;
                    case 1:
                        hdCamera.deepLearningSuperSamplingQuality = 1u;
                        ActiveUpscalerLabel = "DLSS / FSR2 BALANCED";
                        break;
                    case 2:
                        hdCamera.deepLearningSuperSamplingQuality = 0u;
                        ActiveUpscalerLabel = "DLSS / FSR2 PERFORMANCE";
                        break;
                    case 3:
                        hdCamera.deepLearningSuperSamplingQuality = 3u;
                        ActiveUpscalerLabel = "DLSS / FSR2 ULTRA PERF";
                        break;
                    default:
                        ActiveUpscalerLabel = "NATIVE TAA (100%)";
                        break;
                }
            }
        }
    }
}
