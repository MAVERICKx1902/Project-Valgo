using UnityEngine;

namespace Valgo.Weapons
{
    /// <summary>
    /// Synthesizes crisp, zero-dependency spatial audio for Project BOP weapons,
    /// reload clicks, hitmarkers, headshot dinks, and footsteps.
    /// </summary>
    public class WeaponAudioManager : MonoBehaviour
    {
        private AudioSource sfxSource;
        private AudioClip[] gunClips;
        private AudioClip reloadClip;
        private AudioClip hitClip;
        private AudioClip headshotClip;
        private AudioClip footstepClip;
        private AudioClip supersonicCrackClip;
        private AudioClip reconSweepClip;

        private System.Collections.Generic.List<AudioClip> knifeDrawClips = new System.Collections.Generic.List<AudioClip>();
        private System.Collections.Generic.List<AudioClip> knifeInspectClips = new System.Collections.Generic.List<AudioClip>();
        private AudioClip knifeSlashClip;

        private void Awake()
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.spatialBlend = 0f;
            sfxSource.playOnAwake = false;

            gunClips = new AudioClip[5];
            gunClips[0] = CreateGunshotClip("AK47_Shot", 0.22f, 110f, 0.85f);
            gunClips[1] = CreateGunshotClip("M4A4_Shot", 0.18f, 145f, 0.75f);
            gunClips[2] = CreateGunshotClip("AWP_Shot", 0.42f, 75f, 1.0f);
            gunClips[3] = CreateGunshotClip("Deagle_Shot", 0.26f, 130f, 0.92f);
            gunClips[4] = CreateGunshotClip("Knife_Slash", 0.10f, 420f, 0.35f);

            reloadClip = CreateClickClip("Reload_Click", 0.14f, 650f);
            hitClip = CreateClickClip("Hitmarker", 0.06f, 920f);
            headshotClip = CreateClickClip("Headshot_Dink", 0.12f, 1850f);
            footstepClip = CreateGunshotClip("Footstep", 0.07f, 95f, 0.28f);
            supersonicCrackClip = CreateGunshotClip("SupersonicCrack", 0.09f, 2400f, 0.85f);
            reconSweepClip = CreateClickClip("ReconSweep", 0.18f, 1320f);

            // Load real Butterfly Knife WAV clips if present
            AudioClip[] bClips = Resources.LoadAll<AudioClip>("Audio/ButterflyKnife");
            if (bClips != null)
            {
                foreach (var c in bClips)
                {
                    string n = c.name.ToLowerInvariant();
                    if (n.Contains("draw") || n.Contains("deploy")) knifeDrawClips.Add(c);
                    else if (n.Contains("insp") || n.Contains("look")) knifeInspectClips.Add(c);
                    else if (n.Contains("backstab")) knifeSlashClip = c;
                }
                if (knifeSlashClip != null) gunClips[4] = knifeSlashClip;
            }
        }

        public void PlayKnifeDraw()
        {
            if (knifeDrawClips.Count == 0) return;
            sfxSource.pitch = 1.0f;
            sfxSource.PlayOneShot(knifeDrawClips[Random.Range(0, knifeDrawClips.Count)], 0.7f);
        }

        public void PlayKnifeInspect()
        {
            if (knifeInspectClips.Count == 0) return;
            sfxSource.pitch = 1.0f;
            sfxSource.PlayOneShot(knifeInspectClips[Random.Range(0, knifeInspectClips.Count)], 0.7f);
        }

        public void PlayFire(int weaponIndex)
        {
            if (gunClips == null || weaponIndex < 0 || weaponIndex >= gunClips.Length) return;
            sfxSource.pitch = Random.Range(0.96f, 1.04f);
            sfxSource.PlayOneShot(gunClips[weaponIndex], 0.65f);
        }

        public void PlayReload()
        {
            sfxSource.pitch = 1.0f;
            sfxSource.PlayOneShot(reloadClip, 0.5f);
        }

        public void PlayHitmarker(bool headshot)
        {
            sfxSource.pitch = headshot ? 1.15f : 1.0f;
            sfxSource.PlayOneShot(headshot ? headshotClip : hitClip, headshot ? 0.85f : 0.6f);
        }

        public void PlayFootstep()
        {
            sfxSource.pitch = Random.Range(0.88f, 1.12f);
            sfxSource.PlayOneShot(footstepClip, 0.25f);
        }

        public void PlaySupersonicCrack()
        {
            sfxSource.pitch = Random.Range(0.95f, 1.10f);
            sfxSource.PlayOneShot(supersonicCrackClip, 0.6f);
        }

        public void PlayReconSweep()
        {
            sfxSource.pitch = 1.0f;
            sfxSource.PlayOneShot(reconSweepClip, 0.45f);
        }

        private AudioClip CreateGunshotClip(string name, float duration, float baseFreq, float punch)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * (12f / duration) * 0.4f);
                float thump = Mathf.Sin(2f * Mathf.PI * baseFreq * Mathf.Exp(-t * 14f) * t) * Mathf.Exp(-t * 28f);
                float noise = ((float)rng.NextDouble() * 2f - 1f) * env;
                data[i] = Mathf.Clamp((thump * 0.7f + noise * 0.6f) * punch, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateClickClip(string name, float duration, float freq)
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * (25f / duration) * 0.35f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.7f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
