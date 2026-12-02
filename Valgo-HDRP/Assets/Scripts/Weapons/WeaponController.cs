using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Valgo.AI;
using Valgo.InputSystem;
using Valgo.Map;
using Valgo.Player;

namespace Valgo.Weapons
{
    public enum WeaponType
    {
        AK47 = 0,
        M4A4 = 1,
        AWP = 2,
        Deagle = 3,
        Knife = 4,
        MP5 = 5,
        P90 = 6,
        SPAS12 = 7,
        USPS = 8,
        Karambit = 9
    }

    public enum ReloadStage
    {
        None,
        MagOut,
        MagIn,
        BoltCharge
    }

    [System.Serializable]
    public class WeaponData
    {
        public string displayName;
        public string category;
        public string caliber;
        public string fireMode;
        public float damage;
        public float headshotMultiplier = 4.0f;
        public float armorPenetration = 0.75f;
        public float fireRateRPM;
        public int magazineSize;
        public int maxReserveAmmo;
        public float reloadTime;
        public float recoilPitch;
        public float recoilYaw;
        public float range = 150f;
        public int pelletCount = 1;
        public float spread = 0.004f;
        public float muzzleVelocity = 880f;
        public int price = 2700;
        public bool isAutomatic;
        public bool isSuppressed;
        public bool hasScope;
        public Vector3 viewmodelOffset = new Vector3(0.22f, -0.22f, 0.42f);
        public Vector3 adsOffset = new Vector3(0.0f, -0.16f, 0.35f);
    }

    public class WeaponController : MonoBehaviour
    {
        [Header("Weapon Presets")]
        public WeaponData[] weapons;
        public Transform viewmodelRoot;
        public AdaptiveFPSHands adaptiveHands;
        public Transform[] weaponMeshHolders;
        public Transform[] weaponMuzzlePoints;
        public Light muzzleFlashLight;

        [Header("Hooke's Law Spring Tuning")]
        public float springStiffness = 220f;
        public float springDamping = 22f;
        public float swayAmount = 1.6f;
        public float maxSway = 4.5f;

        [Header("Aiming Down Sights (ADS)")]
        public float adsSpeed = 12f;
        public Camera mainCamera;
        public float normalFov = 75f;
        public float scopedFov = 30f;

        // Runtime Weapon State
        public int currentWeaponIndex = 0;
        public int previousWeaponIndex = 3;
        public int currentAmmo = 30;
        public int reserveAmmo = 90;
        public bool isReloading = false;
        public bool isAiming = false;
        public bool isInspecting = false;
        public ReloadStage currentReloadStage = ReloadStage.None;

        [Header("Throwables")]
        public int fragCount = 1;
        public int flashCount = 1;
        public int smokeCount = 1;
        public int reconCamCount = 1;
        public GrenadeType selectedGrenade = GrenadeType.Frag;

        private readonly int[] savedMagAmmo = new int[10];
        private readonly int[] savedReserveAmmo = new int[10];

        private float nextFireTime = 0f;
        private int burstShotCount = 0;
        private float lastShotTime = 0f;
        private float inspectTimer = 0f;
        private float knifeDrawTimer = 0f;
        private float knifeSlashTimer = 0f;
        private float boltCycleTimer = 0f;
        private Quaternion initialLocalRotation;

        // Spring states (F = -kx - cv)
        private Vector3 springRot, springRotVel;
        private Vector3 springPos, springPosVel;
        private bool holdingGrenadePin = false;
        private LineRenderer trajectoryLine;

        private WeaponVFXManager vfxManager;
        private WeaponAudioManager audioManager;
        private TacticalPlayerController playerController;
        private Coroutine reloadCoroutine;

        public System.Action<bool, float, string> OnTargetHit;
        public bool IsMelee => currentWeaponIndex == 4 || currentWeaponIndex == 9;
        public bool IsScoped => isAiming && CurrentWeapon != null && CurrentWeapon.hasScope;
        public float CurrentSpreadRad { get; private set; }
        public WeaponData CurrentWeapon => (weapons != null && currentWeaponIndex < weapons.Length) ? weapons[currentWeaponIndex] : null;

        private readonly Vector2[] akSprayPattern =
        {
            new Vector2(0f, 1.4f), new Vector2(0.1f, 1.8f), new Vector2(-0.15f, 2.1f),
            new Vector2(0.35f, 2.2f), new Vector2(0.65f, 1.9f), new Vector2(-0.75f, 1.8f),
            new Vector2(-0.95f, 1.6f), new Vector2(0.85f, 1.5f), new Vector2(0.45f, 1.7f)
        };

