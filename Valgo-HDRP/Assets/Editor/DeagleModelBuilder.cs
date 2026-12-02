using System.IO;
using UnityEditor;
using UnityEngine;

namespace Valgo.Editor
{
    /// <summary>
    /// Builds a detailed multi-part Brushed Stainless Steel Desert Eagle .50 AE
    /// prefab modeled after the user's reference image (ported muzzle brake,
    /// Picatinny top/bottom rails, serrated slide, beaver-tail, and black stippled grip).
    /// </summary>
    public static class DeagleModelBuilder
    {
        private const string DeagleDir = "Assets/Models/Custom/Deagle";
        private const string DeaglePrefabPath = DeagleDir + "/Deagle.prefab";

        [MenuItem("Project BOP/Custom Models/Rebuild Desert Eagle .50 AE Prefab")]
        public static GameObject BuildDeaglePrefab()
        {
            Directory.CreateDirectory(DeagleDir);
            Shader hdrpLit = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");

            Material steelMat = CreateMat(DeagleDir + "/Deagle_Steel_HDRP.mat", hdrpLit, new Color(0.76f, 0.78f, 0.80f), 0.94f, 0.82f);
            Material darkSteelMat = CreateMat(DeagleDir + "/Deagle_DarkSteel_HDRP.mat", hdrpLit, new Color(0.14f, 0.15f, 0.16f), 0.85f, 0.55f);
            Material gripMat = CreateMat(DeagleDir + "/Deagle_Grip_HDRP.mat", hdrpLit, new Color(0.08f, 0.08f, 0.09f), 0.05f, 0.32f);

            GameObject root = new GameObject("DesertEagle_50AE");

            // 1. Main Barrel Shroud & Upper Frame (+Z is forward barrel)
            AddPart(root, "BarrelShroud", PrimitiveType.Cube, new Vector3(0f, 0.032f, 0.085f), new Vector3(0.030f, 0.036f, 0.21f), Quaternion.identity, steelMat);
            // Angled muzzle chin cut
            AddPart(root, "MuzzleChin", PrimitiveType.Cube, new Vector3(0f, 0.025f, 0.185f), new Vector3(0.029f, 0.026f, 0.028f), Quaternion.Euler(28f, 0f, 0f), steelMat);
            // Recessed muzzle bore
            AddPart(root, "MuzzleBore", PrimitiveType.Cylinder, new Vector3(0f, 0.036f, 0.193f), new Vector3(0.013f, 0.008f, 0.013f), Quaternion.Euler(90f, 0f, 0f), darkSteelMat);

            // 2. Ported Muzzle Brake Slots (4 slots on each side)
            for (int i = 0; i < 4; i++)
            {
                float z = 0.148f + i * 0.011f;
                AddPart(root, "PortL_" + i, PrimitiveType.Cube, new Vector3(-0.0145f, 0.038f, z), new Vector3(0.004f, 0.018f, 0.005f), Quaternion.Euler(-12f, 0f, 0f), darkSteelMat);
                AddPart(root, "PortR_" + i, PrimitiveType.Cube, new Vector3(0.0145f, 0.038f, z), new Vector3(0.004f, 0.018f, 0.005f), Quaternion.Euler(-12f, 0f, 0f), darkSteelMat);
            }

            // 3. Top & Bottom Picatinny Rail Teeth
            AddPart(root, "TopRailBase", PrimitiveType.Cube, new Vector3(0f, 0.052f, 0.08f), new Vector3(0.021f, 0.006f, 0.16f), Quaternion.identity, steelMat);
            for (int i = 0; i < 10; i++)
            {
                float z = 0.01f + i * 0.015f;
                AddPart(root, "TopTooth_" + i, PrimitiveType.Cube, new Vector3(0f, 0.056f, z), new Vector3(0.021f, 0.005f, 0.008f), Quaternion.identity, steelMat);
            }
            AddPart(root, "BottomRailBase", PrimitiveType.Cube, new Vector3(0f, 0.010f, 0.095f), new Vector3(0.021f, 0.006f, 0.11f), Quaternion.identity, steelMat);
            for (int i = 0; i < 6; i++)
            {
                float z = 0.05f + i * 0.016f;
                AddPart(root, "BotTooth_" + i, PrimitiveType.Cube, new Vector3(0f, 0.005f, z), new Vector3(0.021f, 0.005f, 0.008f), Quaternion.identity, steelMat);
            }

            // 4. Rear Slide, Serrations & Iron Sights
            AddPart(root, "RearSlide", PrimitiveType.Cube, new Vector3(0f, 0.032f, -0.052f), new Vector3(0.032f, 0.036f, 0.075f), Quaternion.identity, steelMat);
            for (int i = 0; i < 6; i++)
            {
                float z = -0.076f + i * 0.007f;
                AddPart(root, "SerrL_" + i, PrimitiveType.Cube, new Vector3(-0.0162f, 0.031f, z), new Vector3(0.002f, 0.024f, 0.003f), Quaternion.identity, darkSteelMat);
                AddPart(root, "SerrR_" + i, PrimitiveType.Cube, new Vector3(0.0162f, 0.031f, z), new Vector3(0.002f, 0.024f, 0.003f), Quaternion.identity, darkSteelMat);
            }
            // Front & Rear Iron Sights + Safety Lever
            AddPart(root, "FrontSight", PrimitiveType.Cube, new Vector3(0f, 0.060f, 0.175f), new Vector3(0.004f, 0.010f, 0.014f), Quaternion.Euler(-20f, 0f, 0f), darkSteelMat);
            AddPart(root, "RearSightL", PrimitiveType.Cube, new Vector3(-0.007f, 0.055f, -0.078f), new Vector3(0.006f, 0.010f, 0.014f), Quaternion.identity, darkSteelMat);
            AddPart(root, "RearSightR", PrimitiveType.Cube, new Vector3(0.007f, 0.055f, -0.078f), new Vector3(0.006f, 0.010f, 0.014f), Quaternion.identity, darkSteelMat);
            AddPart(root, "Safety", PrimitiveType.Cylinder, new Vector3(-0.017f, 0.040f, -0.068f), new Vector3(0.010f, 0.004f, 0.010f), Quaternion.Euler(0f, 0f, 90f), darkSteelMat);

            // 5. Lower Frame, Beaver-Tail & Trigger Guard
            AddPart(root, "LowerFrame", PrimitiveType.Cube, new Vector3(0f, 0.012f, -0.01f), new Vector3(0.026f, 0.018f, 0.14f), Quaternion.identity, steelMat);
            AddPart(root, "BeaverTail", PrimitiveType.Cube, new Vector3(0f, 0.016f, -0.088f), new Vector3(0.022f, 0.008f, 0.030f), Quaternion.Euler(12f, 0f, 0f), steelMat);
            AddPart(root, "TriggerGuardBottom", PrimitiveType.Cube, new Vector3(0f, -0.024f, 0.015f), new Vector3(0.016f, 0.006f, 0.048f), Quaternion.identity, steelMat);
            AddPart(root, "TriggerGuardFront", PrimitiveType.Cube, new Vector3(0f, -0.006f, 0.036f), new Vector3(0.016f, 0.036f, 0.006f), Quaternion.identity, steelMat);
            AddPart(root, "Trigger", PrimitiveType.Cube, new Vector3(0f, -0.006f, 0.008f), new Vector3(0.006f, 0.020f, 0.008f), Quaternion.Euler(22f, 0f, 0f), darkSteelMat);

            // 6. Grip Frame, Stippled Black Panels & Mag Baseplate
            AddPart(root, "GripFrame", PrimitiveType.Cube, new Vector3(0f, -0.048f, -0.046f), new Vector3(0.028f, 0.105f, 0.046f), Quaternion.Euler(14f, 0f, 0f), steelMat);
            AddPart(root, "GripPanelL", PrimitiveType.Cube, new Vector3(-0.015f, -0.048f, -0.046f), new Vector3(0.004f, 0.086f, 0.038f), Quaternion.Euler(14f, 0f, 0f), gripMat);
            AddPart(root, "GripPanelR", PrimitiveType.Cube, new Vector3(0.015f, -0.048f, -0.046f), new Vector3(0.004f, 0.086f, 0.038f), Quaternion.Euler(14f, 0f, 0f), gripMat);
            AddPart(root, "MagBaseplate", PrimitiveType.Cube, new Vector3(0f, -0.100f, -0.058f), new Vector3(0.030f, 0.010f, 0.048f), Quaternion.Euler(14f, 0f, 0f), darkSteelMat);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, DeaglePrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Project BOP] Built Reference-Matched Desert Eagle prefab: " + DeaglePrefabPath);
            return prefab;
        }

        private static void AddPart(GameObject parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material CreateMat(string path, Shader shader, Color col, float metallic, float smoothness)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
