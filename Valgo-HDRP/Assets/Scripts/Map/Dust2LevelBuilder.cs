using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEngine.Rendering.HighDefinition;
using Valgo.AI;
using Valgo.Rendering;

namespace Valgo.Map
{
    public class Dust2LevelBuilder : MonoBehaviour
    {
        [Header("Materials / Shaders")]
        public Material baseSandstoneMaterial;
        public bool buildOnStart = true;
        [Range(128, 1024)]
        public int proceduralTextureSize = 256;

        [Header("Optional Exact Custom Prefabs (Auto-Bound by Importer)")]
        public GameObject customCratePrefab;
        public GameObject customContainerPrefab;
        public GameObject customBarrierPrefab;
        public GameObject customBarrelPrefab;
        public GameObject customDummyPrefab;
        public GameObject customDoorPrefab;
        public GameObject customAmmoBoxPrefab;

        private Material matSandstoneWall;
        private Material matSandstoneTrim;
        private Material matRoadFloor;
        private Material matPavementFloor;
        private Material matWoodCrate;
        private Material matMetalDoor;
        private Material matTunnelStone;
        private Material matMilitaryContainer;
        private Material matAwningRed;
        private Material matAwningOchre;
        private Material matEmissiveWarm;

        private void Start()
        {
            if (buildOnStart)
            {
                GenerateHDRPMaterials();
                GameObject root = BuildDust2Level();

                // Combine static world geometry to minimize draw calls on PC
                StaticBatchingUtility.Combine(root);

                var atmosphere = gameObject.GetComponent<ValgoAtmosphereController>();
                if (atmosphere == null) atmosphere = gameObject.AddComponent<ValgoAtmosphereController>();
                atmosphere.InitializeAtmosphere(root.transform);

                // Bake runtime NavMeshSurface BEFORE spawning bots so NavMeshAgents bind cleanly
                var navSurface = root.AddComponent<NavMeshSurface>();
                navSurface.collectObjects = CollectObjects.Children;
                navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                navSurface.BuildNavMesh();

                SpawnAllBots(root);
            }
        }

        private void GenerateHDRPMaterials()
        {
            Shader hdrpLit = Shader.Find("HDRP/Lit");
            if (hdrpLit == null) hdrpLit = Shader.Find("Standard");

            matSandstoneWall = CreateHDRPMaterial(hdrpLit, "Sandstone_Brick", new Color(0.78f, 0.67f, 0.51f), 0.02f, 0.28f, 2.0f, 2.4f, "Sandstone");
            matSandstoneTrim = CreateHDRPMaterial(hdrpLit, "Sandstone_Trim", new Color(0.86f, 0.75f, 0.59f), 0.04f, 0.38f, 1.0f, 1.4f, "Sandstone");
            matRoadFloor = CreateHDRPMaterial(hdrpLit, "Desert_Road", new Color(0.54f, 0.49f, 0.43f), 0.05f, 0.25f, 8.0f, 2.2f, "Road");
            matPavementFloor = CreateHDRPMaterial(hdrpLit, "Pavement_Tile", new Color(0.68f, 0.62f, 0.54f), 0.04f, 0.36f, 4.0f, 1.6f);
            matWoodCrate = CreateHDRPMaterial(hdrpLit, "Wood_Crate", new Color(0.48f, 0.35f, 0.21f), 0.08f, 0.35f, 1.0f, 2.2f);
            matMetalDoor = CreateHDRPMaterial(hdrpLit, "Metal_Door", new Color(0.24f, 0.27f, 0.30f), 0.85f, 0.58f, 1.0f, 2.6f);
            matTunnelStone = CreateHDRPMaterial(hdrpLit, "Tunnel_Stone", new Color(0.34f, 0.32f, 0.31f), 0.05f, 0.28f, 3.0f, 2.6f, "TunnelStone");
            matMilitaryContainer = CreateHDRPMaterial(hdrpLit, "Military_Container", new Color(0.20f, 0.31f, 0.22f), 0.65f, 0.48f, 2.0f, 3.0f);
            matAwningRed = CreateHDRPMaterial(hdrpLit, "Awning_Red", new Color(0.68f, 0.21f, 0.17f), 0.0f, 0.22f, 1.0f, 1.0f);
            matAwningOchre = CreateHDRPMaterial(hdrpLit, "Awning_Ochre", new Color(0.82f, 0.61f, 0.21f), 0.0f, 0.22f, 1.0f, 1.0f);

            matEmissiveWarm = new Material(hdrpLit) { name = "Emissive_TunnelBulb" };
            if (matEmissiveWarm.HasProperty("_BaseColor")) matEmissiveWarm.SetColor("_BaseColor", new Color(1.0f, 0.85f, 0.60f));
            if (matEmissiveWarm.HasProperty("_EmissiveColor"))
            {
                matEmissiveWarm.SetColor("_EmissiveColor", new Color(1.0f, 0.72f, 0.35f) * 18f);
                matEmissiveWarm.EnableKeyword("_EMISSIVE_COLOR_MAP");
            }
        }

