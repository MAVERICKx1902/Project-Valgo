using System.IO;
using UnityEditor;
using UnityEngine;

namespace Valgo.Editor
{
    /// <summary>
    /// Builds crisp multi-part HDRP weapon prefabs for the expanded Project BOP arsenal:
    /// MP5-SD, P90, SPAS-12, USP-S (Silenced), and Karambit.
    /// </summary>
    public static class ArsenalModelBuilder
    {
        private const string ArsenalDir = "Assets/Models/Custom/Arsenal";

        [MenuItem("Project BOP/Custom Models/Build Expanded Arsenal Prefabs")]
        public static void BuildAllArsenalPrefabs()
        {
            Directory.CreateDirectory(ArsenalDir);
            Shader hdrpLit = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");

            Material gunMetal = MakeMat(ArsenalDir + "/Arsenal_GunMetal.mat", hdrpLit, new Color(0.16f, 0.17f, 0.19f), 0.85f, 0.65f);
            Material polymer = MakeMat(ArsenalDir + "/Arsenal_Polymer.mat", hdrpLit, new Color(0.09f, 0.09f, 0.10f), 0.08f, 0.35f);
            Material tanPoly = MakeMat(ArsenalDir + "/Arsenal_Tan.mat", hdrpLit, new Color(0.48f, 0.42f, 0.32f), 0.08f, 0.35f);
            Material bladeSteel = MakeMat(ArsenalDir + "/Arsenal_Blade.mat", hdrpLit, new Color(0.75f, 0.78f, 0.82f), 0.96f, 0.88f);

            BuildMP5(gunMetal, polymer);
            BuildP90(tanPoly, polymer, gunMetal);
            BuildSPAS12(gunMetal, polymer);
            BuildUSPS(gunMetal, polymer);
            BuildKarambit(bladeSteel, polymer);

            AssetDatabase.SaveAssets();
        }

        private static void BuildMP5(Material metal, Material poly)
        {
            GameObject root = new GameObject("MP5_SD");
            Part(root, "Receiver", PrimitiveType.Cube, new Vector3(0, 0.02f, 0.02f), new Vector3(0.036f, 0.055f, 0.24f), Quaternion.identity, metal);
            Part(root, "Suppressor", PrimitiveType.Cylinder, new Vector3(0, 0.028f, 0.22f), new Vector3(0.034f, 0.11f, 0.034f), Quaternion.Euler(90, 0, 0), poly);
            Part(root, "Mag", PrimitiveType.Cube, new Vector3(0, -0.07f, 0.06f), new Vector3(0.022f, 0.13f, 0.030f), Quaternion.Euler(-12, 0, 0), metal);
            Part(root, "Grip", PrimitiveType.Cube, new Vector3(0, -0.055f, -0.05f), new Vector3(0.028f, 0.09f, 0.036f), Quaternion.Euler(16, 0, 0), poly);
            Part(root, "Stock", PrimitiveType.Cube, new Vector3(0, 0.02f, -0.15f), new Vector3(0.028f, 0.045f, 0.14f), Quaternion.identity, poly);
            Part(root, "Sight", PrimitiveType.Cube, new Vector3(0, 0.055f, 0.02f), new Vector3(0.016f, 0.016f, 0.04f), Quaternion.identity, metal);
            Save(root, "mp5");
        }

        private static void BuildP90(Material tan, Material poly, Material metal)
        {
            GameObject root = new GameObject("P90");
            Part(root, "Body", PrimitiveType.Cube, new Vector3(0, 0.01f, 0.02f), new Vector3(0.044f, 0.085f, 0.38f), Quaternion.identity, tan);
            Part(root, "TopMag", PrimitiveType.Cube, new Vector3(0, 0.055f, 0.05f), new Vector3(0.036f, 0.024f, 0.22f), Quaternion.identity, poly);
            Part(root, "Barrel", PrimitiveType.Cylinder, new Vector3(0, 0.02f, 0.24f), new Vector3(0.018f, 0.04f, 0.018f), Quaternion.Euler(90, 0, 0), metal);
            Part(root, "RedDot", PrimitiveType.Cube, new Vector3(0, 0.082f, 0.08f), new Vector3(0.026f, 0.028f, 0.055f), Quaternion.identity, poly);
            Save(root, "p90");
        }

