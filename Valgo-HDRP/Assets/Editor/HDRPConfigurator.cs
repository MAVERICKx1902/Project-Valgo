using System.IO;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Valgo.Editor
{
    public static class HDRPConfigurator
    {
        private const string HdrpDir = "Assets/Settings/HDRP";
        private const string HdrpAssetPath = HdrpDir + "/ProjectBOP_HDRPAsset.asset";
        private const string HdrpGlobalPath = HdrpDir + "/ProjectBOP_HDRPGlobalSettings.asset";

        [MenuItem("Project BOP/Configure Unity 6 HDRP Pipeline")]
        public static HDRenderPipelineAsset EnsureHDRPConfigured()
        {
            Directory.CreateDirectory(HdrpDir);

            HDRenderPipelineAsset hdrpAsset = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(HdrpAssetPath);
            if (hdrpAsset == null)
            {
                hdrpAsset = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(hdrpAsset, HdrpAssetPath);
            }

            // Configure AAA HDRP features via SerializedObject so all Unity 6 17.x sub-properties stay safe
            SerializedObject so = new SerializedObject(hdrpAsset);
            SerializedProperty rps = so.FindProperty("m_RenderPipelineSettings");
            if (rps != null)
            {
                // Keep crisp HDRP visuals while disabling unused heavy passes for high PC FPS
                SetBool(rps, "supportSSGI", false);
                SetBool(rps, "supportSSR", true);
                SetBool(rps, "supportSSRTransparent", false);
                SetBool(rps, "supportSubsurfaceScattering", false);
                SetBool(rps, "supportDistortion", false);
                SetBool(rps, "supportTransparentDepthPrepass", false);
                SetBool(rps, "supportTransparentDepthPostpass", false);
                SetBool(rps, "supportVolumetrics", true);
                SetBool(rps, "supportDecals", true);
                SetBool(rps, "supportDecalLayers", true);
                SetBool(rps, "supportMotionVectors", true);
                SetBool(rps, "supportScreenSpaceShadows", true);
                SetBool(rps, "supportLightLayers", true);

                SerializedProperty dynRes = rps.FindPropertyRelative("dynamicResolutionSettings");
                if (dynRes != null)
                {
                    SetBool(dynRes, "enabled", true);
                    SetBool(dynRes, "enableDLSS", true);
                    SetBool(dynRes, "enableFSR2", true);
                    SetBool(dynRes, "useMipBias", true);
                }

                SerializedProperty shadowSettings = rps.FindPropertyRelative("hdShadowInitParams");
                if (shadowSettings != null)
                {
                    SetInt(shadowSettings, "maxShadowRequests", 32);
                    SetInt(shadowSettings, "directionalShadowMapDepthBits", 24);
                }
            }

            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.bundleVersion = "1.0.0";

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hdrpAsset);

            // Assign HDRP as active pipeline in GraphicsSettings & all QualitySettings levels
            GraphicsSettings.defaultRenderPipeline = hdrpAsset;
            int currentQuality = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = hdrpAsset;
            }
            QualitySettings.SetQualityLevel(currentQuality, true);
            QualitySettings.vSyncCount = 1;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Project BOP] Unity 6 HDRP Pipeline configured: " + HdrpAssetPath);
            return hdrpAsset;
        }

        private static void SetBool(SerializedProperty parent, string name, bool value)
        {
            var prop = parent.FindPropertyRelative(name);
            if (prop != null && prop.propertyType == SerializedPropertyType.Boolean)
                prop.boolValue = value;
        }

        private static void SetInt(SerializedProperty parent, string name, int value)
        {
            var prop = parent.FindPropertyRelative(name);
            if (prop != null && prop.propertyType == SerializedPropertyType.Integer)
                prop.intValue = value;
        }
    }
}