        private Material CreateHDRPMaterial(Shader shader, string typeName, Color albedo, float metallic, float smoothness, float tiling, float normalStrength, string polyHavenFolder = null)
        {
            Material mat = new Material(shader) { name = typeName };

            Texture2D albedoTex = null, normalTex = null, maskTex = null;
            if (!string.IsNullOrEmpty(polyHavenFolder))
            {
                albedoTex = Resources.Load<Texture2D>($"Textures/Environment/{polyHavenFolder}/{polyHavenFolder}_Albedo");
                normalTex = Resources.Load<Texture2D>($"Textures/Environment/{polyHavenFolder}/{polyHavenFolder}_Normal");
                maskTex = Resources.Load<Texture2D>($"Textures/Environment/{polyHavenFolder}/{polyHavenFolder}_MaskMap");
            }

            if (albedoTex == null || normalTex == null || maskTex == null)
            {
                int size = proceduralTextureSize;
                float[,] heightMap = BuildHeightMap(typeName, size);
                albedoTex = albedoTex ?? GenerateAlbedoMap(typeName, albedo, heightMap, size);
                normalTex = normalTex ?? GenerateNormalMap(heightMap, normalStrength, size);
                maskTex = maskTex ?? GenerateHDRPMaskMap(heightMap, metallic, smoothness, size);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_BaseColorMap"))
            {
                mat.SetTexture("_BaseColorMap", albedoTex);
                mat.SetTextureScale("_BaseColorMap", new Vector2(tiling, tiling));
            }
            if (mat.HasProperty("_NormalMap"))
            {
                mat.SetTexture("_NormalMap", normalTex);
                mat.SetTextureScale("_NormalMap", new Vector2(tiling, tiling));
                mat.SetFloat("_NormalScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
            }
            if (mat.HasProperty("_MaskMap"))
            {
                mat.SetTexture("_MaskMap", maskTex);
                mat.SetTextureScale("_MaskMap", new Vector2(tiling, tiling));
                mat.EnableKeyword("_MASKMAP");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_SmoothnessRemapMin")) mat.SetFloat("_SmoothnessRemapMin", Mathf.Clamp01(smoothness * 0.4f));
            if (mat.HasProperty("_SmoothnessRemapMax")) mat.SetFloat("_SmoothnessRemapMax", Mathf.Clamp01(smoothness * 1.15f));

            return mat;
        }

        private float[,] BuildHeightMap(string type, int size)
        {
            float[,] hMap = new float[size, size];
            float scale = 128f / size;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fx = x * scale;
                    float fy = y * scale;
                    // Multi-octave FBM
                    float fbm = Mathf.PerlinNoise(fx * 0.12f, fy * 0.12f) * 0.55f
                              + Mathf.PerlinNoise(fx * 0.35f + 13.7f, fy * 0.35f + 7.1f) * 0.30f
                              + Mathf.PerlinNoise(fx * 0.90f + 41.2f, fy * 0.90f + 19.4f) * 0.15f;

                    float h = fbm * 0.5f;

                    if (type.Contains("Brick") || type.Contains("Wall") || type.Contains("Stone"))
                    {
                        int row = Mathf.FloorToInt(fy) / 24;
                        int offset = (row % 2 == 0) ? 0 : 24;
                        bool mortarH = (Mathf.FloorToInt(fy) % 24 <= 2);
                        bool mortarV = ((Mathf.FloorToInt(fx) + offset) % 48 <= 2);
                        if (mortarH || mortarV) h = 0.05f;
                        else h = 0.55f + fbm * 0.45f;
                    }
                    else if (type.Contains("Container"))
                    {
                        float rib = Mathf.Sin(fx * 0.45f);
                        h = (rib > 0f) ? 0.85f : 0.20f;
                        h += fbm * 0.12f;
                    }
                    else if (type.Contains("Crate"))
                    {
                        bool seam = (Mathf.FloorToInt(fy) % 24 <= 2) || (Mathf.FloorToInt(fx) % 24 <= 2);
                        h = seam ? 0.1f : (0.55f + Mathf.PerlinNoise(fx * 0.08f, fy * 0.8f) * 0.35f);
                    }
                    else if (type.Contains("Tile"))
                    {
                        bool grout = (Mathf.FloorToInt(fy) % 32 <= 1) || (Mathf.FloorToInt(fx) % 32 <= 1);
                        h = grout ? 0.12f : (0.6f + fbm * 0.3f);
                    }

                    hMap[x, y] = Mathf.Clamp01(h);
                }
            }
            return hMap;
        }

        private Texture2D GenerateAlbedoMap(string type, Color baseCol, float[,] heightMap, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float h = heightMap[x, y];
                    float grain = (h - 0.5f) * 0.22f;
                    Color c = new Color(
                        Mathf.Clamp01(baseCol.r + grain),
                        Mathf.Clamp01(baseCol.g + grain * 0.9f),
                        Mathf.Clamp01(baseCol.b + grain * 0.8f),
                        1f
                    );

                    // Darken mortar / seams / crevices
                    if (h < 0.15f) c *= 0.62f;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.Apply(true);
            return tex;
        }

        private Texture2D GenerateNormalMap(float[,] heightMap, float strength, int size)
        {
            Texture2D normalMap = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int xL = (x - 1 + size) % size;
                    int xR = (x + 1) % size;
                    int yD = (y - 1 + size) % size;
                    int yU = (y + 1) % size;

                    float dX = (heightMap[xR, y] - heightMap[xL, y]) * strength;
                    float dY = (heightMap[x, yU] - heightMap[x, yD]) * strength;

                    Vector3 n = new Vector3(-dX, -dY, 1.0f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            normalMap.SetPixels(pixels);
            normalMap.Apply(true);
            return normalMap;
        }

        private Texture2D GenerateHDRPMaskMap(float[,] heightMap, float metallic, float smoothness, int size)
        {
            // HDRP MaskMap: R = Metallic, G = AO, B = Detail Mask, A = Smoothness
            Texture2D maskMap = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float h = heightMap[x, y];
                    float ao = Mathf.Clamp01(0.45f + h * 0.55f);
                    float localSmooth = Mathf.Clamp01(smoothness * (0.75f + h * 0.4f));
                    pixels[y * size + x] = new Color(metallic, ao, 0.5f, localSmooth);
                }
            }

            maskMap.SetPixels(pixels);
            maskMap.Apply(true);
            return maskMap;
        }