        private static void BuildSPAS12(Material metal, Material poly)
        {
            GameObject root = new GameObject("SPAS12");
            Part(root, "Receiver", PrimitiveType.Cube, new Vector3(0, 0.02f, 0.0f), new Vector3(0.042f, 0.065f, 0.26f), Quaternion.identity, metal);
            Part(root, "Barrel", PrimitiveType.Cylinder, new Vector3(0, 0.035f, 0.26f), new Vector3(0.022f, 0.20f, 0.022f), Quaternion.Euler(90, 0, 0), metal);
            Part(root, "MagTube", PrimitiveType.Cylinder, new Vector3(0, 0.008f, 0.24f), new Vector3(0.020f, 0.18f, 0.020f), Quaternion.Euler(90, 0, 0), metal);
            Part(root, "Pump", PrimitiveType.Cube, new Vector3(0, 0.006f, 0.22f), new Vector3(0.046f, 0.042f, 0.14f), Quaternion.identity, poly);
            Part(root, "Grip", PrimitiveType.Cube, new Vector3(0, -0.055f, -0.08f), new Vector3(0.032f, 0.10f, 0.04f), Quaternion.Euler(18, 0, 0), poly);
            Part(root, "FoldStock", PrimitiveType.Cube, new Vector3(0, 0.06f, -0.02f), new Vector3(0.036f, 0.012f, 0.24f), Quaternion.identity, metal);
            Save(root, "spas12");
        }

        private static void BuildUSPS(Material metal, Material poly)
        {
            GameObject root = new GameObject("USP_S");
            Part(root, "Slide", PrimitiveType.Cube, new Vector3(0, 0.025f, 0.02f), new Vector3(0.026f, 0.030f, 0.18f), Quaternion.identity, metal);
            Part(root, "Frame", PrimitiveType.Cube, new Vector3(0, 0.005f, 0.02f), new Vector3(0.024f, 0.018f, 0.16f), Quaternion.identity, poly);
            Part(root, "Silencer", PrimitiveType.Cylinder, new Vector3(0, 0.022f, 0.19f), new Vector3(0.028f, 0.09f, 0.028f), Quaternion.Euler(90, 0, 0), poly);
            Part(root, "Grip", PrimitiveType.Cube, new Vector3(0, -0.045f, -0.045f), new Vector3(0.025f, 0.09f, 0.038f), Quaternion.Euler(15, 0, 0), poly);
            Save(root, "usps");
        }

        private static void BuildKarambit(Material blade, Material poly)
        {
            GameObject root = new GameObject("Karambit");
            Part(root, "Handle", PrimitiveType.Cube, new Vector3(0, 0f, 0f), new Vector3(0.020f, 0.026f, 0.11f), Quaternion.identity, poly);
            Part(root, "Ring", PrimitiveType.Cylinder, new Vector3(0, 0f, -0.068f), new Vector3(0.034f, 0.008f, 0.034f), Quaternion.Euler(0, 0, 90), poly);
            Part(root, "BladeBase", PrimitiveType.Cube, new Vector3(0, -0.015f, 0.08f), new Vector3(0.008f, 0.028f, 0.07f), Quaternion.Euler(22, 0, 0), blade);
            Part(root, "BladeTip", PrimitiveType.Cube, new Vector3(0, -0.045f, 0.13f), new Vector3(0.006f, 0.018f, 0.055f), Quaternion.Euler(48, 0, 0), blade);
            Save(root, "karambit");
        }

        private static void Part(GameObject parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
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

        private static Material MakeMat(string path, Shader shader, Color col, float metallic, float smoothness)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Save(GameObject root, string key)
        {
            string p = $"{ArsenalDir}/{key}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, p);
            Object.DestroyImmediate(root);
            Debug.Log("[Project BOP] Built Arsenal prefab: " + p);
        }
    }
}