        public void SetBaseFov(float newFov)
        {
            normalFov = Mathf.Clamp(newFov, 60f, 110f);
            if (mainCamera != null && !isAiming) mainCamera.fieldOfView = normalFov;
        }

        private void Awake()
        {
            SetupDefaultPresets();
            for (int i = 0; i < weapons.Length; i++)
            {
                savedMagAmmo[i] = weapons[i].magazineSize;
                savedReserveAmmo[i] = weapons[i].maxReserveAmmo;
            }

            vfxManager = GetComponent<WeaponVFXManager>() ?? gameObject.AddComponent<WeaponVFXManager>();
            audioManager = GetComponent<WeaponAudioManager>() ?? gameObject.AddComponent<WeaponAudioManager>();
            playerController = GetComponent<TacticalPlayerController>();

            if (viewmodelRoot != null) initialLocalRotation = viewmodelRoot.localRotation;
            if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;

            SetupTrajectoryLine();
            SelectWeapon(0);
        }

        private void SetupTrajectoryLine()
        {
            GameObject lrGo = new GameObject("GrenadeTrajectoryLine");
            lrGo.transform.SetParent(transform, false);
            trajectoryLine = lrGo.AddComponent<LineRenderer>();
            trajectoryLine.startWidth = 0.03f;
            trajectoryLine.endWidth = 0.015f;
            Shader unlit = Shader.Find("HDRP/Unlit") ?? Shader.Find("Unlit/Color");
            var m = new Material(unlit);
            if (m.HasProperty("_UnlitColor")) m.SetColor("_UnlitColor", new Color(0.25f, 0.85f, 1.0f));
            trajectoryLine.sharedMaterial = m;
            trajectoryLine.enabled = false;
        }

