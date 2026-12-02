using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Valgo.Weapons
{
    public enum SurfaceType
    {
        Concrete,
        Metal,
        Wood,
        Sand,
        Flesh
    }

    /// <summary>
    /// Pooled HDRP VFX manager: surface-tagged bullet decals (120 cap),
    /// pooled tracers & brass shell casings, muzzle flash bursts, and volumetric smoke carving.
    /// </summary>
    public class WeaponVFXManager : MonoBehaviour
    {
        private Material decalMaterial;
        private Material tracerMaterial;
        private Material sparkMaterial;
        private Material sandDustMaterial;
        private Material woodSplinterMaterial;
        private Material brassMaterial;

        private readonly Queue<GameObject> decalPool = new Queue<GameObject>();
        private readonly Queue<GameObject> tracerPool = new Queue<GameObject>();
        private const int MaxDecals = 120;

        private void Awake()
        {
            Shader decalShader = Shader.Find("HDRP/Decal");
            if (decalShader != null)
            {
                decalMaterial = new Material(decalShader) { name = "BOP_BulletHoleDecal" };
                Texture2D holeTex = GenerateBulletHoleTexture(64);
                if (decalMaterial.HasProperty("_BaseColorMap")) decalMaterial.SetTexture("_BaseColorMap", holeTex);
                if (decalMaterial.HasProperty("_AffectAlbedo")) decalMaterial.SetFloat("_AffectAlbedo", 1f);
            }

            Shader unlitShader = Shader.Find("HDRP/Unlit") ?? Shader.Find("Unlit/Color");
            tracerMaterial = MakeUnlit(unlitShader, "BOP_Tracer", new Color(1.0f, 0.82f, 0.35f) * 8f);
            sparkMaterial = MakeUnlit(unlitShader, "BOP_Spark", new Color(1.0f, 0.72f, 0.25f) * 6f);
            sandDustMaterial = MakeUnlit(unlitShader, "BOP_SandDust", new Color(0.76f, 0.68f, 0.56f));
            woodSplinterMaterial = MakeUnlit(unlitShader, "BOP_WoodSplinter", new Color(0.52f, 0.38f, 0.22f));

            Shader litShader = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");
            brassMaterial = new Material(litShader) { name = "BOP_BrassCasing" };
            if (brassMaterial.HasProperty("_BaseColor")) brassMaterial.SetColor("_BaseColor", new Color(0.85f, 0.68f, 0.25f));
            if (brassMaterial.HasProperty("_Metallic")) brassMaterial.SetFloat("_Metallic", 0.92f);
            if (brassMaterial.HasProperty("_Smoothness")) brassMaterial.SetFloat("_Smoothness", 0.78f);
        }

        private Material MakeUnlit(Shader s, string name, Color col)
        {
            var m = new Material(s) { name = name };
            if (m.HasProperty("_UnlitColor")) m.SetColor("_UnlitColor", col);
            return m;
        }

        public static SurfaceType DetectSurface(Collider col)
        {
            if (col == null) return SurfaceType.Concrete;
            if (col.GetComponentInParent<Valgo.Map.TargetDummy>() != null) return SurfaceType.Flesh;
            string n = (col.gameObject.name + " " + col.tag).ToLowerInvariant();
            if (n.Contains("wood") || n.Contains("crate") || n.Contains("plank")) return SurfaceType.Wood;
            if (n.Contains("metal") || n.Contains("door") || n.Contains("barrel") || n.Contains("container")) return SurfaceType.Metal;
            if (n.Contains("sand") || n.Contains("road") || n.Contains("ground")) return SurfaceType.Sand;
            return SurfaceType.Concrete;
        }

        public void SpawnShotVFX(Vector3 muzzlePos, Vector3 ejectPos, Vector3 ejectRight, Vector3 ejectUp, bool ejectShell)
        {
            SpawnBurstFX(muzzlePos, (muzzlePos - ejectPos).normalized, sparkMaterial, 6, 0.08f, new Color(1f, 0.8f, 0.35f));
            if (ejectShell) StartCoroutine(SpawnShellCasing(ejectPos, ejectRight, ejectUp));
        }

        public void SpawnTracer(Vector3 start, Vector3 end)
        {
            StartCoroutine(TracerRoutine(start, end));
        }

        public void SpawnImpact(Vector3 point, Vector3 normal, bool isTargetHit, SurfaceType surface = SurfaceType.Concrete)
        {
            Material mat = sandDustMaterial;
            Color col = new Color(0.76f, 0.68f, 0.56f);
            if (isTargetHit || surface == SurfaceType.Metal)
            {
                mat = sparkMaterial;
                col = isTargetHit ? new Color(1f, 0.32f, 0.22f) : new Color(1f, 0.78f, 0.35f);
            }
            else if (surface == SurfaceType.Wood)
            {
                mat = woodSplinterMaterial;
                col = new Color(0.55f, 0.40f, 0.22f);
            }

            SpawnBurstFX(point, normal, mat, isTargetHit ? 10 : 8, 0.24f, col);

            if (!isTargetHit && decalMaterial != null)
            {
                SpawnBulletDecal(point, normal, surface);
            }
        }

        private void SpawnBulletDecal(Vector3 point, Vector3 normal, SurfaceType surface)
        {
            GameObject decalGo;
            if (decalPool.Count >= MaxDecals)
            {
                decalGo = decalPool.Dequeue();
                if (decalGo == null) decalGo = CreateDecalObj();
            }
            else
            {
                decalGo = CreateDecalObj();
            }

            decalGo.SetActive(true);
            decalGo.transform.position = point + normal * 0.02f;
            decalGo.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var proj = decalGo.GetComponent<DecalProjector>();
            float sz = surface == SurfaceType.Metal ? 0.10f : 0.14f;
            proj.size = new Vector3(sz, sz, 0.12f);
            decalPool.Enqueue(decalGo);
        }

        private GameObject CreateDecalObj()
        {
            GameObject go = new GameObject("PooledBulletDecal");
            var proj = go.AddComponent<DecalProjector>();
            proj.material = decalMaterial;
            proj.drawDistance = 85f;
            return go;
        }

        private IEnumerator TracerRoutine(Vector3 start, Vector3 end)
        {
            GameObject go = tracerPool.Count > 0 ? tracerPool.Dequeue() : null;
            if (go == null)
            {
                go = new GameObject("PooledTracer");
                var l = go.AddComponent<LineRenderer>();
                l.sharedMaterial = tracerMaterial;
                l.startWidth = 0.018f;
                l.endWidth = 0.006f;
                l.positionCount = 2;
            }
            go.SetActive(true);
            var lr = go.GetComponent<LineRenderer>();
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);

            yield return new WaitForSeconds(0.035f);
            if (go != null)
            {
                go.SetActive(false);
                tracerPool.Enqueue(go);
            }
        }

        private IEnumerator SpawnShellCasing(Vector3 pos, Vector3 right, Vector3 up)
        {
            GameObject casing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            casing.name = "ShellCasing";
            var col = casing.GetComponent<Collider>();
            if (col != null) Destroy(col);
            casing.transform.position = pos;
            casing.transform.localScale = new Vector3(0.012f, 0.022f, 0.012f);
            casing.GetComponent<Renderer>().sharedMaterial = brassMaterial;

            var rb = casing.AddComponent<Rigidbody>();
            rb.mass = 0.02f;
            rb.AddForce((right * Random.Range(1.8f, 2.6f)) + (up * Random.Range(1.4f, 2.2f)), ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 12f, ForceMode.Impulse);

            yield return new WaitForSeconds(2.2f);
            if (casing != null) Destroy(casing);
        }

        private void SpawnBurstFX(Vector3 pos, Vector3 normal, Material mat, int count, float lifetime, Color col)
        {
            GameObject go = new GameObject("ImpactFX");
            go.transform.position = pos + normal * 0.02f;
            go.transform.rotation = Quaternion.LookRotation(normal);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = lifetime;
            main.startLifetime = lifetime;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.055f);
            main.gravityModifier = 0.7f;
            main.loop = false;
            main.startColor = col;

            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.02f;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            Destroy(go, lifetime + 0.3f);
        }

        private Texture2D GenerateBulletHoleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float noise = Mathf.PerlinNoise(x * 0.25f, y * 0.25f) * 0.25f;

                    Color col = new Color(0.08f, 0.07f, 0.06f, 0f);
                    if (dist + noise * 0.3f < 0.38f) col = new Color(0.04f, 0.04f, 0.04f, 0.92f);
                    else if (dist + noise * 0.4f < 0.78f) col = new Color(0.22f, 0.19f, 0.16f, Mathf.Clamp01(1f - (dist - 0.38f) / 0.4f) * 0.45f);
                    pixels[y * size + x] = col;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }
    }
}
