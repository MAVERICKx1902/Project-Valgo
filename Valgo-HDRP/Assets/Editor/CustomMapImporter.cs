using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Valgo.Rendering;
using Debug = UnityEngine.Debug;

namespace Valgo.Editor
{
    /// <summary>
    /// Imports any user-downloaded map (.zip, .rar, .fbx, .glb, .obj, .unitypackage)
    /// into Assets/Maps/Custom/<MapName>/, converts materials to HDRP/Lit,
    /// adds MeshColliders to walkable/wall geometry, and prepares it for Project BOP.
    /// </summary>
    public static class CustomMapImporter
    {
        private const string MapsRoot = "Assets/Maps/Custom";

        [MenuItem("Project BOP/Maps/Import Downloaded Map Archive...")]
        public static void ImportMapFromDialog()
        {
            string file = EditorUtility.OpenFilePanel("Select Downloaded Map (.zip, .rar, .fbx, .glb, .obj, .unitypackage)", "", "zip,rar,fbx,glb,gltf,obj,unitypackage");
            if (string.IsNullOrEmpty(file)) return;
            ImportMapPath(file);
        }

        public static void ImportMapPath(string sourcePath)
        {
            if (!File.Exists(sourcePath))
            {
                Debug.LogError("[Project BOP] Map file not found: " + sourcePath);
                return;
            }

            Directory.CreateDirectory(MapsRoot);
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            string mapName = Path.GetFileNameWithoutExtension(sourcePath);
            string destDir = Path.Combine(MapsRoot, mapName).Replace("\\", "/");
            Directory.CreateDirectory(destDir);

            if (ext == ".unitypackage")
            {
                AssetDatabase.ImportPackage(sourcePath, false);
                AssetDatabase.Refresh();
                Debug.Log("[Project BOP] Imported .unitypackage map: " + mapName);
                return;
            }

            if (ext == ".zip")
            {
                RunProcess("tar.exe", $"-xf \"{sourcePath}\" -C \"{Path.GetFullPath(destDir)}\"");
            }
            else if (ext == ".rar")
            {
                string unrar = @"C:\Program Files\WinRAR\UnRAR.exe";
                if (File.Exists(unrar))
                    RunProcess(unrar, $"x -o+ -y \"{sourcePath}\" \"{Path.GetFullPath(destDir)}\\\"");
            }
            else
            {
                File.Copy(sourcePath, Path.Combine(destDir, Path.GetFileName(sourcePath)), true);
            }

            AssetDatabase.Refresh();
            ConvertMapMaterialsAndColliders(destDir, mapName);
        }

        private static void ConvertMapMaterialsAndColliders(string folder, string mapName)
        {
            Shader hdrpLit = Shader.Find("HDRP/Lit");
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { folder });
            if (modelGuids.Length == 0)
            {
                Debug.LogWarning("[Project BOP] No 3D map models found in " + folder);
                return;
            }

            string modelPath = AssetDatabase.GUIDToAssetPath(modelGuids[0]);
            GameObject mapAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (mapAsset == null) return;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(mapAsset);
            instance.name = "CustomMap_" + mapName;

            foreach (var mr in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.gameObject.isStatic = true;
                if (mr.gameObject.GetComponent<Collider>() == null)
                    mr.gameObject.AddComponent<MeshCollider>();

                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].shader != null && mats[i].shader.name != "HDRP/Lit")
                    {
                        Material converted = new Material(hdrpLit) { name = mats[i].name + "_HDRP" };
                        if (mats[i].HasProperty("_MainTex") && mats[i].mainTexture != null)
                            converted.SetTexture("_BaseColorMap", mats[i].mainTexture);
                        if (mats[i].HasProperty("_Color"))
                            converted.SetColor("_BaseColor", mats[i].color);
                        mats[i] = converted;
                    }
                }
                mr.sharedMaterials = mats;
            }

            string prefabPath = Path.Combine(folder, $"{mapName}_Map.prefab").Replace("\\", "/");
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            Debug.Log("[Project BOP] Custom map prefab ready: " + prefabPath);
        }

        private static void RunProcess(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var proc = Process.Start(psi))
                {
                    proc.WaitForExit(120000);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Project BOP] Map extraction failed: {ex.Message}");
            }
        }
    }
}