        private GameObject BuildDust2Level()
        {
            GameObject root = new GameObject("de_dust2_Geometry");
            root.transform.SetParent(transform);

            // 1. MAIN GROUND & SUB-LEVEL FLOORS
            AddSolid(root, new Vector3(0f, -0.5f, 0f), new Vector3(110f, 1f, 130f), matRoadFloor);

            // 2. T SPAWN & OUTSIDE LONG
            AddSolid(root, new Vector3(0f, 1.0f, 44f), new Vector3(30f, 2f, 24f), matPavementFloor);
            AddRamp(root, new Vector3(15.5f, 1.0f, 36f), new Vector3(4f, 0.4f, 8f), -14f, matPavementFloor); // Smooth ramp down toward Outside Long
            AddWall(root, new Vector3(0f, 5.0f, 56.5f), new Vector3(32f, 8f, 1.2f));
            AddWall(root, new Vector3(-15.5f, 5.0f, 44f), new Vector3(1.2f, 8f, 26f));
            AddWall(root, new Vector3(15.5f, 5.0f, 44f), new Vector3(1.2f, 8f, 26f));
            AddCrate(root, new Vector3(-4.5f, 2.75f, 42f), new Vector3(2.5f, 2.5f, 2.5f), matWoodCrate);
            AddContainer(root, new Vector3(5.0f, 2.75f, 45f), new Vector3(2.2f, 2.2f, 2.2f), matMilitaryContainer);

            // Outside Long corridor
            AddWall(root, new Vector3(18f, 4.0f, 40f), new Vector3(1.2f, 7f, 16f));
            AddWall(root, new Vector3(26f, 4.0f, 40f), new Vector3(1.2f, 7f, 16f));
            AddCrate(root, new Vector3(22f, 1.0f, 38f), new Vector3(2.2f, 2.2f, 2.2f), matWoodCrate);
            AddAwning(root, new Vector3(22f, 6.2f, 40f), new Vector3(8.5f, 0.12f, 8f), matAwningRed);

            // 3. LONG DOORS & LONG A
            AddArchwayHeader(root, new Vector3(22f, 4.8f, 32f), 9f, 7f);
            AddDoubleDoors(root, new Vector3(22f, 1.8f, 32f), 0.45f);

            // Long A Street
            AddWall(root, new Vector3(34f, 5.5f, 8f), new Vector3(1.2f, 10f, 52f));
            AddWall(root, new Vector3(15.5f, 5.0f, 14f), new Vector3(1.2f, 9f, 32f));

            // The Pit + Smooth Ramp
            AddSolid(root, new Vector3(28f, -1.8f, 18f), new Vector3(10f, 0.4f, 12f), matRoadFloor);
            AddRamp(root, new Vector3(28f, -0.9f, 11.5f), new Vector3(9f, 0.4f, 5.5f), -19f, matPavementFloor);
            AddWall(root, new Vector3(33.5f, 0f, 18f), new Vector3(1.2f, 3.6f, 12f), false);
            AddWall(root, new Vector3(28f, 0f, 24.5f), new Vector3(10f, 3.6f, 1.2f), false);

            // 4. A BOMBSITE & GOOSE
            AddSolid(root, new Vector3(22f, 0.9f, -17f), new Vector3(14f, 1.8f, 14f), matPavementFloor);
            AddRamp(root, new Vector3(22f, 0.9f, -8.5f), new Vector3(6f, 0.4f, 5f), 20f, matPavementFloor);
            AddWall(root, new Vector3(22f, 5.5f, -24.5f), new Vector3(15f, 8f, 1.2f));
            AddWall(root, new Vector3(29.5f, 5.5f, -17f), new Vector3(1.2f, 8f, 16f));

            // Default Plant Crate Formation
            AddCrate(root, new Vector3(21f, 2.5f, -16f), new Vector3(2.5f, 2.5f, 2.5f), matWoodCrate);
            AddCrate(root, new Vector3(23.5f, 2.5f, -16f), new Vector3(2.5f, 2.5f, 2.5f), matWoodCrate);
            AddContainer(root, new Vector3(22.25f, 5.0f, -16f), new Vector3(2.5f, 2.5f, 2.5f), matMilitaryContainer);

            // 5. MID & XBOX
            AddWall(root, new Vector3(-7.5f, 5.0f, 8f), new Vector3(1.2f, 9f, 36f));
            AddWall(root, new Vector3(7.5f, 5.0f, 18f), new Vector3(1.2f, 9f, 16f));
            AddCrate(root, new Vector3(5.0f, 0.8f, 8f), new Vector3(2.4f, 1.6f, 2.4f), matWoodCrate);
            AddCrate(root, new Vector3(5.0f, 2.4f, 8f), new Vector3(2.2f, 1.6f, 2.2f), matWoodCrate);
            AddAwning(root, new Vector3(0f, 6.5f, 14f), new Vector3(13f, 0.12f, 12f), matAwningOchre);

            // Mid Double Doors
            AddArchwayHeader(root, new Vector3(0f, 5.0f, -6f), 13f, 7f);
            AddDoubleDoors(root, new Vector3(0f, 1.8f, -6f), 0.45f);

            // 6. CATWALK & SHORT A
            AddSolid(root, new Vector3(6.5f, 2.8f, 0f), new Vector3(3.2f, 0.4f, 14f), matPavementFloor);
            AddSolid(root, new Vector3(4.8f, 3.4f, 0f), new Vector3(0.3f, 0.9f, 14f), matSandstoneTrim);

            // 7. B TUNNELS (Enclosed with ceiling + emissive industrial fixtures)
            AddSolid(root, new Vector3(-14f, -0.4f, 14f), new Vector3(12f, 0.8f, 6f), matTunnelStone);
            AddSolid(root, new Vector3(-26f, 0.3f, 20f), new Vector3(7f, 0.4f, 24f), matTunnelStone);
            AddWall(root, new Vector3(-30f, 4.0f, 20f), new Vector3(1.2f, 7f, 24f));
            AddWall(root, new Vector3(-22f, 4.0f, 22f), new Vector3(1.2f, 7f, 20f));
            AddSolid(root, new Vector3(-26f, 7.2f, 20f), new Vector3(9.2f, 0.8f, 24f), matTunnelStone); // Tunnel roof
            AddTunnelLightFixture(root, new Vector3(-26f, 6.4f, 26f));
            AddTunnelLightFixture(root, new Vector3(-26f, 6.4f, 12f));

            // 8. B BOMBSITE & B DOORS
            AddSolid(root, new Vector3(-29f, 0.8f, -19f), new Vector3(15f, 1.2f, 15f), matPavementFloor);
            AddWall(root, new Vector3(-37f, 5.5f, -19f), new Vector3(1.2f, 9f, 16f));
            AddWall(root, new Vector3(-29f, 5.5f, -27f), new Vector3(16f, 9f, 1.2f));

            // B Big Box & Close Box
            AddCrate(root, new Vector3(-28f, 2.5f, -18f), new Vector3(2.5f, 2.5f, 2.5f), matWoodCrate);
            AddContainer(root, new Vector3(-28f, 4.8f, -18f), new Vector3(2.3f, 2.2f, 2.3f), matMilitaryContainer);
            AddCrate(root, new Vector3(-33.5f, 2.5f, -16f), new Vector3(2.5f, 2.5f, 2.5f), matWoodCrate);

            // B Double Doors
            AddDoubleDoors(root, new Vector3(-20.5f, 1.8f, -16f), 0.45f);

            // B Window Overlook platform so dummy stands solidly on geometry
            AddSolid(root, new Vector3(-16f, 1.3f, -4.5f), new Vector3(5f, 2.6f, 5f), matSandstoneWall);
            AddWall(root, new Vector3(-16f, 2.9f, -7.2f), new Vector3(5f, 0.8f, 0.5f), false);

            // 9. CT SPAWN (offset +0.02m above main ground to prevent coplanar Z-fighting)
            AddSolid(root, new Vector3(0f, 0.14f, -18f), new Vector3(24f, 0.24f, 16f), matRoadFloor);
            AddWall(root, new Vector3(0f, 5.0f, -26.5f), new Vector3(28f, 9f, 1.2f));

            // 10. DESTRUCTIBLE BARRICADES, POLY HAVEN COVER PROPS & COMPETITIVE BOTS
            AddSiteStencilDecal(root, new Vector3(22f, 1.82f, -17f), new Color(0.95f, 0.72f, 0.20f, 0.85f));
            AddSiteStencilDecal(root, new Vector3(-29f, 1.42f, -19f), new Color(0.25f, 0.78f, 0.98f, 0.85f));
            AddBarricade(root, new Vector3(0f, 1.6f, -4.5f), 2.8f, 2.8f); // Mid Doors barricade
            AddBarricade(root, new Vector3(-20.5f, 1.6f, -14.5f), 2.8f, 2.8f); // B Doors barricade
            AddCoverProp(root, customBarrierPrefab, new Vector3(4f, 0f, 18f), Quaternion.Euler(0, 20f, 0));
            AddCoverProp(root, customBarrierPrefab, new Vector3(24f, 0f, 4f), Quaternion.Euler(0, -15f, 0));
            AddCoverProp(root, customBarrelPrefab, new Vector3(18f, 1.8f, -18f), Quaternion.identity);
            AddCoverProp(root, customBarrelPrefab, new Vector3(-24f, 1.4f, -14f), Quaternion.identity);
            AddCoverProp(root, customAmmoBoxPrefab, new Vector3(-2.8f, 2.0f, 42.5f), Quaternion.Euler(0, 25f, 0));
            AddCoverProp(root, customAmmoBoxPrefab, new Vector3(19.5f, 1.8f, -16f), Quaternion.Euler(0, -40f, 0));
            AddCoverProp(root, customAmmoBoxPrefab, new Vector3(-26f, 1.4f, -19.5f), Quaternion.Euler(0, 15f, 0));

            return root;
        }

