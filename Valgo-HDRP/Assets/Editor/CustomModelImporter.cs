using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Valgo.Editor
{
    /// <summary>
    /// Extracts .zip and .rar 3D model archives from D:\Project Valgo\custom_models\,
    /// builds shared HDRP PBR materials (Albedo + Normal + MaskMap),
    /// and generates multi-material HDRP prefabs for all Custom models.
    /// </summary>
    public static class CustomModelImporter
    {
        private const string ExternalArchivesDir = @"D:\Project Valgo\custom_models";
        private const string UnityCustomModelsDir = "Assets/Models/Custom";
        private const string SharedMatDir = "Assets/Models/Custom/Materials";
        private const string SharedTexDir = "Assets/Models/Custom/Materials/Textures";

        [MenuItem("Project BOP/Custom Models/Extract & Import Archives (.zip .rar)")]
        public static void ExtractAndImportAll()
        {
            Directory.CreateDirectory(UnityCustomModelsDir);

            if (Directory.Exists(ExternalArchivesDir))
            {
                foreach (string file in Directory.GetFiles(ExternalArchivesDir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".zip" && ext != ".rar") continue;

                    string modelName = Path.GetFileNameWithoutExtension(file);
                    string destDir = Path.Combine(UnityCustomModelsDir, modelName);
                    Directory.CreateDirectory(destDir);

                    bool ok = ext == ".zip" ? ExtractZip(file, destDir) : ExtractRar(file, destDir);
                    Debug.Log($"[Project BOP] Archive '{Path.GetFileName(file)}' extraction: {(ok ? "OK" : "FAILED")}");
                }
            }

            AssetDatabase.Refresh();
            ProcessCustomModelFolders();
        }

        [MenuItem("Project BOP/Custom Models/Convert Existing Custom Folders to HDRP")]
        public static void ProcessCustomModelFolders()
        {
            if (!Directory.Exists(UnityCustomModelsDir)) return;

            EnsureSharedPBRMaterials();

            foreach (string folder in Directory.GetDirectories(UnityCustomModelsDir))
            {
                string folderName = Path.GetFileName(folder);
                if (folderName.Equals("Materials", StringComparison.OrdinalIgnoreCase) ||
                    folderName.Equals("Deagle", StringComparison.OrdinalIgnoreCase) ||
                    folderName.Equals("Arsenal", StringComparison.OrdinalIgnoreCase) ||
                    folderName.Equals("Knife", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (folderName.Equals("WeaponsHQ", StringComparison.OrdinalIgnoreCase) ||
                    folderName.Equals("FPSHands", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (string sub in Directory.GetDirectories(folder))
                    {
                        ProcessSingleFolder(sub.Replace("\\", "/"), Path.GetFileName(sub));
                    }
                }
                else
                {
                    ProcessSingleFolder(folder.Replace("\\", "/"), folderName);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ProcessSingleFolder(string folder, string modelName)
        {
            ConfigureTexturesInFolder(folder);
            Material defaultMat = BuildHDRPMaterialForFolder(folder, modelName);
            CreateExactPrefabForFolder(folder, modelName, defaultMat);
        }

        private static readonly Dictionary<string, Material> sharedMatCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        private static void EnsureSharedPBRMaterials()
        {
            sharedMatCache.Clear();
            Directory.CreateDirectory(SharedMatDir);
            Shader hdrpLit = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");

            string[] names =
            {
                "BluedSteel", "StainlessSteel", "DarkGunMetal", "PolymerStippled",
                "TanPolymer", "OlivePolymer", "LaminateWood", "TitaniumBlade",
                "OpticGlass", "TacticalFabric", "LeatherGlove", "SkinTone",
                "ArmorPlate", "VisorGlow", "CorrugatedOlive", "CorrugatedDoor"
            };

            foreach (string key in names)
            {
                string matPath = $"{SharedMatDir}/Mat_{key}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(hdrpLit) { name = $"Mat_{key}" };
                    AssetDatabase.CreateAsset(mat, matPath);
                }

                Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SharedTexDir}/{key}_Albedo.png");
                Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SharedTexDir}/{key}_Normal.png");
                Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SharedTexDir}/{key}_MaskMap.png");

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (albedo != null && mat.HasProperty("_BaseColorMap")) mat.SetTexture("_BaseColorMap", albedo);
                if (normal != null && mat.HasProperty("_NormalMap"))
                {
                    mat.SetTexture("_NormalMap", normal);
                    mat.SetFloat("_NormalScale", 1.0f);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
                }
                if (mask != null && mat.HasProperty("_MaskMap"))
                {
                    mat.SetTexture("_MaskMap", mask);
                    mat.EnableKeyword("_MASKMAP");
                    // HDRP multiplies _Metallic and _SmoothnessRemapMax by MaskMap channels when _MASKMAP is enabled
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                    if (mat.HasProperty("_SmoothnessRemapMin")) mat.SetFloat("_SmoothnessRemapMin", 0.0f);
                    if (mat.HasProperty("_SmoothnessRemapMax")) mat.SetFloat("_SmoothnessRemapMax", 1.0f);
                }

                if (key == "VisorGlow" && mat.HasProperty("_EmissiveColor"))
                {
                    mat.SetColor("_EmissiveColor", new Color(0.12f, 0.78f, 0.98f) * 3.8f);
                    mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                }

                EditorUtility.SetDirty(mat);
                sharedMatCache[$"Mat_{key}"] = mat;
                sharedMatCache[key] = mat;
            }
        }

        private static bool ExtractZip(string zipPath, string destDir)
        {
            string fullDest = Path.GetFullPath(destDir);
            return RunProcess("tar.exe", $"-xf \"{zipPath}\" -C \"{fullDest}\"");
        }

        private static bool ExtractRar(string rarPath, string destDir)
        {
            string fullDest = Path.GetFullPath(destDir);
            string unrar = @"C:\Program Files\WinRAR\UnRAR.exe";
            if (File.Exists(unrar))
                return RunProcess(unrar, $"x -o+ -y \"{rarPath}\" \"{fullDest}\\\"");

            string sevenZip = @"C:\Program Files\7-Zip\7z.exe";
            if (File.Exists(sevenZip))
                return RunProcess(sevenZip, $"x -y \"{rarPath}\" -o\"{fullDest}\"");

            Debug.LogError("[Project BOP] Neither UnRAR.exe nor 7z.exe found to extract .rar archive.");
            return false;
        }

        private static bool RunProcess(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                };
                using (var proc = Process.Start(psi))
                {
                    proc.WaitForExit(60000);
                    return proc.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Project BOP] Process '{exe}' failed: {ex.Message}");
                return false;
            }
        }

        private static void ConfigureTexturesInFolder(string folder)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (lower.EndsWith("_maskmap")) continue;

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool changed = false;
                if (lower.Contains("normal") || lower.Contains("nrm") || lower.Contains("bump") || lower.EndsWith("_n"))
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        changed = true;
                    }
                }
                else if (lower.Contains("metallic") || lower.Contains("rough") || lower.Contains("ao") || lower.Contains("occlusion"))
                {
                    if (importer.sRGBTexture || !importer.isReadable)
                    {
                        importer.sRGBTexture = false;
                        importer.isReadable = true;
                        changed = true;
                    }
                }

                if (changed) importer.SaveAndReimport();
            }
        }

        private static Material BuildHDRPMaterialForFolder(string folder, string modelName)
        {
            Shader hdrpLit = Shader.Find("HDRP/Lit");
            string matPath = Path.Combine(folder, $"{modelName}_HDRP.mat").Replace("\\", "/");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(hdrpLit) { name = $"{modelName}_HDRP" };
                AssetDatabase.CreateAsset(mat, matPath);
            }

            Texture2D albedo = FindTex(folder, "albedo", "basecolor", "diffuse", "color") ?? FindFallbackAlbedo(folder);
            Texture2D normal = FindTex(folder, "normal", "nrm", "bump", "nor_gl");
            Texture2D existingMask = FindExistingMaskMap(folder);
            Texture2D metallic = FindTex(folder, "metallic", "metal");
            Texture2D roughness = FindTex(folder, "rough", "roughness");
            Texture2D ao = FindTex(folder, "ao", "occlusion");

            if (albedo != null && mat.HasProperty("_BaseColorMap")) mat.SetTexture("_BaseColorMap", albedo);
            if (normal != null && mat.HasProperty("_NormalMap"))
            {
                mat.SetTexture("_NormalMap", normal);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
            }

            if (existingMask != null && mat.HasProperty("_MaskMap"))
            {
                mat.SetTexture("_MaskMap", existingMask);
                mat.EnableKeyword("_MASKMAP");
            }
            else if (metallic != null || roughness != null || ao != null)
            {
                Texture2D maskMap = PackAndSaveMaskMap(folder, modelName, metallic, ao, roughness);
                if (maskMap != null && mat.HasProperty("_MaskMap"))
                {
                    mat.SetTexture("_MaskMap", maskMap);
                    mat.EnableKeyword("_MASKMAP");
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D FindExistingMaskMap(string folder)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).ToLowerInvariant().EndsWith("_maskmap"))
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        private static Texture2D FindFallbackAlbedo(string folder)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (lower.EndsWith("_maskmap") || lower.Contains("normal") || lower.Contains("nrm") || lower.Contains("bump") || lower.Contains("rough") || lower.Contains("metal") || lower.Contains("ao") || lower.Contains("spec") || lower.Contains("gloss"))
                    continue;
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        private static Texture2D FindTex(string folder, params string[] keywords)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (lower.EndsWith("_maskmap")) continue;
                foreach (string kw in keywords)
                {
                    if (lower.Contains(kw))
                        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
            }
            return null;
        }

        private static Texture2D PackAndSaveMaskMap(string folder, string modelName, Texture2D metallic, Texture2D ao, Texture2D roughness)
        {
            Texture2D refTex = metallic ?? roughness ?? ao;
            int w = refTex.width;
            int h = refTex.height;

            Texture2D packed = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            Color[] pixels = new Color[w * h];

            Color[] mPix = metallic != null ? metallic.GetPixels() : null;
            Color[] aPix = ao != null ? ao.GetPixels() : null;
            Color[] rPix = roughness != null ? roughness.GetPixels() : null;

            for (int i = 0; i < pixels.Length; i++)
            {
                float m = (mPix != null && i < mPix.Length) ? mPix[i].r : 0f;
                float a = (aPix != null && i < aPix.Length) ? aPix[i].r : 1f;
                float r = (rPix != null && i < rPix.Length) ? rPix[i].r : 0.5f;
                pixels[i] = new Color(m, a, 0.5f, 1.0f - r);
            }

            packed.SetPixels(pixels);
            packed.Apply();

            string maskPath = Path.Combine(folder, $"{modelName}_MaskMap.png").Replace("\\", "/");
            File.WriteAllBytes(maskPath, packed.EncodeToPNG());
            AssetDatabase.ImportAsset(maskPath);

            var imp = AssetImporter.GetAtPath(maskPath) as TextureImporter;
            if (imp != null)
            {
                imp.sRGBTexture = false;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
        }

        private static void CreateExactPrefabForFolder(string folder, string modelName, Material defaultMat)
        {
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { folder });
            if (modelGuids.Length == 0) return;

            string modelPath = AssetDatabase.GUIDToAssetPath(modelGuids[0]);
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset == null) return;

            Shader hdrpLit = Shader.Find("HDRP/Lit");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            foreach (var rend in instance.GetComponentsInChildren<Renderer>(true))
            {
                var mats = rend.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string rawMatName = mats[i] != null ? mats[i].name : string.Empty;
                    Material sharedHit = ResolveSharedMaterial(rawMatName);
                    if (sharedHit != null)
                    {
                        mats[i] = sharedHit;
                        continue;
                    }

                    string matKey = (!string.IsNullOrEmpty(rawMatName) ? rawMatName : rend.gameObject.name).ToLowerInvariant();
                    Material matched = BuildMatchedMaterial(folder, matKey, hdrpLit) ?? defaultMat;
                    mats[i] = matched;
                }
                rend.sharedMaterials = mats;
            }

            string assetStem = Path.GetFileNameWithoutExtension(modelPath);
            string outName = modelName.Equals("Characters", StringComparison.OrdinalIgnoreCase) ? assetStem : modelName;
            string prefabPath = Path.Combine(folder, $"{outName}.prefab").Replace("\\", "/");
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            Debug.Log("[Project BOP] Created exact HDRP prefab: " + prefabPath);
        }

        private static Material ResolveSharedMaterial(string rawMatName)
        {
            if (string.IsNullOrEmpty(rawMatName)) return null;
            if (sharedMatCache.TryGetValue(rawMatName, out Material exact)) return exact;
            foreach (var kv in sharedMatCache)
            {
                if (rawMatName.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kv.Value;
            }
            return null;
        }

        private static Material BuildMatchedMaterial(string folder, string key, Shader hdrpLit)
        {
            string prefix = null;
            if (key.Contains("glove")) prefix = "glove";
            else if (key.Contains("hand") || key.Contains("arm") || key.Contains("skin")) prefix = "hand";
            else if (key.Contains("bullet") || key.Contains("ammo") || key.Contains("mag")) prefix = "bullet";
            else if (key.Contains("m4") || key.Contains("gun") || key.Contains("rifle")) prefix = "m4";
            if (prefix == null) return null;

            string matPath = Path.Combine(folder, $"{prefix}_HDRP.mat").Replace("\\", "/");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(hdrpLit) { name = $"{prefix}_HDRP" };
                AssetDatabase.CreateAsset(mat, matPath);
            }

            Texture2D albedo = FindTex(folder, prefix + "_d");
            Texture2D normal = FindTex(folder, prefix + "_n");
            Texture2D mask = FindTex(folder, prefix + "_maskmap");
            if (albedo != null && mat.HasProperty("_BaseColorMap")) mat.SetTexture("_BaseColorMap", albedo);
            if (normal != null && mat.HasProperty("_NormalMap"))
            {
                mat.SetTexture("_NormalMap", normal);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
            }
            if (mask != null && mat.HasProperty("_MaskMap"))
            {
                mat.SetTexture("_MaskMap", mask);
                mat.EnableKeyword("_MASKMAP");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", prefix == "m4" || prefix == "bullet" ? 0.85f : 0.08f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", prefix == "m4" || prefix == "bullet" ? 0.60f : 0.35f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
