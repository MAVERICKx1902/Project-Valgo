using System.Collections.Generic;
using UnityEngine;
using Valgo.AI;
using Valgo.InputSystem;
using Valgo.Map;
using Valgo.Player;
using Valgo.Weapons;

namespace Valgo.Game
{
    public enum RoundPhase
    {
        BuyPhase,
        Live,
        BombPlanted,
        RoundEnd
    }

    public struct KillFeedEntry
    {
        public string killer;
        public string weapon;
        public string victim;
        public bool headshot;
        public float expireTime;
    }

    /// <summary>
    /// Manages Project BOP's tactical round loop: Buy Phase, Live Round, Bomb Plant/Defuse (E),
    /// Cash Economy, Team Score, and Killfeed.
    /// </summary>
    public class RoundManager : MonoBehaviour
    {
        public static RoundManager Instance { get; private set; }

        public RoundPhase currentPhase = RoundPhase.BuyPhase;
        public int playerScore = 0;
        public int botScore = 0;
        public int currentRound = 1;
        public int playerCash = 800;
        public float phaseTimer = 10f;
        public float bombPlantProgress = 0f;
        public string activeBombSite = "";
        public string roundBannerText = "";

        // Arcade Killstreaks
        public int killStreakCount = 0;
        public float uavTimer = 0f;
        public string killstreakBanner = "";
        private float killstreakBannerTimer = 0f;

        public readonly List<KillFeedEntry> killFeed = new List<KillFeedEntry>();

        private readonly Vector3 siteAPos = new Vector3(22f, 1.8f, -17f);
        private readonly Vector3 siteBPos = new Vector3(-29f, 1.4f, -19f);
        private TacticalPlayerController player;
        private WeaponController weapon;
        private TargetDummy[] cachedDummies;
        private TacticalBotController[] cachedBots;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            player = FindFirstObjectByType<TacticalPlayerController>();
            weapon = FindFirstObjectByType<WeaponController>();
            StartNewRound();
        }

        public void StartNewRound()
        {
            currentPhase = RoundPhase.BuyPhase;
            phaseTimer = 10f;
            bombPlantProgress = 0f;
            uavTimer = 0f;
            activeBombSite = "";
            roundBannerText = $"ROUND {currentRound} // BUY PHASE [{InputBindingsManager.GetBinding(BOPAction.BuyMenu)}]";

            if (player != null)
            {
                player.health = player.maxHealth;
                player.armor = player.maxArmor;
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(0f, 2.5f, 44f);
                if (cc != null) cc.enabled = true;
            }

            if (cachedBots == null || cachedBots.Length == 0)
                cachedBots = FindObjectsByType<TacticalBotController>(FindObjectsSortMode.None);
            foreach (var bot in cachedBots)
            {
                if (bot != null) bot.ResetForNewRound();
            }
            cachedDummies = FindObjectsByType<TargetDummy>(FindObjectsSortMode.None);
        }

        public bool TrySpendCash(int amount)
        {
            if (playerCash < amount) return false;
            playerCash -= amount;
            return true;
        }

        public void RegisterKill(string killer, string weaponName, string victim, bool headshot)
        {
            killFeed.Add(new KillFeedEntry
            {
                killer = killer,
                weapon = weaponName,
                victim = victim,
                headshot = headshot,
                expireTime = Time.time + 5.0f
            });
            if (killFeed.Count > 5) killFeed.RemoveAt(0);

            if (killer == "YOU")
            {
                playerCash = Mathf.Min(16000, playerCash + 300);
                killStreakCount++;
                if (InputBindingsManager.ArcadeKillstreaksEnabled) CheckKillstreaks();
            }
        }

        private void CheckKillstreaks()
        {
            if (killStreakCount == 3)
            {
                uavTimer = 15f;
                killstreakBanner = "3 KILLS // UAV RECON RADAR ACTIVE (15s)";
                killstreakBannerTimer = 4f;
            }
            else if (killStreakCount == 5 && player != null)
            {
                player.armor = player.maxArmor;
                player.hasHelmet = true;
                if (weapon != null) weapon.fragCount++;
                killstreakBanner = "5 KILLS // ARMOR & SATCHEL DROP (+ARMOR +FRAG)";
                killstreakBannerTimer = 4f;
            }
            else if (killStreakCount >= 7 && killStreakCount % 7 == 0)
            {
                killstreakBanner = "7 KILLS // PRECISION MORTAR STRIKE INBOUND!";
                killstreakBannerTimer = 4f;
                foreach (var bot in FindObjectsByType<TargetDummy>(FindObjectsSortMode.None))
                {
                    if (!bot.IsDead)
                    {
                        bot.TakeDamage(85f, false, bot.transform.position + Vector3.up);
                        break;
                    }
                }
            }
        }

