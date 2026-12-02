using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Valgo.Game;
using Valgo.Map;
using Valgo.Player;
using Valgo.Rendering;
using Valgo.UI;
using Valgo.Weapons;

namespace Valgo.Editor
{
    public static class ValgoSceneSetup
    {
        [MenuItem("Project BOP/Setup and Build Dust II Scene")]
        public static void SetupDust2Scene()
        {
            // Ensure Unity 6 HDRP is configured and all HQ Blender/Poly Haven custom models are converted
            HDRPConfigurator.EnsureHDRPConfigured();
            CustomModelImporter.ProcessCustomModelFolders();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Level Builder
            GameObject levelManager = new GameObject("LevelManager");
            var levelBuilder = levelManager.AddComponent<Dust2LevelBuilder>();
            levelBuilder.customCratePrefab = FindCustomPrefab("crate");
            levelBuilder.customContainerPrefab = FindCustomPrefab("container");
            levelBuilder.customBarrierPrefab = FindCustomPrefab("barrier");
            levelBuilder.customBarrelPrefab = FindCustomPrefab("barrel");
            levelBuilder.customDummyPrefab = FindCustomPrefab("operatorbot") ?? FindCustomPrefab("dummy");
            levelBuilder.customDoorPrefab = FindCustomPrefab("doubledoor");
            levelBuilder.customAmmoBoxPrefab = FindCustomPrefab("ammobox");

            // 2. Player
            GameObject player = new GameObject("TacticalPlayer");
            player.transform.position = new Vector3(0f, 2.5f, 44f);
            player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.85f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0f, 0.925f, 0f);

            var tpc = player.AddComponent<TacticalPlayerController>();

            // Camera Holder + MainCamera Tag + HDRP Camera Data
            GameObject camHolder = new GameObject("CameraHolder");
            camHolder.tag = "MainCamera";
            camHolder.transform.SetParent(player.transform);
            camHolder.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            camHolder.transform.localRotation = Quaternion.identity;

            Camera cam = camHolder.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 350f;
            camHolder.AddComponent<AudioListener>();

            var hdCam = camHolder.AddComponent<HDAdditionalCameraData>();
            hdCam.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            hdCam.allowDynamicResolution = true;
            hdCam.allowDeepLearningSuperSampling = true;

            var gfxCtrl = camHolder.AddComponent<GraphicsSettingsController>();
            gfxCtrl.targetCamera = cam;

            tpc.playerCamera = cam;
            tpc.cameraHolder = camHolder.transform;

            // Viewmodel Root
            GameObject vmRoot = new GameObject("ViewmodelRoot");
            vmRoot.transform.SetParent(camHolder.transform);
            vmRoot.transform.localPosition = new Vector3(0.21f, -0.20f, 0.40f);
            vmRoot.transform.localRotation = Quaternion.identity;

            // HDRP Muzzle Flash Light
            GameObject muzzleLightGo = new GameObject("MuzzleFlashLight");
            muzzleLightGo.transform.SetParent(vmRoot.transform);
            muzzleLightGo.transform.localPosition = new Vector3(0f, 0.05f, 0.65f);
            Light muzzleLight = muzzleLightGo.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(1.0f, 0.80f, 0.40f);
            muzzleLight.range = 10.0f;
            muzzleLight.lightUnit = LightUnit.Lumen;
            muzzleLight.intensity = 1800f;
            muzzleLight.enabled = false;

            muzzleLightGo.AddComponent<HDAdditionalLightData>();

            // Weapons
            var weaponCtrl = player.AddComponent<WeaponController>();
            weaponCtrl.viewmodelRoot = vmRoot.transform;
            weaponCtrl.mainCamera = cam;
            weaponCtrl.muzzleFlashLight = muzzleLight;
            weaponCtrl.weaponMeshHolders = new Transform[10];
            weaponCtrl.weaponMuzzlePoints = new Transform[10];

            Shader hdrpLit = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");

            Material matAK47 = new Material(hdrpLit) { name = "AK47_HDRP" };
            if (matAK47.HasProperty("_BaseColor")) matAK47.SetColor("_BaseColor", new Color(0.19f, 0.16f, 0.14f));
            if (matAK47.HasProperty("_Metallic")) matAK47.SetFloat("_Metallic", 0.72f);
            if (matAK47.HasProperty("_Smoothness")) matAK47.SetFloat("_Smoothness", 0.52f);

            Material matGunMetal = new Material(hdrpLit) { name = "GunMetal_HDRP" };
            if (matGunMetal.HasProperty("_BaseColor")) matGunMetal.SetColor("_BaseColor", new Color(0.18f, 0.19f, 0.21f));
            if (matGunMetal.HasProperty("_Metallic")) matGunMetal.SetFloat("_Metallic", 0.88f);
            if (matGunMetal.HasProperty("_Smoothness")) matGunMetal.SetFloat("_Smoothness", 0.70f);