        private void SpawnAllBots(GameObject root)
        {
            SpawnTargetDummy(root, new Vector3(28f, -1.8f, 22f), "THE PIT SNIPER", BotRole.Anchor);
            SpawnTargetDummy(root, new Vector3(17.5f, 1.8f, -22f), "A SITE GOOSE", BotRole.Anchor);
            SpawnTargetDummy(root, new Vector3(23f, 1.8f, -14f), "A DEFAULT COVER", BotRole.EntryFragger);
            SpawnTargetDummy(root, new Vector3(0f, 0f, -12f), "MID DOORS PEEK", BotRole.Lurker);
            SpawnTargetDummy(root, new Vector3(-16f, 2.6f, -4.5f), "B WINDOW OVERLOOK", BotRole.Anchor);
            SpawnTargetDummy(root, new Vector3(-28f, 1.4f, -8f), "B BACK PLATFORM", BotRole.EntryFragger);
        }

        private void AddSolid(GameObject parent, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent.transform);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.isStatic = true;
            ApplyWorldBoxUVs(go, size);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void AddRamp(GameObject parent, Vector3 pos, Vector3 size, float pitchDeg, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Ramp";
            go.transform.SetParent(parent.transform);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(pitchDeg, 0f, 0f);
            go.transform.localScale = size;
            go.isStatic = true;
            ApplyWorldBoxUVs(go, size);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void ApplyWorldBoxUVs(GameObject go, Vector3 size)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Mesh mesh = Instantiate(mf.sharedMesh);
            Vector3[] verts = mesh.vertices;
            Vector3[] norms = mesh.normals;
            Vector2[] uvs = new Vector2[verts.Length];
            const float uvPerMeter = 0.22f;

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wp = Vector3.Scale(verts[i], size);
                Vector3 n = norms[i];
                if (Mathf.Abs(n.y) > 0.5f)
                    uvs[i] = new Vector2(wp.x, wp.z) * uvPerMeter;
                else if (Mathf.Abs(n.x) > 0.5f)
                    uvs[i] = new Vector2(wp.z, wp.y) * uvPerMeter;
                else
                    uvs[i] = new Vector2(wp.x, wp.y) * uvPerMeter;
            }
            mesh.uv = uvs;
            mf.sharedMesh = mesh;
        }