        private void Update()
        {
            // Expire old killfeed entries
            for (int i = killFeed.Count - 1; i >= 0; i--)
            {
                if (Time.time >= killFeed[i].expireTime) killFeed.RemoveAt(i);
            }

            if (uavTimer > 0f) uavTimer -= Time.deltaTime;
            if (killstreakBannerTimer > 0f) killstreakBannerTimer -= Time.deltaTime;
            else killstreakBanner = "";

            phaseTimer -= Time.deltaTime;

            if (currentPhase == RoundPhase.BuyPhase)
            {
                if (phaseTimer <= 0f)
                {
                    currentPhase = RoundPhase.Live;
                    phaseTimer = 115f;
                    roundBannerText = "";
                }
            }
            else if (currentPhase == RoundPhase.Live)
            {
                HandleBombPlant();
                if (player != null && player.health <= 0f)
                {
                    EndRound(false, "ELIMINATED BY BOTS");
                }
                else if (AllBotsEliminated())
                {
                    EndRound(true, "ALL HOSTILES ELIMINATED");
                }
                else if (phaseTimer <= 0f)
                {
                    EndRound(false, "ROUND TIME EXPIRED");
                }
            }
            else if (currentPhase == RoundPhase.BombPlanted)
            {
                if (player != null && player.health <= 0f)
                {
                    EndRound(false, "ELIMINATED");
                }
                else if (phaseTimer <= 0f)
                {
                    EndRound(true, "BOMB DETONATED // VICTORY");
                }
            }
            else if (currentPhase == RoundPhase.RoundEnd)
            {
                if (phaseTimer <= 0f)
                {
                    currentRound++;
                    StartNewRound();
                }
            }
        }

        private void HandleBombPlant()
        {
            if (player == null) return;
            float distA = Vector3.Distance(player.transform.position, siteAPos);
            float distB = Vector3.Distance(player.transform.position, siteBPos);
            bool inSite = distA < 6.5f || distB < 6.5f;

            if (inSite && InputBindingsManager.GetKey(BOPAction.PlantBomb))
            {
                activeBombSite = distA < distB ? "BOMBSITE A" : "BOMBSITE B";
                SoundEventBus.Broadcast(player.transform.position, 22f, SoundType.BombPlant);
                bombPlantProgress += Time.deltaTime / 2.8f;
                if (bombPlantProgress >= 1f)
                {
                    bombPlantProgress = 0f;
                    currentPhase = RoundPhase.BombPlanted;
                    phaseTimer = 40f;
                    roundBannerText = $"BOMB PLANTED AT {activeBombSite}";
                }
            }
            else
            {
                bombPlantProgress = Mathf.Max(0f, bombPlantProgress - Time.deltaTime * 2f);
            }
        }

        private bool AllBotsEliminated()
        {
            if (cachedDummies == null || cachedDummies.Length == 0)
                cachedDummies = FindObjectsByType<TargetDummy>(FindObjectsSortMode.None);
            if (cachedDummies.Length == 0) return false;
            foreach (var d in cachedDummies)
            {
                if (d != null && !d.IsDead) return false;
            }
            return true;
        }

        private void EndRound(bool playerWon, string reason)
        {
            currentPhase = RoundPhase.RoundEnd;
            phaseTimer = 4.5f;
            if (playerWon)
            {
                playerScore++;
                playerCash = Mathf.Min(16000, playerCash + 3250);
                roundBannerText = $"ROUND WON // {reason} (+$3250)";
            }
            else
            {
                botScore++;
                playerCash = Mathf.Min(16000, playerCash + 1900);
                roundBannerText = $"ROUND LOST // {reason} (+$1900)";
            }
        }
    }
}