        private void SetupDefaultPresets()
        {
            weapons = new WeaponData[10];
            weapons[0] = new WeaponData { displayName = "AK-47", category = "ASSAULT RIFLE // SOVIET", caliber = "7.62X39MM M43", fireMode = "FULL AUTO", damage = 36f, headshotMultiplier = 4.0f, armorPenetration = 0.775f, fireRateRPM = 600f, magazineSize = 30, maxReserveAmmo = 90, reloadTime = 2.4f, recoilPitch = 1.9f, recoilYaw = 0.5f, muzzleVelocity = 880f, price = 2700, isAutomatic = true, viewmodelOffset = new Vector3(0.21f, -0.19f, 0.44f), adsOffset = new Vector3(0.0f, -0.095f, 0.34f) };
            weapons[1] = new WeaponData { displayName = "M4A4", category = "ASSAULT RIFLE // USA", caliber = "5.56X45MM NATO", fireMode = "FULL AUTO", damage = 33f, headshotMultiplier = 3.9f, armorPenetration = 0.70f, fireRateRPM = 666f, magazineSize = 30, maxReserveAmmo = 90, reloadTime = 2.2f, recoilPitch = 1.4f, recoilYaw = 0.35f, muzzleVelocity = 880f, price = 3100, isAutomatic = true, viewmodelOffset = new Vector3(0.20f, -0.18f, 0.42f), adsOffset = new Vector3(0.0f, -0.09f, 0.32f) };
            weapons[2] = new WeaponData { displayName = "AWP MAGNUM", category = "SNIPER RIFLE // UK", caliber = ".338 LAPUA MAG", fireMode = "BOLT ACTION", damage = 115f, headshotMultiplier = 4.0f, armorPenetration = 0.975f, fireRateRPM = 41f, magazineSize = 5, maxReserveAmmo = 30, reloadTime = 3.2f, recoilPitch = 5.2f, recoilYaw = 1.2f, muzzleVelocity = 960f, price = 4750, isAutomatic = false, hasScope = true, viewmodelOffset = new Vector3(0.22f, -0.20f, 0.48f), adsOffset = new Vector3(0.0f, -0.11f, 0.25f) };
            weapons[3] = new WeaponData { displayName = "DESERT EAGLE", category = "SIDEARM // ISRAEL", caliber = ".50 ACTION EXPRESS", fireMode = "SEMI AUTO", damage = 53f, headshotMultiplier = 4.0f, armorPenetration = 0.932f, fireRateRPM = 267f, magazineSize = 7, maxReserveAmmo = 35, reloadTime = 2.0f, recoilPitch = 3.8f, recoilYaw = 0.8f, muzzleVelocity = 620f, price = 700, isAutomatic = false, viewmodelOffset = new Vector3(0.18f, -0.17f, 0.40f), adsOffset = new Vector3(0.0f, -0.085f, 0.32f) };
            weapons[4] = new WeaponData { displayName = "BUTTERFLY KNIFE", category = "MELEE // BALISONG", caliber = "VANILLA CARBON STEEL", fireMode = "SLASH / STAB", damage = 34f, headshotMultiplier = 2.0f, armorPenetration = 0.85f, fireRateRPM = 120f, magazineSize = 1, maxReserveAmmo = 0, reloadTime = 0.5f, recoilPitch = 0.5f, recoilYaw = 0.5f, range = 2.5f, price = 0, isAutomatic = false, viewmodelOffset = new Vector3(0.22f, -0.24f, 0.35f), adsOffset = new Vector3(0.12f, -0.20f, 0.35f) };
            weapons[5] = new WeaponData { displayName = "MP5-SD", category = "SMG // SUPPRESSED", caliber = "9X19MM PARABELLUM", fireMode = "FULL AUTO", damage = 27f, headshotMultiplier = 3.5f, armorPenetration = 0.625f, fireRateRPM = 750f, magazineSize = 30, maxReserveAmmo = 120, reloadTime = 2.1f, recoilPitch = 1.0f, recoilYaw = 0.3f, muzzleVelocity = 640f, price = 1500, isAutomatic = true, isSuppressed = true, viewmodelOffset = new Vector3(0.20f, -0.18f, 0.40f), adsOffset = new Vector3(0.0f, -0.09f, 0.30f) };
            weapons[6] = new WeaponData { displayName = "P90", category = "SMG // BELGIUM", caliber = "5.7X28MM", fireMode = "FULL AUTO", damage = 26f, headshotMultiplier = 3.2f, armorPenetration = 0.69f, fireRateRPM = 857f, magazineSize = 50, maxReserveAmmo = 100, reloadTime = 2.5f, recoilPitch = 1.1f, recoilYaw = 0.4f, muzzleVelocity = 715f, price = 2350, isAutomatic = true, viewmodelOffset = new Vector3(0.20f, -0.19f, 0.40f), adsOffset = new Vector3(0.0f, -0.10f, 0.30f) };
            weapons[7] = new WeaponData { displayName = "SPAS-12", category = "SHOTGUN // ITALY", caliber = "12-GAUGE BUCKSHOT", fireMode = "PUMP ACTION", damage = 18f, pelletCount = 8, spread = 0.045f, headshotMultiplier = 2.2f, armorPenetration = 0.55f, fireRateRPM = 72f, magazineSize = 8, maxReserveAmmo = 32, reloadTime = 2.6f, recoilPitch = 4.2f, recoilYaw = 0.9f, range = 45f, price = 1750, isAutomatic = false, viewmodelOffset = new Vector3(0.21f, -0.19f, 0.44f), adsOffset = new Vector3(0.0f, -0.095f, 0.32f) };
            weapons[8] = new WeaponData { displayName = "USP-S", category = "SIDEARM // SILENCED", caliber = ".45 ACP", fireMode = "SEMI AUTO", damage = 35f, headshotMultiplier = 4.0f, armorPenetration = 0.505f, fireRateRPM = 352f, magazineSize = 12, maxReserveAmmo = 24, reloadTime = 1.8f, recoilPitch = 1.6f, recoilYaw = 0.25f, muzzleVelocity = 580f, price = 200, isAutomatic = false, isSuppressed = true, viewmodelOffset = new Vector3(0.18f, -0.17f, 0.40f), adsOffset = new Vector3(0.0f, -0.085f, 0.32f) };
            weapons[9] = new WeaponData { displayName = "KARAMBIT", category = "MELEE // CURVED BLADE", caliber = "HARDENED TITANIUM", fireMode = "SLASH / STAB", damage = 38f, headshotMultiplier = 2.0f, armorPenetration = 0.85f, fireRateRPM = 125f, magazineSize = 1, maxReserveAmmo = 0, reloadTime = 0.5f, recoilPitch = 0.5f, recoilYaw = 0.5f, range = 2.5f, price = 0, isAutomatic = false, viewmodelOffset = new Vector3(0.22f, -0.22f, 0.36f), adsOffset = new Vector3(0.12f, -0.18f, 0.36f) };
        }