        private void AddSiteStencilDecal(GameObject parent, Vector3 pos, Color col)
        {
            Shader decalShader = Shader.Find("HDRP/Decal");
            if (decalShader == null) return;
            GameObject go = new GameObject("SiteStencilDecal");
            go.transform.SetParent(parent.transform);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var proj = go.AddComponent<DecalProjector>();
            Material m = new Material(decalShader);
            Texture2D ring = new Texture2D(64, 64, TextureFormat.RGBA32, true);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f;
                bool border = d > 0.78f && d < 0.94f;
                bool cross = (Mathf.Abs(x - 31.5f) < 2f || Mathf.Abs(y - 31.5f) < 2f) && d < 0.55f;
                ring.SetPixel(x, y, (border || cross) ? col : Color.clear);
            }
            ring.Apply();
            if (m.HasProperty("_BaseColorMap")) m.SetTexture("_BaseColorMap", ring);
            if (m.HasProperty("_AffectAlbedo")) m.SetFloat("_AffectAlbedo", 1f);
            proj.material = m;
            proj.size = new Vector3(3.4f, 3.4f, 0.5f);
        }

        private void AddWall(GameObject parent, Vector3 pos, Vector3 size, bool addCornice = true)
        {
            AddSolid(parent, pos, size, matSandstoneWall);

            if (addCornice)
            {
                Vector3 cornicePos = pos + new Vector3(0f, size.y * 0.5f + 0.2f, 0f);
                Vector3 corniceSize = new Vector3(size.x + 0.4f, 0.4f, size.z + 0.4f);
                AddSolid(parent, cornicePos, corniceSize, matSandstoneTrim);
            }
        }

        private void AddArchwayHeader(GameObject parent, Vector3 center, float width, float height)
        {
            AddSolid(parent, center + new Vector3(0f, height * 0.35f, 0f), new Vector3(width, height * 0.3f, 1.2f), matSandstoneTrim);
            AddSolid(parent, center - new Vector3(width * 0.42f, 0f, 0f), new Vector3(1.4f, height, 1.4f), matSandstoneWall);
            AddSolid(parent, center + new Vector3(width * 0.42f, 0f, 0f), new Vector3(1.4f, height, 1.4f), matSandstoneWall);
        }

        private void AddCrate(GameObject parent, Vector3 pos, Vector3 size, Material mat)
        {
            AddCoverNode(parent, pos - Vector3.forward * (size.z * 0.85f), Vector3.forward);
            AddCoverNode(parent, pos + Vector3.forward * (size.z * 0.85f), Vector3.back);
            if (customCratePrefab != null)
            {
                GameObject inst = Instantiate(customCratePrefab, pos - Vector3.up * (size.y * 0.5f), Quaternion.identity, parent.transform);
                inst.tag = "Wood";
                inst.isStatic = true;
                EnsureColliders(inst);
                return;
            }
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.tag = "Wood";
            c.transform.SetParent(parent.transform);
            c.transform.position = pos;
            c.transform.localScale = size;
            c.isStatic = true;
            if (mat != null) c.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void AddCoverProp(GameObject parent, GameObject prefab, Vector3 pos, Quaternion rot)
        {
            if (prefab == null) return;
            GameObject inst = Instantiate(prefab, pos, rot, parent.transform);
            inst.isStatic = true;
            EnsureColliders(inst);
            AddCoverNode(parent, pos - (rot * Vector3.forward) * 1.2f, rot * Vector3.forward);
        }

        private void EnsureColliders(GameObject go)
        {
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.GetComponent<Collider>() == null) mr.gameObject.AddComponent<BoxCollider>();
            }
        }

        private void AddCoverNode(GameObject parent, Vector3 pos, Vector3 normal)
        {
            GameObject cp = new GameObject("CoverPoint");
            cp.transform.SetParent(parent.transform);
            cp.transform.position = pos;
            var comp = cp.AddComponent<CoverPoint>();
            comp.coverNormal = normal;
        }

        private void AddBarricade(GameObject parent, Vector3 pos, float width, float height)
        {
            GameObject go = new GameObject("DestructibleBarricade");
            go.transform.SetParent(parent.transform);
            go.transform.position = pos;
            var bar = go.AddComponent<DestructibleBarricade>();
            bar.BuildPlanks(matWoodCrate, width, height);
        }

        private void AddContainer(GameObject parent, Vector3 pos, Vector3 size, Material mat)
        {
            if (customContainerPrefab != null)
            {
                GameObject inst = Instantiate(customContainerPrefab, pos, Quaternion.identity, parent.transform);
                inst.transform.localScale = size;
                inst.isStatic = true;
                EnsureColliders(inst);
                return;
            }
            AddSolid(parent, pos, size, mat);
        }

        private void AddDoubleDoors(GameObject parent, Vector3 center, float peekGap)
        {
            float halfWidth = 1.3f;
            Vector3 leftPos = center - new Vector3(halfWidth + peekGap * 0.5f, 0f, 0f);
            Vector3 rightPos = center + new Vector3(halfWidth + peekGap * 0.5f, 0f, 0f);
            Vector3 doorSize = new Vector3(halfWidth * 2f, 3.2f, 0.25f);

            if (customDoorPrefab != null)
            {
                GameObject dL = Instantiate(customDoorPrefab, leftPos, Quaternion.identity, parent.transform);
                dL.transform.localScale = doorSize;
                dL.isStatic = true;
                EnsureColliders(dL);

                GameObject dR = Instantiate(customDoorPrefab, rightPos, Quaternion.identity, parent.transform);
                dR.transform.localScale = doorSize;
                dR.isStatic = true;
                EnsureColliders(dR);
                return;
            }

            AddSolid(parent, leftPos, doorSize, matMetalDoor);
            AddSolid(parent, rightPos, doorSize, matMetalDoor);
        }

        private void AddAwning(GameObject parent, Vector3 pos, Vector3 size, Material mat)
        {
            AddSolid(parent, pos, size, mat);
            // Support poles
            AddSolid(parent, pos + new Vector3(-size.x * 0.45f, -1.6f, -size.z * 0.45f), new Vector3(0.12f, 3.2f, 0.12f), matMetalDoor);
            AddSolid(parent, pos + new Vector3(size.x * 0.45f, -1.6f, -size.z * 0.45f), new Vector3(0.12f, 3.2f, 0.12f), matMetalDoor);
        }

        private void AddTunnelLightFixture(GameObject parent, Vector3 pos)
        {
            AddSolid(parent, pos + new Vector3(0f, 0.4f, 0f), new Vector3(0.15f, 0.6f, 0.15f), matMetalDoor);
            AddSolid(parent, pos, new Vector3(0.45f, 0.18f, 0.45f), matEmissiveWarm);
        }

        private void SpawnTargetDummy(GameObject parent, Vector3 pos, string locationName, BotRole role = BotRole.Anchor)
        {
            if (customDummyPrefab != null)
            {
                GameObject custom = Instantiate(customDummyPrefab, pos, Quaternion.identity, parent.transform);
                custom.name = "TargetDummy_" + locationName;
                foreach (var mr in custom.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.GetComponent<Collider>() == null) mr.gameObject.AddComponent<BoxCollider>();
                    string n = mr.gameObject.name.ToLowerInvariant();
                    if (n.Contains("head") || n.Contains("helmet") || n.Contains("visor"))
                        mr.gameObject.tag = "Head";
                }
                var td = custom.GetComponent<TargetDummy>() ?? custom.AddComponent<TargetDummy>();
                td.dummyLocationName = locationName;
                var cAgent = custom.GetComponent<NavMeshAgent>() ?? custom.AddComponent<NavMeshAgent>();
                cAgent.height = 1.85f;
                cAgent.radius = 0.38f;
                var cBot = custom.GetComponent<TacticalBotController>() ?? custom.AddComponent<TacticalBotController>();
                cBot.botName = "BOT_" + locationName.Replace(" ", "_");
                cBot.role = role;
                return;
            }

            GameObject dummy = new GameObject("TargetDummy_" + locationName);
            dummy.transform.SetParent(parent.transform);
            dummy.transform.position = pos;

            var comp = dummy.AddComponent<TargetDummy>();
            comp.dummyLocationName = locationName;
            var agent = dummy.AddComponent<NavMeshAgent>();
            agent.height = 1.85f;
            agent.radius = 0.38f;
            var bot = dummy.AddComponent<TacticalBotController>();
            bot.botName = "BOT_" + locationName.Replace(" ", "_");
            bot.role = role;

            Shader hdrpLit = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");
            Material kevlarMat = CreateSimpleHDRPMat(hdrpLit, "Op_Kevlar", new Color(0.14f, 0.16f, 0.18f), 0.12f, 0.35f);
            Material armorMat = CreateSimpleHDRPMat(hdrpLit, "Op_Armor", new Color(0.24f, 0.28f, 0.22f), 0.25f, 0.45f);
            Material bootsMat = CreateSimpleHDRPMat(hdrpLit, "Op_Boots", new Color(0.08f, 0.08f, 0.09f), 0.2f, 0.55f);
            Material visorMat = CreateSimpleHDRPMat(hdrpLit, "Op_Visor", new Color(0.05f, 0.18f, 0.24f), 0.9f, 0.9f);
            if (visorMat.HasProperty("_EmissiveColor"))
            {
                visorMat.SetColor("_EmissiveColor", new Color(0.15f, 0.75f, 0.95f) * 3.5f);
                visorMat.EnableKeyword("_EMISSIVE_COLOR_MAP");
            }

            // Boots & Legs
            AddBodyPart(dummy.transform, "Leg_L", PrimitiveType.Capsule, new Vector3(-0.13f, 0.45f, 0f), new Vector3(0.16f, 0.42f, 0.18f), kevlarMat);
            AddBodyPart(dummy.transform, "Leg_R", PrimitiveType.Capsule, new Vector3(0.13f, 0.45f, 0f), new Vector3(0.16f, 0.42f, 0.18f), kevlarMat);
            AddBodyPart(dummy.transform, "Boot_L", PrimitiveType.Cube, new Vector3(-0.13f, 0.08f, 0.04f), new Vector3(0.14f, 0.16f, 0.26f), bootsMat);
            AddBodyPart(dummy.transform, "Boot_R", PrimitiveType.Cube, new Vector3(0.13f, 0.08f, 0.04f), new Vector3(0.14f, 0.16f, 0.26f), bootsMat);

            // Armored Torso & Plate Carrier
            AddBodyPart(dummy.transform, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.12f, 0f), new Vector3(0.42f, 0.56f, 0.24f), kevlarMat);
            AddBodyPart(dummy.transform, "PlateCarrier", PrimitiveType.Cube, new Vector3(0f, 1.16f, 0f), new Vector3(0.45f, 0.40f, 0.28f), armorMat);

            // Shoulders & Arms (Right arm aims rifle forward)
            AddBodyPart(dummy.transform, "Arm_L", PrimitiveType.Capsule, new Vector3(-0.29f, 1.10f, 0.08f), new Vector3(0.13f, 0.34f, 0.13f), armorMat);
            GameObject armR = AddBodyPart(dummy.transform, "Arm_R", PrimitiveType.Capsule, new Vector3(0.28f, 1.18f, 0.22f), new Vector3(0.13f, 0.34f, 0.13f), armorMat);
            armR.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);

            // Held Tactical Rifle Mesh on Bot
            Material rifleMat = CreateSimpleHDRPMat(hdrpLit, "Op_Rifle", new Color(0.12f, 0.13f, 0.14f), 0.85f, 0.55f);
            AddBodyPart(dummy.transform, "BotRifle_Body", PrimitiveType.Cube, new Vector3(0.22f, 1.24f, 0.42f), new Vector3(0.06f, 0.11f, 0.68f), rifleMat);
            AddBodyPart(dummy.transform, "BotRifle_Mag", PrimitiveType.Cube, new Vector3(0.22f, 1.12f, 0.44f), new Vector3(0.04f, 0.16f, 0.06f), rifleMat);

            // Tactical Helmet & Visor (Headshot hitbox)
            GameObject helmet = AddBodyPart(dummy.transform, "Head_Helmet", PrimitiveType.Sphere, new Vector3(0f, 1.58f, 0f), new Vector3(0.26f, 0.28f, 0.28f), armorMat);
            helmet.tag = "Head";
            GameObject visor = AddBodyPart(dummy.transform, "Head_Visor", PrimitiveType.Cube, new Vector3(0f, 1.57f, 0.12f), new Vector3(0.20f, 0.08f, 0.08f), visorMat);
            visor.tag = "Head";
        }

        private Material CreateSimpleHDRPMat(Shader shader, string name, Color col, float metallic, float smoothness)
        {
            Material m = new Material(shader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private GameObject AddBodyPart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = mat;
            return part;
        }

        public static string GetDust2ZoneName(Vector3 pos)
        {
            if (pos.z > 35f && pos.x < 15f) return "T SPAWN";
            if (pos.z > 25f && pos.x >= 15f) return "OUTSIDE LONG";
            if (pos.z > 20f && pos.z <= 35f && pos.x >= 18f) return "LONG A DOORS";
            if (pos.z >= 8f && pos.z <= 25f && pos.x >= 24f && pos.y < 0.0f) return "THE PIT";
            if (pos.z >= -8f && pos.z <= 28f && pos.x >= 18f) return "LONG A STREET";
            if (pos.z < -8f && pos.x >= 15f) return "BOMBSITE A";
            if (pos.z >= -8f && pos.z <= 12f && pos.x >= 5f && pos.x < 16f && pos.y > 1.5f) return "CATWALK / A SHORT";
            if (pos.z > 5f && pos.z <= 28f && pos.x >= -6f && pos.x <= 8f) return "SUICIDE / MID";
            if (pos.z >= -8f && pos.z <= 5f && pos.x >= -6f && pos.x <= 8f) return "MID DOORS";
            if (pos.z >= 2f && pos.z <= 25f && pos.x < -6f && pos.x >= -18f) return "LOWER B TUNNELS";
            if (pos.z >= 5f && pos.x < -18f) return "UPPER B TUNNELS";
            if (pos.z < 5f && pos.x < -15f) return "BOMBSITE B";
            return "CT SPAWN COURTYARD";
        }
    }
}
