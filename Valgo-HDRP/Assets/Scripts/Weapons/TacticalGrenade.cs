using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Valgo.AI;
using Valgo.Map;

namespace Valgo.Weapons
{
    public enum GrenadeType
    {
        Frag = 0,
        Flashbang = 1,
        Smoke = 2,
        ReconCam = 3
    }

    /// <summary>
    /// CS2/Siege-inspired utility: Frag (radial damage + smoke dispersion), Flashbang (whiteout),
    /// HDRP LocalVolumetricFog Smoke (26-ray corridor shaping + bullet carving), and Sticky Recon Cam.
    /// </summary>
    public class TacticalGrenade : MonoBehaviour
    {
        public GrenadeType type = GrenadeType.Frag;
        public float fuseTime = 2.0f;
        public float blastRadius = 8.0f;
        public float maxDamage = 95f;

        public static System.Action<float> OnFlashbangDetonated;
        public static readonly List<TacticalGrenade> ActiveSmokes = new List<TacticalGrenade>();
        public static Camera ActiveReconCamera { get; private set; }
        public static RenderTexture ReconRenderTexture { get; private set; }

        private LocalVolumetricFog smokeFog;
        private bool smokeActive = false;
        private bool stuck = false;

        private void Start()
        {
            if (type == GrenadeType.ReconCam)
            {
                // Stays active until destroyed or replaced
                return;
            }
            StartCoroutine(FuseRoutine());
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (type == GrenadeType.ReconCam && !stuck)
            {
                stuck = true;
                var rb = GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = true;
                }
                Vector3 normal = collision.contacts.Length > 0 ? collision.contacts[0].normal : Vector3.up;
                transform.rotation = Quaternion.LookRotation(normal);

                if (ActiveReconCamera != null)
                {
                    Destroy(ActiveReconCamera.transform.root.gameObject);
                    ActiveReconCamera = null;
                }
                if (ReconRenderTexture == null)
                {
                    ReconRenderTexture = new RenderTexture(320, 180, 16);
                }
                GameObject camGo = new GameObject("StickyReconCam");
                camGo.transform.SetParent(transform, false);
                camGo.transform.localPosition = Vector3.forward * 0.1f;
                ActiveReconCamera = camGo.AddComponent<Camera>();
                ActiveReconCamera.targetTexture = ReconRenderTexture;
                ActiveReconCamera.fieldOfView = 85f;
                ActiveReconCamera.enabled = false; // Rendered when toggled via [T]
            }
        }

        private IEnumerator FuseRoutine()
        {
            yield return new WaitForSeconds(fuseTime);

            if (type == GrenadeType.Frag) DetonateFrag();
            else if (type == GrenadeType.Flashbang) DetonateFlash();
            else if (type == GrenadeType.Smoke) DetonateSmoke();
        }

        private void DetonateFrag()
        {
            SpawnBurst(new Color(1.0f, 0.55f, 0.15f), 28, 8f, 0.45f, 0.28f);
            SoundEventBus.Broadcast(transform.position, 45f, SoundType.Explosion);

            // Disperse nearby volumetric smoke briefly (CS2 HE interaction)
            foreach (var s in ActiveSmokes)
            {
                if (s != null && s.smokeActive && Vector3.Distance(transform.position, s.transform.position) <= 5.0f)
                {
                    s.StartCoroutine(s.DisperseSmokeTemporarily(2.5f));
                }
            }

            Collider[] hits = Physics.OverlapSphere(transform.position, blastRadius, ~0, QueryTriggerInteraction.Ignore);
            var hitDummies = new HashSet<TargetDummy>();
            var hitBarricades = new HashSet<DestructibleBarricade>();
            foreach (var col in hits)
            {
                var dummy = col.GetComponentInParent<TargetDummy>();
                if (dummy != null && hitDummies.Add(dummy))
                {
                    float dist = Vector3.Distance(transform.position, dummy.transform.position);
                    float dmg = maxDamage * Mathf.Clamp01(1f - (dist / blastRadius));
                    if (dmg > 5f) dummy.TakeDamage(dmg, false, dummy.transform.position + Vector3.up);
                }
                var bar = col.GetComponentInParent<DestructibleBarricade>();
                if (bar != null && hitBarricades.Add(bar)) bar.ShatterAll();
            }
            Destroy(gameObject, 0.1f);
        }

