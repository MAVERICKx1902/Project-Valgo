using UnityEngine;
using UnityEngine.AI;
using Valgo.Map;
using Valgo.Player;
using Valgo.Weapons;

namespace Valgo.AI
{
    public enum BotRole
    {
        EntryFragger,
        Anchor,
        Lurker
    }

    /// <summary>
    /// Cover-evaluating, sound-aware Tactical AI Bot with NavMesh pathfinding,
    /// role-based movement, PID spring aim tracking (0.22s reaction latency),
    /// and supersonic pass-by audio triggering.
    /// </summary>
    [RequireComponent(typeof(TargetDummy))]
    public class TacticalBotController : MonoBehaviour
    {
        public string botName = "BOT_VIPER";
        public BotRole role = BotRole.Anchor;
        public float moveSpeed = 3.8f;
        public float detectRange = 46f;
        public float fireInterval = 0.42f;
        public float bulletDamage = 11f;
        public float reactionDelay = 0.22f;

        private TargetDummy dummy;
        private TacticalPlayerController player;
        private WeaponVFXManager vfx;
        private WeaponAudioManager audioMgr;
        private NavMeshAgent agent;

        private Vector3 spawnPos, patrolTarget, lastHeardPos, lastPos;
        private float nextFireTime, strafeDir = 1f, strafeTimer;
        private float reactionTimer, investigateTimer, walkAnimPhase;
        private Vector3 currentAimDir;
        private bool wasSeeingPlayer = false;
        private int burstRemaining = 0;
        private Transform legL, legR, armL;
        private CoverPoint[] cachedCoverPoints;

        public static int BotMode // 0=Practice, 1=Easy, 2=Normal, 3=Hard
        {
            get => PlayerPrefs.GetInt("BOP_BOT_MODE", 2);
            set { PlayerPrefs.SetInt("BOP_BOT_MODE", Mathf.Clamp(value, 0, 3)); PlayerPrefs.Save(); }
        }

        private void Awake()
        {
            dummy = GetComponent<TargetDummy>();
            agent = GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                agent.speed = moveSpeed;
                agent.angularSpeed = 360f;
            }
            spawnPos = transform.position;
            lastPos = spawnPos;
            currentAimDir = transform.forward;
            legL = FindChildNamed("Leg_L");
            legR = FindChildNamed("Leg_R");
            armL = FindChildNamed("Arm_L");
            PickNewPatrolPoint();
        }

