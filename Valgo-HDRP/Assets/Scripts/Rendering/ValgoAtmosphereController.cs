using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Valgo.Rendering
{
    /// <summary>
    /// Configures Unity 6 HDRP lighting, PhysicallyBasedSky, Volumetric Fog,
    /// SSR, Contact Shadows, ACES Tonemapping, and PC Quality Preset scaling.
    /// </summary>
    public class ValgoAtmosphereController : MonoBehaviour
    {
        [Header("Sun & Sky")]
        public float sunIntensityLux = 110000f;
        public float sunTemperatureKelvin = 5600f;
        public Vector3 sunEulerAngles = new Vector3(34f, -38f, 0f);

        [Header("Volumetric Fog")]
        public float fogAttenuationDistance = 120f;
        public float volumetricAnisotropy = 0.62f;

        private Volume globalVolume;
        private Light sunLight;
        private HDAdditionalLightData sunHdData;
        private Fog fogOverride;
        private ScreenSpaceReflection ssrOverride;
        private ContactShadows contactShadowsOverride;
        private MicroShadowing microShadowsOverride;

        public void InitializeAtmosphere(Transform levelRoot)
        {
            SetupPhysicalSun(levelRoot);
            SetupGlobalHDRPVolume(levelRoot);
            SetupTunnelAndInteriorLights(levelRoot);
            SetupZoneReflectionProbes(levelRoot);

            int preset = PlayerPrefs.GetInt("BOP_QUALITY_PRESET", 1);
            ApplyQualityPreset(preset);
        }

        public void ApplyQualityPreset(int preset)
        {
            // 0 = Competitive (High FPS), 1 = Balanced HDRP, 2 = Ultra HDRP
            if (sunHdData != null)
            {
                sunHdData.SetShadowResolution(preset == 0 ? 1024 : (preset == 2 ? 2048 : 1536));
            }
            if (fogOverride != null)
            {
                fogOverride.enableVolumetricFog.Override(preset > 0);
                fogOverride.volumetricFogBudget = preset == 2 ? 0.40f : 0.22f;
            }
            if (ssrOverride != null)
            {
                ssrOverride.enabled.Override(preset >= 1);
                ssrOverride.minSmoothness = preset == 2 ? 0.50f : 0.65f;
            }
            if (contactShadowsOverride != null)
            {
                contactShadowsOverride.enable.Override(preset >= 1);
            }
            if (microShadowsOverride != null)
            {
                microShadowsOverride.enable.Override(preset == 2);
            }
        }

        private void SetupPhysicalSun(Transform parent)
        {
            GameObject sunGo = new GameObject("BOP_Sun_DirectionalLight");
            sunGo.transform.SetParent(parent);
            sunGo.transform.rotation = Quaternion.Euler(sunEulerAngles);

            sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = Color.white;
            sunLight.useColorTemperature = true;
            sunLight.colorTemperature = sunTemperatureKelvin;
            sunLight.intensity = sunIntensityLux;
            sunLight.shadows = LightShadows.Soft;

            sunHdData = sunGo.AddComponent<HDAdditionalLightData>();
            sunHdData.EnableColorTemperature(true);
            sunHdData.SetIntensity(sunIntensityLux, LightUnit.Lux);
            sunHdData.SetShadowResolution(1536);
            sunHdData.angularDiameter = 0.53f;
            sunHdData.volumetricDimmer = 1.15f;
            sunHdData.affectsVolumetric = true;
            sunHdData.shadowDimmer = 1.0f;
        }

        private void SetupGlobalHDRPVolume(Transform parent)
        {
            GameObject volGo = new GameObject("BOP_Global_HDRP_Volume");
            volGo.transform.SetParent(parent);

            globalVolume = volGo.AddComponent<Volume>();
            globalVolume.isGlobal = true;
            globalVolume.priority = 10f;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            globalVolume.sharedProfile = profile;

            var visEnv = profile.Add<VisualEnvironment>(true);
            visEnv.skyType.Override((int)SkyType.PhysicallyBased);
            visEnv.skyAmbientMode.Override(SkyAmbientMode.Dynamic);

            var pbsSky = profile.Add<PhysicallyBasedSky>(true);
            pbsSky.aerosolDensity.Override(0.42f);
            pbsSky.aerosolAnisotropy.Override(0.72f);
            pbsSky.groundTint.Override(new Color(0.55f, 0.45f, 0.32f));
            pbsSky.horizonTint.Override(new Color(0.95f, 0.85f, 0.72f));
            pbsSky.zenithTint.Override(new Color(0.55f, 0.75f, 1.0f));
            pbsSky.exposure.Override(0.0f);

            fogOverride = profile.Add<Fog>(true);
            fogOverride.enabled.Override(true);
            fogOverride.enableVolumetricFog.Override(true);
            fogOverride.meanFreePath.Override(fogAttenuationDistance);
            fogOverride.baseHeight.Override(-2f);
            fogOverride.maximumHeight.Override(45f);
            fogOverride.anisotropy.Override(volumetricAnisotropy);
            fogOverride.albedo.Override(new Color(0.92f, 0.85f, 0.75f));
            fogOverride.globalLightProbeDimmer.Override(0.85f);
            fogOverride.volumetricFogBudget = 0.22f;

            var exposure = profile.Add<Exposure>(true);
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(12.2f);

            var ssgi = profile.Add<GlobalIllumination>(true);
            ssgi.enable.Override(false);

            ssrOverride = profile.Add<ScreenSpaceReflection>(true);
            ssrOverride.enabled.Override(true);
            ssrOverride.tracing.Override(RayCastingMode.RayMarching);
            ssrOverride.minSmoothness = 0.65f;
            ssrOverride.smoothnessFadeStart = 0.72f;

            contactShadowsOverride = profile.Add<ContactShadows>(true);
            contactShadowsOverride.enable.Override(true);
            contactShadowsOverride.length.Override(0.32f);
            contactShadowsOverride.opacity.Override(0.80f);

            microShadowsOverride = profile.Add<MicroShadowing>(true);
            microShadowsOverride.enable.Override(false);
            microShadowsOverride.opacity.Override(0.70f);

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.16f);
            bloom.threshold.Override(1.15f);
            bloom.scatter.Override(0.62f);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.contrast.Override(10f);
            colorAdj.saturation.Override(6f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.14f);
            vignette.smoothness.Override(0.45f);
        }

        private void SetupTunnelAndInteriorLights(Transform parent)
        {
            GameObject lightsRoot = new GameObject("BOP_Interior_Lights");
            lightsRoot.transform.SetParent(parent);

            // Fill point lights intentionally skip cubemap shadow passes (eliminates 36+ extra shadow renders/frame)
            CreatePointLight(lightsRoot.transform, "Light_UpperTunnel_01", new Vector3(-26f, 5.2f, 26f), new Color(1.0f, 0.74f, 0.44f), 2800f, 16f);
            CreatePointLight(lightsRoot.transform, "Light_UpperTunnel_02", new Vector3(-26f, 5.2f, 12f), new Color(1.0f, 0.74f, 0.44f), 2800f, 16f);
            CreatePointLight(lightsRoot.transform, "Light_LowerTunnel_01", new Vector3(-14f, 3.8f, 14f), new Color(1.0f, 0.78f, 0.50f), 2200f, 14f);
            CreatePointLight(lightsRoot.transform, "Light_LongDoors", new Vector3(22f, 4.8f, 36f), new Color(1.0f, 0.85f, 0.65f), 2400f, 15f);
            CreatePointLight(lightsRoot.transform, "Light_MidDoors", new Vector3(0f, 4.5f, -6f), new Color(0.95f, 0.88f, 0.76f), 1800f, 14f);
            CreatePointLight(lightsRoot.transform, "Light_ASite_Accent", new Vector3(22f, 5.5f, -17f), new Color(1.0f, 0.88f, 0.70f), 2000f, 18f);
            CreatePointLight(lightsRoot.transform, "Light_BSite_Accent", new Vector3(-29f, 5.5f, -19f), new Color(0.85f, 0.90f, 1.0f), 2000f, 18f);
        }

        private void CreatePointLight(Transform parent, string name, Vector3 pos, Color col, float lumens, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;

            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.shadows = LightShadows.None;

            var hd = go.AddComponent<HDAdditionalLightData>();
            hd.SetIntensity(lumens, LightUnit.Lumen);
            hd.affectsVolumetric = false;
        }

        private void SetupZoneReflectionProbes(Transform parent)
        {
            GameObject probesRoot = new GameObject("BOP_Reflection_Probes");
            probesRoot.transform.SetParent(parent);

            // 3 regional time-sliced probes eliminate startup cubemap hitching
            CreateProbe(probesRoot.transform, "Probe_MapMain", new Vector3(4f, 5f, 10f), new Vector3(85f, 20f, 95f));
            CreateProbe(probesRoot.transform, "Probe_BTunnels", new Vector3(-24f, 3.5f, 18f), new Vector3(22f, 10f, 32f));
            CreateProbe(probesRoot.transform, "Probe_BSite", new Vector3(-29f, 4f, -19f), new Vector3(26f, 14f, 26f));
        }

        private void CreateProbe(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;

            ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.size = size;
            probe.resolution = 64;
            probe.boxProjection = true;
        }
    }
}