            Material matSniperGreen = new Material(hdrpLit) { name = "AWPOliveGreen_HDRP" };
            if (matSniperGreen.HasProperty("_BaseColor")) matSniperGreen.SetColor("_BaseColor", new Color(0.22f, 0.30f, 0.20f));
            if (matSniperGreen.HasProperty("_Metallic")) matSniperGreen.SetFloat("_Metallic", 0.15f);
            if (matSniperGreen.HasProperty("_Smoothness")) matSniperGreen.SetFloat("_Smoothness", 0.50f);

            Material matSilverSteel = new Material(hdrpLit) { name = "BrushedSteel_HDRP" };
            if (matSilverSteel.HasProperty("_BaseColor")) matSilverSteel.SetColor("_BaseColor", new Color(0.75f, 0.76f, 0.78f));
            if (matSilverSteel.HasProperty("_Metallic")) matSilverSteel.SetFloat("_Metallic", 0.95f);
            if (matSilverSteel.HasProperty("_Smoothness")) matSilverSteel.SetFloat("_Smoothness", 0.84f);

            string[] weaponKeys = new string[] { "ak47", "m4a4", "awp", "deagle", "knife", "mp5", "p90", "spas12", "usps", "karambit" };

            // High-detail Blender-modeled tactical gloved FPS hands (falls back to AdaptiveFPSHands if missing)
            var adaptiveHands = vmRoot.AddComponent<AdaptiveFPSHands>();
            GameObject rHandPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Custom/FPSHands/FPSHand_Right/FPSHand_Right.prefab");
            GameObject lHandPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Custom/FPSHands/FPSHand_Left/FPSHand_Left.prefab");
            if (rHandPrefab != null)
            {
                GameObject rh = (GameObject)PrefabUtility.InstantiatePrefab(rHandPrefab, vmRoot.transform);
                rh.name = "RightHand_Rig";
                StripColliders(rh);
                adaptiveHands.rightArmRoot = rh.transform;
            }
            if (lHandPrefab != null)
            {
                GameObject lh = (GameObject)PrefabUtility.InstantiatePrefab(lHandPrefab, vmRoot.transform);
                lh.name = "LeftHand_Rig";
                StripColliders(lh);
                adaptiveHands.leftArmRoot = lh.transform;
            }
            adaptiveHands.EnsureBuilt();
            weaponCtrl.adaptiveHands = adaptiveHands;

            for (int i = 0; i < weaponKeys.Length; i++)
            {
                GameObject holder = new GameObject("WeaponMesh_" + weaponKeys[i]);
                holder.transform.SetParent(vmRoot.transform);
                holder.transform.localPosition = Vector3.zero;
                holder.transform.localRotation = Quaternion.identity;

                string hqPath = $"Assets/Models/Custom/WeaponsHQ/{weaponKeys[i]}/{weaponKeys[i]}.prefab";
                GameObject hqPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hqPath);
                GameObject customPrefab = hqPrefab != null ? hqPrefab : FindCustomPrefab(weaponKeys[i]);
                GameObject defaultPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/Weapons/{weaponKeys[i]}.obj");
                GameObject prefabToUse = customPrefab != null ? customPrefab : defaultPrefab;

                Material chosenMat = matGunMetal;
                if (i == 0) chosenMat = matAK47;
                else if (i == 2) chosenMat = matSniperGreen;
                else if (i == 3 || i == 4) chosenMat = matSilverSteel;

                if (prefabToUse != null)
                {
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabToUse, holder.transform);
                    instance.transform.localPosition = Vector3.zero;
                    instance.transform.localScale = Vector3.one;
                    StripColliders(instance);

                    if (customPrefab == null)
                    {
                        instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        instance.transform.localPosition = new Vector3(0f, 0f, 0.08f);
                        foreach (var rend in instance.GetComponentsInChildren<Renderer>())
                            rend.sharedMaterial = chosenMat;
                    }
                    else
                    {
                        if (hqPrefab != null)
                        {
                            // HQ Blender weapons are authored in exact meters (+Z forward, grip centered)
                            instance.transform.localPosition = new Vector3(0f, 0f, 0.04f);
                            instance.transform.localRotation = Quaternion.identity;
                            if (weaponKeys[i] == "knife" || weaponKeys[i] == "karambit")
                            {
                                instance.transform.localPosition = new Vector3(0.01f, -0.01f, 0.06f);
                                instance.transform.localRotation = Quaternion.Euler(-12f, -24f, 10f);
                            }
                        }
                        else
                        {
                            float targetLen = weaponKeys[i] == "knife" ? 0.28f : 0.78f;
                            NormalizeCustomWeaponTransform(holder.transform, instance, weaponKeys[i], targetLen);
                        }

                        // Hide embedded FBX hands so AdaptiveFPSHands handles all weapons cleanly
                        foreach (var rend in instance.GetComponentsInChildren<Renderer>(true))
                        {
                            if (IsHandOrGloveRenderer(rend))
                                rend.enabled = false;
                        }
                    }
                }
                else
                {
                    GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.transform.SetParent(holder.transform);
                    cube.transform.localPosition = new Vector3(0f, 0f, 0.3f);
                    cube.transform.localScale = new Vector3(0.06f, 0.10f, 0.45f);
                    cube.GetComponent<Renderer>().sharedMaterial = chosenMat;
                }