        private Transform FindChildNamed(string targetName)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName) return t;
            }
            return null;
        }

        private void OnEnable() => SoundEventBus.OnSoundEmitted += HandleSound;
        private void OnDisable() => SoundEventBus.OnSoundEmitted -= HandleSound;

        private void Start()
        {
            player = FindFirstObjectByType<TacticalPlayerController>();
            vfx = FindFirstObjectByType<WeaponVFXManager>();
            audioMgr = FindFirstObjectByType<WeaponAudioManager>();
            cachedCoverPoints = FindObjectsByType<CoverPoint>(FindObjectsSortMode.None);
        }

        private void HandleSound(Vector3 origin, float radius, SoundType type)
        {
            if (dummy == null || dummy.IsDead) return;
            if (Vector3.Distance(transform.position, origin) <= radius)
            {
                lastHeardPos = origin;
                investigateTimer = 4.5f;
            }
        }

        public void ResetForNewRound()
        {
            if (dummy != null) dummy.ResetDummy();
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(spawnPos);
            else transform.position = spawnPos;
            transform.rotation = Quaternion.identity;
            lastPos = spawnPos;
            currentAimDir = transform.forward;
            wasSeeingPlayer = false;
            burstRemaining = 0;
            investigateTimer = 0f;
            reactionTimer = 0f;
            gameObject.SetActive(true);
            PickNewPatrolPoint();
        }

        private void PickNewPatrolPoint()
        {
            float range = role == BotRole.Anchor ? 2.8f : 7.5f;
            patrolTarget = spawnPos + new Vector3(Random.Range(-range, range), 0f, Random.Range(-range, range));
        }

        private void Update()
        {
            if (dummy == null || dummy.IsDead || player == null) return;

            // Procedural walk-cycle leg & arm swing
            float movedSpeed = (transform.position - lastPos).magnitude / Mathf.Max(0.0001f, Time.deltaTime);
            lastPos = transform.position;
            if (movedSpeed > 0.2f)
            {
                walkAnimPhase += Time.deltaTime * movedSpeed * 3.4f;
                float swing = Mathf.Sin(walkAnimPhase) * 26f;
                if (legL != null) legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (legR != null) legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (armL != null) armL.localRotation = Quaternion.Euler(-swing * 0.6f, 0f, 0f);
            }
            else
            {
                if (legL != null) legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.identity, Time.deltaTime * 10f);
                if (legR != null) legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.identity, Time.deltaTime * 10f);
                if (armL != null) armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.identity, Time.deltaTime * 10f);
            }

            if (BotMode == 0) return; // Practice mode: stationary range targets

            float diffReaction = BotMode == 1 ? 0.40f : (BotMode == 3 ? 0.12f : reactionDelay);
            float diffFireScale = BotMode == 1 ? 1.45f : (BotMode == 3 ? 0.72f : 1.0f);

            Vector3 eye = transform.position + Vector3.up * 1.55f;
            Vector3 playerEye = player.transform.position + Vector3.up * 1.45f;
            Vector3 toPlayer = playerEye - eye;
            float dist = toPlayer.magnitude;

            bool seesPlayer = dist <= detectRange
                && Physics.Raycast(eye, toPlayer.normalized, out RaycastHit hit, detectRange, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<TacticalPlayerController>() != null;

            // Low-HP Cover Seeking
            if (dummy.currentHealth < dummy.maxHealth * 0.5f && seesPlayer)
            {
                CoverPoint bestCover = FindBestCover(player.transform.position);
                if (bestCover != null)
                {
                    MoveToPoint(bestCover.transform.position, moveSpeed);
                }
            }

            if (seesPlayer)
            {
                if (!wasSeeingPlayer)
                {
                    reactionTimer = diffReaction;
                    wasSeeingPlayer = true;
                }

                // Damped PID/Spring Aim Tracking
                currentAimDir = Vector3.Slerp(currentAimDir, toPlayer.normalized, Time.deltaTime * 8.5f);
                Vector3 flatDir = new Vector3(currentAimDir.x, 0f, currentAimDir.z).normalized;
                if (flatDir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatDir), Time.deltaTime * 10f);

                // Tactical Strafe
                strafeTimer -= Time.deltaTime;
                if (strafeTimer <= 0f)
                {
                    strafeDir = Random.value > 0.5f ? 1f : -1f;
                    strafeTimer = Random.Range(0.7f, 1.4f);
                }
                Vector3 strafeMove = transform.right * (strafeDir * moveSpeed * 0.55f * Time.deltaTime);
                if (!Physics.Raycast(eye, strafeMove.normalized, 0.8f))
                    transform.position += strafeMove;

                if (reactionTimer > 0f)
                {
                    reactionTimer -= Time.deltaTime;
                    return;
                }

                // Burst (>20m) vs Full-Auto (<10m) firing cadence
                if (Time.time >= nextFireTime)
                {
                    if (dist > 20f)
                    {
                        burstRemaining = burstRemaining > 0 ? burstRemaining - 1 : 3;
                        nextFireTime = Time.time + (burstRemaining > 0 ? 0.14f : 0.65f) * diffFireScale;
                    }
                    else
                    {
                        nextFireTime = Time.time + (dist < 10f ? 0.22f : fireInterval) * diffFireScale;
                    }
                    FireAtPlayer(eye, currentAimDir, dist);
                }
            }
            else
            {
                wasSeeingPlayer = false;
                if (investigateTimer > 0f)
                {
                    investigateTimer -= Time.deltaTime;
                    MoveToPoint(lastHeardPos, moveSpeed * 0.85f);
                }
                else
                {
                    if (Vector3.Distance(transform.position, patrolTarget) < 1.2f) PickNewPatrolPoint();
                    MoveToPoint(patrolTarget, moveSpeed * 0.55f);
                }
            }
        }

        private void MoveToPoint(Vector3 target, float speed)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.speed = speed;
                agent.SetDestination(target);
                return;
            }
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.15f)
            {
                Vector3 dir = toTarget.normalized;
                if (!Physics.Raycast(transform.position + Vector3.up, dir, 1.0f))
                {
                    transform.position += dir * (speed * Time.deltaTime);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
                }
                else PickNewPatrolPoint();
            }
        }

        private CoverPoint FindBestCover(Vector3 threatPos)
        {
            if (cachedCoverPoints == null || cachedCoverPoints.Length == 0)
                cachedCoverPoints = FindObjectsByType<CoverPoint>(FindObjectsSortMode.None);

            CoverPoint best = null;
            float bestScore = float.MinValue;
            foreach (var cp in cachedCoverPoints)
            {
                if (cp == null) continue;
                float s = cp.EvaluateScore(transform.position, threatPos);
                if (s > bestScore) { bestScore = s; best = cp; }
            }
            return best;
        }

        private void FireAtPlayer(Vector3 eye, Vector3 dir, float dist)
        {
            float spread = dist > 20f ? 0.045f : 0.07f;
            Vector3 spreadDir = (dir + Random.insideUnitSphere * spread).normalized;
            Vector3 muzzle = eye + transform.forward * 0.45f;

            if (Physics.Raycast(muzzle, spreadDir, out RaycastHit hit, detectRange, ~0, QueryTriggerInteraction.Ignore))
            {
                if (vfx != null) vfx.SpawnTracer(muzzle, hit.point);
                var hitPlayer = hit.collider.GetComponentInParent<TacticalPlayerController>();
                if (hitPlayer != null)
                {
                    float dmgScale = BotMode == 1 ? 0.6f : (BotMode == 3 ? 1.35f : 1.0f);
                    hitPlayer.TakeDamage(bulletDamage * dmgScale, 0.72f, false, transform.position);
                }
                else if (player != null && audioMgr != null)
                {
                    // Supersonic Pass-By Crack if shot passes within 1.8m of player camera
                    Vector3 camPos = player.playerCamera != null ? player.playerCamera.transform.position : player.transform.position + Vector3.up * 1.6f;
                    float closest = Vector3.Cross(spreadDir, camPos - muzzle).magnitude;
                    if (closest < 1.8f) audioMgr.PlaySupersonicCrack();
                }
            }
        }
    }
}