        private void DetonateFlash()
        {
            SpawnBurst(Color.white, 16, 4f, 0.25f, 0.35f);
            Camera cam = Camera.main ?? FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                float dist = Vector3.Distance(cam.transform.position, transform.position);
                Vector3 toFlash = (transform.position - cam.transform.position).normalized;
                float facing = Mathf.Clamp01(Vector3.Dot(cam.transform.forward, toFlash));
                float intensity = Mathf.Clamp01((1f - dist / 28f) * (0.35f + 0.65f * facing));
                if (intensity > 0.1f) OnFlashbangDetonated?.Invoke(intensity);
            }
            Destroy(gameObject, 0.1f);
        }

        private void DetonateSmoke()
        {
            smokeActive = true;
            ActiveSmokes.Add(this);

            // 26-ray corridor shaping scan to fit smoke bounds to surrounding geometry
            Vector3 minExt = Vector3.zero, maxExt = Vector3.zero;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (dx == 0 && dy == 0 && dz == 0) continue;
                Vector3 dir = new Vector3(dx, dy, dz).normalized;
                float reach = 3.2f;
                if (Physics.SphereCast(transform.position + Vector3.up * 0.4f, 0.45f, dir, out RaycastHit hit, 3.2f))
                    reach = Mathf.Max(0.8f, hit.distance);
                Vector3 p = dir * reach;
                minExt = Vector3.Min(minExt, p);
                maxExt = Vector3.Max(maxExt, p);
            }
            Vector3 boxSize = new Vector3(
                Mathf.Clamp(maxExt.x - minExt.x, 3.0f, 6.4f),
                Mathf.Clamp(maxExt.y - minExt.y, 2.6f, 4.5f),
                Mathf.Clamp(maxExt.z - minExt.z, 3.0f, 6.4f)
            );

            GameObject volGo = new GameObject("HDRP_VolumetricSmoke");
            volGo.transform.position = transform.position + (minExt + maxExt) * 0.25f + Vector3.up * (boxSize.y * 0.35f);
            smokeFog = volGo.AddComponent<LocalVolumetricFog>();
            smokeFog.parameters.size = boxSize;
            smokeFog.parameters.albedo = new Color(0.74f, 0.76f, 0.80f);
            smokeFog.parameters.meanFreePath = 1.6f;

            SpawnBurst(new Color(0.75f, 0.77f, 0.80f, 0.85f), 42, 2.2f, 11.0f, 2.6f);
            Destroy(volGo, 12.0f);
            Destroy(gameObject, 12.1f);
        }

        public static void CarveBulletHoleInSmokes(Ray ray)
        {
            foreach (var s in ActiveSmokes)
            {
                if (s == null || !s.smokeActive || s.smokeFog == null) continue;
                float dist = Vector3.Cross(ray.direction, s.smokeFog.transform.position - ray.origin).magnitude;
                if (dist < 3.0f)
                {
                    s.StartCoroutine(s.DisperseSmokeTemporarily(1.2f, 4.5f));
                }
            }
        }

        private IEnumerator DisperseSmokeTemporarily(float duration, float mfpTarget = 12f)
        {
            if (smokeFog == null) yield break;
            float orig = 1.6f;
            smokeFog.parameters.meanFreePath = mfpTarget;
            yield return new WaitForSeconds(duration);
            if (smokeFog != null) smokeFog.parameters.meanFreePath = orig;
        }

        private void OnDestroy()
        {
            ActiveSmokes.Remove(this);
        }

        private void SpawnBurst(Color col, int count, float speed, float life, float size)
        {
            GameObject fx = new GameObject("GrenadeFX_" + type);
            fx.transform.position = transform.position;
            var ps = fx.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = life;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = col;
            main.loop = false;
            main.gravityModifier = type == GrenadeType.Smoke ? -0.05f : 0.4f;

            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.35f;

            var rend = fx.GetComponent<ParticleSystemRenderer>();
            Shader unlit = Shader.Find("HDRP/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(unlit);
            if (mat.HasProperty("_UnlitColor")) mat.SetColor("_UnlitColor", col * 2f);
            rend.sharedMaterial = mat;

            Destroy(fx, life + 0.5f);
        }
    }
}