                // Create exact per-weapon MuzzlePoint at front tip (+Z) of the weapon bounds
                Bounds finalBounds = CalculateLocalBounds(holder.transform, holder);
                GameObject muzzlePt = new GameObject("MuzzlePoint_" + weaponKeys[i]);
                muzzlePt.transform.SetParent(holder.transform);
                muzzlePt.transform.localPosition = new Vector3(finalBounds.center.x, finalBounds.center.y + finalBounds.extents.y * 0.25f, finalBounds.max.z + 0.03f);
                weaponCtrl.weaponMuzzlePoints[i] = muzzlePt.transform;
                Debug.Log($"[Project BOP] Weapon '{weaponKeys[i]}' MuzzlePoint local={muzzlePt.transform.localPosition}, bounds={finalBounds.size}");

                weaponCtrl.weaponMeshHolders[i] = holder.transform;
                holder.SetActive(i == 0);
            }

            // 3. Game & UI System
            GameObject gameMgrGo = new GameObject("RoundManager");
            gameMgrGo.AddComponent<RoundManager>();

            GameObject uiGo = new GameObject("UIManager");
            var hud = uiGo.AddComponent<EsportsHUD>();
            hud.player = tpc;
            hud.weapon = weaponCtrl;
            hud.graphicsController = gfxCtrl;

            var canvasHud = uiGo.AddComponent<BOPCanvasHUD>();
            canvasHud.player = tpc;
            canvasHud.weapon = weaponCtrl;

            uiGo.AddComponent<TacticalMenuManager>();
            uiGo.AddComponent<PingWheelSystem>();
            var buyMenu = uiGo.AddComponent<RadialBuyMenu>();
            buyMenu.weaponController = weaponCtrl;
            buyMenu.playerController = tpc;

            // Save Scene
            Directory.CreateDirectory("Assets/Scenes");
            string scenePath = "Assets/Scenes/de_dust2.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log("[Project BOP] Dust II HDRP Scene saved to: " + scenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        }

        [MenuItem("Project BOP/Build Standalone (ProjectBOP.exe)")]
        public static void BuildStandalone()
        {
            SetupDust2Scene();

            string buildDir = "D:/Project Valgo/Valgo-HDRP/Builds";
            Directory.CreateDirectory(buildDir);
            string exePath = Path.Combine(buildDir, "ProjectBOP.exe");

            BuildPlayerOptions buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/de_dust2.unity" },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(buildOptions);
            Debug.Log("[Project BOP] Standalone Build Result: " + report.summary.result);
        }

        private static Transform FindChildRecursive(Transform root, string nameContains)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Equals(nameContains, System.StringComparison.OrdinalIgnoreCase))
                    return child;
            }
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.ToLowerInvariant().Contains(nameContains.ToLowerInvariant()))
                    return child;
            }
            return null;
        }

        private static void NormalizeCustomWeaponTransform(Transform root, GameObject instance, string label, float targetLength = 0.78f)
        {
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            Bounds b = CalculateLocalBounds(root, instance);
            Debug.Log($"[Project BOP] Custom model '{label}' raw bounds: center={b.center}, size={b.size}");

            if (b.size.x > b.size.z * 1.25f)
            {
                instance.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                b = CalculateLocalBounds(root, instance);
            }

            float maxExtent = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxExtent > targetLength * 1.5f || maxExtent < targetLength * 0.4f)
            {
                float s = targetLength / Mathf.Max(0.001f, maxExtent);
                instance.transform.localScale = Vector3.one * s;
                b = CalculateLocalBounds(root, instance);
            }

            instance.transform.localPosition = new Vector3(-b.center.x, -b.center.y, -b.center.z + (targetLength * 0.16f));
        }

        private static bool IsHandOrGloveRenderer(Renderer rend)
        {
            string goName = rend.gameObject.name.ToLowerInvariant();
            if (goName.Contains("hand") || goName.Contains("glove") || goName.Contains("arm") || goName.Contains("sleeve"))
                return true;

            foreach (var m in rend.sharedMaterials)
            {
                if (m == null) continue;
                string mName = m.name.ToLowerInvariant();
                if (mName.Contains("hand") || mName.Contains("glove") || mName.Contains("arm") || mName.Contains("sleeve"))
                    return true;
            }
            return false;
        }

        private static Bounds CalculateLocalBounds(Transform root, GameObject target)
        {
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one * 0.2f);

            Bounds b = new Bounds();
            bool initialized = false;
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                Vector3 localCenter = root.InverseTransformPoint(r.bounds.center);
                Vector3 localSize = r.bounds.size;
                Bounds rb = new Bounds(localCenter, localSize);
                if (!initialized) { b = rb; initialized = true; }
                else b.Encapsulate(rb);
            }
            return b;
        }

        private static void StripColliders(GameObject go)
        {
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
        }

        private static GameObject FindCustomPrefab(string keyword)
        {
            string customDir = "Assets/Models/Custom";
            if (!Directory.Exists(customDir)) return null;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { customDir });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Contains(keyword.ToLowerInvariant()))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }
    }
}