        private void Update()
        {
            HandleWeaponInput();
            UpdateDynamicSpread();
            UpdateTrajectoryPreview();
            HandleSpringViewmodel();
            HandleInspect();
        }

        private void UpdateDynamicSpread()
        {
            float speed = playerController != null ? playerController.CurrentSpeed : 0f;
            bool crouch = playerController != null && playerController.IsCrouching;
            bool air = playerController != null && !playerController.IsGrounded;

            // Valorant-style counter-strafe deadzone: pinpoint spread below 1.35 m/s
            if (speed < 1.35f && !air)
            {
                CurrentSpreadRad = isAiming ? 0.0005f : 0.001f;
            }
            else
            {
                float baseSpd = CurrentWeapon != null ? CurrentWeapon.spread : 0.004f;
                CurrentSpreadRad = (baseSpd + speed * 0.0065f) * (crouch ? 0.6f : 1f) * (air ? 3.0f : 1f);
            }
        }

        private void HandleWeaponInput()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectWeapon(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectWeapon(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectWeapon(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SelectWeapon(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) SelectWeapon(4);
            if (Input.GetKeyDown(KeyCode.Alpha6)) SelectWeapon(5);
            if (Input.GetKeyDown(KeyCode.Alpha7)) SelectWeapon(6);
            if (Input.GetKeyDown(KeyCode.Alpha8)) SelectWeapon(7);
            if (Input.GetKeyDown(KeyCode.Alpha9)) SelectWeapon(8);
            if (Input.GetKeyDown(KeyCode.Alpha0)) SelectWeapon(9);

            if (InputBindingsManager.GetKeyDown(BOPAction.QuickSwitch)) SelectWeapon(previousWeaponIndex);
            if (InputBindingsManager.GetKeyDown(BOPAction.DropWeapon) && !IsMelee) DropCurrentWeapon();

            if (InputBindingsManager.GetKeyDown(BOPAction.CycleGrenade))
                selectedGrenade = (GrenadeType)(((int)selectedGrenade + 1) % 4);

            if (InputBindingsManager.GetKeyDown(BOPAction.Grenade)) holdingGrenadePin = true;
            if (InputBindingsManager.GetKeyUp(BOPAction.Grenade) && holdingGrenadePin)
            {
                holdingGrenadePin = false;
                ThrowActiveGrenade(false);
            }

            // Sub-Tick Deterministic Jump-Throw
            if (InputBindingsManager.GetKeyDown(BOPAction.JumpThrow))
            {
                holdingGrenadePin = false;
                if (playerController != null) playerController.TriggerSubTickJump();
                ThrowActiveGrenade(true);
            }

            isAiming = Input.GetMouseButton(1) && !isReloading && !IsMelee;
            if (mainCamera != null)
            {
                float targetFov = isAiming ? (CurrentWeapon.hasScope ? scopedFov : normalFov - 15f) : normalFov;
                mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, targetFov, Time.deltaTime * adsSpeed);
            }

            bool fireTriggered = CurrentWeapon.isAutomatic ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
            if (fireTriggered && Time.time >= nextFireTime && !isReloading)
            {
                isInspecting = false; // Instant inspect cancel on fire
                if (currentAmmo > 0 || IsMelee) Fire();
                else if (Input.GetMouseButtonDown(0) && reserveAmmo > 0)
                {
                    if (reloadCoroutine != null) StopCoroutine(reloadCoroutine);
                    reloadCoroutine = StartCoroutine(Reload());
                }
            }

            if (InputBindingsManager.GetKeyDown(BOPAction.Reload) && !isReloading && !IsMelee && currentAmmo < CurrentWeapon.magazineSize + 1 && reserveAmmo > 0)
            {
                if (reloadCoroutine != null) StopCoroutine(reloadCoroutine);
                reloadCoroutine = StartCoroutine(Reload());
            }

            if (InputBindingsManager.GetKeyDown(BOPAction.Inspect) && !isReloading && !isAiming)
            {
                isInspecting = true;
                inspectTimer = 2.2f;
                if (IsMelee && audioManager != null) audioManager.PlayKnifeInspect();
            }
        }

        private void Fire()
        {
            float fireInterval = 60f / CurrentWeapon.fireRateRPM;
            nextFireTime = Time.time + fireInterval;

            if (Time.time - lastShotTime > 0.45f) burstShotCount = 0;
            lastShotTime = Time.time;

            if (IsMelee) knifeSlashTimer = 0.28f;
            else currentAmmo--;
            if (currentWeaponIndex == 2) boltCycleTimer = 0.55f; // AWP bolt rack animation

            if (!CurrentWeapon.isSuppressed && !IsMelee)
                SoundEventBus.Broadcast(transform.position, 55f, SoundType.Gunfire);

            // Patterned Spray + Cover Mount 55% recoil reduction
            float mountScale = (playerController != null && playerController.IsMounted) ? 0.45f : (isAiming ? 0.6f : 1.0f);
            Vector2 pat = akSprayPattern[burstShotCount % akSprayPattern.Length];
            burstShotCount++;
            float pitch = (CurrentWeapon.recoilPitch + pat.y * 0.35f) * mountScale;
            float yaw = (pat.x + Random.Range(-CurrentWeapon.recoilYaw, CurrentWeapon.recoilYaw)) * mountScale;

            springRotVel += new Vector3(-pitch * 18f, yaw * 14f, -pitch * 6f);
            springPosVel += new Vector3(0f, 0.04f, -0.35f) * mountScale;

            Transform activeMuzzle = (weaponMuzzlePoints != null && currentWeaponIndex < weaponMuzzlePoints.Length)
                ? weaponMuzzlePoints[currentWeaponIndex] : null;
            Vector3 muzzlePos = activeMuzzle != null ? activeMuzzle.position
                : (muzzleFlashLight != null ? muzzleFlashLight.transform.position : (mainCamera.transform.position + mainCamera.transform.forward * 0.6f));

            if (muzzleFlashLight != null && !IsMelee)
            {
                muzzleFlashLight.transform.position = muzzlePos;
                StartCoroutine(FlashMuzzleLight());
            }
            if (audioManager != null) audioManager.PlayFire(Mathf.Min(currentWeaponIndex, 4));
            if (vfxManager != null && !IsMelee)
                vfxManager.SpawnShotVFX(muzzlePos, viewmodelRoot != null ? viewmodelRoot.position : muzzlePos, mainCamera.transform.right, mainCamera.transform.up, true);

            int pellets = Mathf.Max(1, CurrentWeapon.pelletCount);
            for (int p = 0; p < pellets; p++)
            {
                Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                float effSpread = Mathf.Max(CurrentSpreadRad, CurrentWeapon.spread);
                ray.direction = (ray.direction + Random.insideUnitSphere * effSpread).normalized;
                TacticalGrenade.CarveBulletHoleInSmokes(ray);

                FireBallisticRay(ray, muzzlePos, CurrentWeapon.damage, CurrentWeapon.range, p == 0, true);
            }
        }

        private void FireBallisticRay(Ray ray, Vector3 visualStart, float damagePayload, float maxDist, bool drawTracer, bool allowWallbang)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, maxDist, ~0, QueryTriggerInteraction.Ignore))
            {
                // Apply subtle bullet drop beyond 25m
                if (hit.distance > 25f && !IsMelee)
                {
                    float flightTime = (hit.distance - 25f) / Mathf.Max(100f, CurrentWeapon.muzzleVelocity);
                    float drop = 0.5f * 9.81f * flightTime * flightTime;
                    if (Physics.Raycast(ray.origin, (hit.point - Vector3.up * drop - ray.origin).normalized, out RaycastHit dropHit, maxDist, ~0, QueryTriggerInteraction.Ignore))
                        hit = dropHit;
                }

                if (drawTracer && vfxManager != null && !IsMelee)
                    vfxManager.SpawnTracer(visualStart, hit.point);

                SurfaceType surf = WeaponVFXManager.DetectSurface(hit.collider);

                var barricade = hit.collider.GetComponentInParent<DestructibleBarricade>();
                if (barricade != null) barricade.OnBulletHit(hit.collider, hit.point, IsMelee);

                var target = hit.collider.GetComponentInParent<TargetDummy>();
                if (target != null)
                {
                    bool isHeadshot = hit.collider.CompareTag("Head") || hit.point.y > target.transform.position.y + 1.4f;
                    float finalDamage = isHeadshot ? damagePayload * CurrentWeapon.headshotMultiplier : damagePayload;
                    target.TakeDamage(finalDamage, isHeadshot, hit.point);
                    if (vfxManager != null) vfxManager.SpawnImpact(hit.point, hit.normal, true, SurfaceType.Flesh);
                    if (audioManager != null) audioManager.PlayHitmarker(isHeadshot);
                    OnTargetHit?.Invoke(isHeadshot, finalDamage, target.dummyLocationName);
                }
                else
                {
                    if (vfxManager != null) vfxManager.SpawnImpact(hit.point, hit.normal, false, surf);

                    // Wallbang penetration through thin Wood/Plaster (< 0.45m)
                    if (allowWallbang && !IsMelee && surf == SurfaceType.Wood)
                    {
                        Vector3 probeStart = hit.point + ray.direction * 0.45f;
                        if (!Physics.CheckSphere(probeStart, 0.05f))
                        {
                            Ray exitRay = new Ray(probeStart, ray.direction);
                            FireBallisticRay(exitRay, probeStart, damagePayload * 0.45f, maxDist - hit.distance, false, false);
                        }
                    }
                }
            }
            else if (drawTracer && vfxManager != null && !IsMelee)
            {
                vfxManager.SpawnTracer(visualStart, ray.origin + ray.direction * 65f);
            }
        }

        private void UpdateTrajectoryPreview()
        {
            if (trajectoryLine == null) return;
            trajectoryLine.enabled = holdingGrenadePin;
            if (!holdingGrenadePin || mainCamera == null) return;

            int steps = 26;
            trajectoryLine.positionCount = steps;
            Vector3 pos = mainCamera.transform.position + mainCamera.transform.forward * 0.7f;
            Vector3 vel = (mainCamera.transform.forward * 16f) + Vector3.up * 3.5f;
            float dt = 0.06f;
            int bounces = 0;

            for (int i = 0; i < steps; i++)
            {
                trajectoryLine.SetPosition(i, pos);
                Vector3 nextVel = vel + Physics.gravity * dt;
                Vector3 delta = vel * dt;
                if (bounces < 2 && Physics.SphereCast(pos, 0.07f, delta.normalized, out RaycastHit hit, delta.magnitude))
                {
                    pos = hit.point + hit.normal * 0.08f;
                    vel = Vector3.Reflect(vel, hit.normal) * 0.42f;
                    bounces++;
                }
                else
                {
                    pos += delta;
                    vel = nextVel;
                }
            }
        }

        private void ThrowActiveGrenade(bool includeJumpVel)
        {
            if (selectedGrenade == GrenadeType.Frag && fragCount <= 0) return;
            if (selectedGrenade == GrenadeType.Flashbang && flashCount <= 0) return;
            if (selectedGrenade == GrenadeType.Smoke && smokeCount <= 0) return;
            if (selectedGrenade == GrenadeType.ReconCam && reconCamCount <= 0) return;

            if (selectedGrenade == GrenadeType.Frag) fragCount--;
            else if (selectedGrenade == GrenadeType.Flashbang) flashCount--;
            else if (selectedGrenade == GrenadeType.Smoke) smokeCount--;
            else reconCamCount--;

            GameObject nade = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            nade.name = "Grenade_" + selectedGrenade;
            nade.transform.position = mainCamera.transform.position + mainCamera.transform.forward * 0.7f;
            nade.transform.localScale = Vector3.one * 0.14f;
            var rb = nade.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            Vector3 jumpBoost = includeJumpVel ? Vector3.up * 4.2f : Vector3.zero;
            rb.AddForce((mainCamera.transform.forward * 16f) + Vector3.up * 3.5f + jumpBoost, ForceMode.Impulse);

            var tg = nade.AddComponent<TacticalGrenade>();
            tg.type = selectedGrenade;
        }

        private void DropCurrentWeapon()
        {
            savedMagAmmo[currentWeaponIndex] = currentAmmo;
            savedReserveAmmo[currentWeaponIndex] = reserveAmmo;

            GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            drop.name = "Dropped_" + CurrentWeapon.displayName;
            drop.transform.position = mainCamera.transform.position + mainCamera.transform.forward * 0.9f;
            drop.transform.localScale = new Vector3(0.12f, 0.14f, 0.55f);
            var rb = drop.AddComponent<Rigidbody>();
            rb.AddForce(mainCamera.transform.forward * 5.5f + Vector3.up * 2f, ForceMode.Impulse);
            var col = drop.GetComponent<BoxCollider>();
            col.isTrigger = false;
            var trig = drop.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 1.4f;

            var pickup = drop.AddComponent<DroppedWeaponPickup>();
            pickup.weaponIndex = currentWeaponIndex;
            pickup.ammoInMag = currentAmmo;
            pickup.reserveAmmo = reserveAmmo;

            SelectWeapon(4); // Switch to Butterfly Knife
        }

        public void EquipFromPickup(int index, int mag, int reserve)
        {
            savedMagAmmo[index] = mag;
            savedReserveAmmo[index] = reserve;
            SelectWeapon(index);
        }

        private IEnumerator FlashMuzzleLight()
        {
            muzzleFlashLight.enabled = true;
            yield return new WaitForSeconds(0.04f);
            muzzleFlashLight.enabled = false;
        }

        private IEnumerator Reload()
        {
            isReloading = true;
            isAiming = false;
            if (audioManager != null) audioManager.PlayReload();
            SoundEventBus.Broadcast(transform.position, 18f, SoundType.Reload);

            float t = CurrentWeapon.reloadTime;
            bool tacticalReload = currentAmmo > 0;

            if (currentReloadStage == ReloadStage.None || currentReloadStage == ReloadStage.MagOut)
            {
                currentReloadStage = ReloadStage.MagOut;
                yield return new WaitForSeconds(t * 0.35f);
                currentReloadStage = ReloadStage.MagIn;
                yield return new WaitForSeconds(t * 0.35f);
            }

            if (!tacticalReload)
            {
                currentReloadStage = ReloadStage.BoltCharge;
                yield return new WaitForSeconds(t * 0.30f);
            }

            int maxCap = tacticalReload ? CurrentWeapon.magazineSize + 1 : CurrentWeapon.magazineSize;
            int needed = maxCap - currentAmmo;
            int toLoad = Mathf.Min(needed, reserveAmmo);
            currentAmmo += toLoad;
            reserveAmmo -= toLoad;

            currentReloadStage = ReloadStage.None;
            isReloading = false;
            reloadCoroutine = null;
        }

        public void SelectWeapon(int index)
        {
            if (weapons == null || weapons.Length == 0) SetupDefaultPresets();
            if (index < 0 || index >= weapons.Length) return;
            if (reloadCoroutine != null)
            {
                StopCoroutine(reloadCoroutine);
                reloadCoroutine = null;
            }
            if (index != currentWeaponIndex)
            {
                savedMagAmmo[currentWeaponIndex] = currentAmmo;
                savedReserveAmmo[currentWeaponIndex] = reserveAmmo;
                previousWeaponIndex = currentWeaponIndex;
            }

            currentWeaponIndex = index;
            currentAmmo = savedMagAmmo[index];
            reserveAmmo = savedReserveAmmo[index];
            isReloading = false;
            isInspecting = false;
            currentReloadStage = ReloadStage.None;

            if (adaptiveHands != null) adaptiveHands.ApplyGripForWeapon(currentWeaponIndex);
            if (IsMelee)
            {
                knifeDrawTimer = 0.55f;
                if (audioManager != null) audioManager.PlayKnifeDraw();
            }

            if (weaponMeshHolders != null)
            {
                for (int i = 0; i < weaponMeshHolders.Length; i++)
                {
                    if (weaponMeshHolders[i] != null)
                        weaponMeshHolders[i].gameObject.SetActive(i == currentWeaponIndex);
                }
            }
        }

        private void HandleSpringViewmodel()
        {
            if (viewmodelRoot == null) return;
            viewmodelRoot.gameObject.SetActive(!IsScoped);
            if (IsScoped) return;

            float dt = Time.deltaTime;
            float swayScale = isAiming ? 0.25f : 1.0f;
            float mouseX = Mathf.Clamp(Input.GetAxis("Mouse X") * swayAmount * swayScale, -maxSway, maxSway);
            float mouseY = Mathf.Clamp(Input.GetAxis("Mouse Y") * swayAmount * swayScale, -maxSway, maxSway);
            float strafeRoll = -Input.GetAxisRaw("Horizontal") * 2.5f * swayScale;

            // Hooke's Law Spring integration (F = -kx - cv)
            Vector3 targetRot = new Vector3(-mouseY, mouseX, mouseX * 0.8f + strafeRoll);
            springRotVel += (springStiffness * (targetRot - springRot) - springDamping * springRotVel) * dt;
            springRot += springRotVel * dt;

            // Wall avoidance pushback
            float wallPush = 0f, wallPitch = 0f;
            if (mainCamera != null && Physics.SphereCast(mainCamera.transform.position, 0.08f, mainCamera.transform.forward, out RaycastHit wHit, 0.65f, ~0, QueryTriggerInteraction.Ignore))
            {
                float prox = 1f - Mathf.Clamp01(wHit.distance / 0.65f);
                wallPush = -0.22f * prox;
                wallPitch = 25f * prox;
            }

            Vector3 baseOffset = isAiming ? CurrentWeapon.adsOffset : CurrentWeapon.viewmodelOffset;
            if (playerController != null && playerController.IsTacSprinting)
                baseOffset += new Vector3(0.03f, -0.04f, -0.04f);

            springPosVel += (springStiffness * (Vector3.zero - springPos) - springDamping * springPosVel) * dt;
            springPos += springPosVel * dt;

            viewmodelRoot.localPosition = Vector3.Lerp(viewmodelRoot.localPosition, baseOffset + springPos + new Vector3(0f, 0f, wallPush), dt * adsSpeed);

            Quaternion finalRot = initialLocalRotation * Quaternion.Euler(springRot + new Vector3(wallPitch, 0f, 0f));
            if (playerController != null && playerController.IsTacSprinting)
                finalRot *= Quaternion.Euler(-42f, 15f, -12f);

            // Procedural Reload Animation (MagOut -> MagIn -> BoltCharge)
            if (isReloading)
            {
                if (currentReloadStage == ReloadStage.MagOut)
                {
                    finalRot *= Quaternion.Euler(26f, -14f, 22f);
                    viewmodelRoot.localPosition += new Vector3(-0.04f, -0.07f, 0.02f);
                }
                else if (currentReloadStage == ReloadStage.MagIn)
                {
                    finalRot *= Quaternion.Euler(14f, -6f, 10f);
                    viewmodelRoot.localPosition += new Vector3(-0.01f, -0.02f, 0.01f);
                }
                else if (currentReloadStage == ReloadStage.BoltCharge)
                {
                    finalRot *= Quaternion.Euler(-10f, 12f, -16f);
                    viewmodelRoot.localPosition += new Vector3(0.02f, 0.01f, -0.04f);
                }
            }

            // AWP Bolt-Cycle Animation after firing
            if (boltCycleTimer > 0f)
            {
                boltCycleTimer -= dt;
                float bt = Mathf.Sin(Mathf.Clamp01(boltCycleTimer / 0.55f) * Mathf.PI);
                finalRot *= Quaternion.Euler(-bt * 16f, bt * 20f, -bt * 24f);
            }

            if (IsMelee)
            {
                if (knifeDrawTimer > 0f)
                {
                    knifeDrawTimer -= dt;
                    float t = 1f - Mathf.Clamp01(knifeDrawTimer / 0.55f);
                    finalRot *= Quaternion.Euler(Mathf.Sin(t * Mathf.PI) * -35f, t * 360f, Mathf.Sin(t * Mathf.PI) * 45f);
                }
                if (knifeSlashTimer > 0f)
                {
                    knifeSlashTimer -= dt;
                    float t = Mathf.Sin(Mathf.Clamp01(knifeSlashTimer / 0.28f) * Mathf.PI);
                    finalRot *= Quaternion.Euler(t * 32f, t * -55f, t * 48f);
                    viewmodelRoot.localPosition += new Vector3(-t * 0.08f, -t * 0.03f, t * 0.12f);
                }
            }

            if (isInspecting)
            {
                if (IsMelee)
                {
                    float t = (2.2f - inspectTimer) / 2.2f;
                    finalRot *= Quaternion.Euler(Mathf.Sin(t * Mathf.PI * 4f) * 24f, t * 720f, Mathf.Cos(t * Mathf.PI * 4f) * 35f);
                }
                else
                {
                    float inspectAngle = Mathf.Sin((2.2f - inspectTimer) * 3f) * 28f;
                    finalRot *= Quaternion.Euler(inspectAngle * 0.4f, inspectAngle, -inspectAngle * 0.7f);
                }
            }

            viewmodelRoot.localRotation = Quaternion.Slerp(viewmodelRoot.localRotation, finalRot, dt * 18f);
        }

        private void HandleInspect()
        {
            if (isInspecting)
            {
                inspectTimer -= Time.deltaTime;
                if (inspectTimer <= 0f) isInspecting = false;
            }
        }
    }
}
