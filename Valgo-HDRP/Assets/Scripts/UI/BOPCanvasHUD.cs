using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Valgo.AI;
using Valgo.Game;
using Valgo.Map;
using Valgo.Player;
using Valgo.Weapons;

namespace Valgo.UI
{
    /// <summary>
    /// Crisp Unity uGUI Canvas HUD for Project BOP:
    /// Top-Down de_dust2 Minimap Radar + Enemy Blips, Round Timer & Score,
    /// Dynamic Killfeed, Bomb Plant Bar, Directional Damage Indicator,
    /// Tab Scoreboard, Flashbang Whiteout, Vitals/Cash/Weapon/Grenades.
    /// </summary>
    public class BOPCanvasHUD : MonoBehaviour
    {
        public TacticalPlayerController player;
        public WeaponController weapon;

        private Canvas canvas;
        private Text topTimerText, scoreText, zoneText, cashText, hpText, armorText, weaponNameText, ammoText, nadeText, bannerText, killfeedText, mountPromptText, scoreboardText;
        private Image flashOverlay, bombFill, damageArc;
        private RawImage reconCamFeed, radarMapImage;
        private GameObject bombBarObj, reconFeedObj, scoreboardObj;
        private RectTransform radarPlayerDot;
        private readonly List<RectTransform> radarEnemyDots = new List<RectTransform>();

        private bool showReconFeed = false;
        private float flashAlpha = 0f;
        private float damageFlashAlpha = 0f;
        private float damageAngleDeg = 0f;
        private TacticalMenuManager menuManager;
        private RadialBuyMenu buyMenu;
        private TacticalBotController[] cachedBots;

        private void Awake()
        {
            if (player == null) player = FindFirstObjectByType<TacticalPlayerController>();
            if (weapon == null) weapon = FindFirstObjectByType<WeaponController>();
            TacticalGrenade.OnFlashbangDetonated += HandleFlash;
            if (player != null) player.OnDamagedFrom += HandleDamagedFrom;
            BuildCanvasUI();
        }

        private void OnDestroy()
        {
            TacticalGrenade.OnFlashbangDetonated -= HandleFlash;
            if (player != null) player.OnDamagedFrom -= HandleDamagedFrom;
        }

        private void HandleFlash(float intensity) => flashAlpha = Mathf.Max(flashAlpha, intensity);

        private void HandleDamagedFrom(Vector3 attackerPos)
        {
            if (player == null) return;
            Vector3 toAttacker = attackerPos - player.transform.position;
            toAttacker.y = 0f;
            damageAngleDeg = Vector3.SignedAngle(player.transform.forward, toAttacker.normalized, Vector3.up);
            damageFlashAlpha = 0.85f;
        }

        private void BuildCanvasUI()
        {
            GameObject cGo = new GameObject("BOP_uGUI_Canvas");
            cGo.transform.SetParent(transform, false);
            canvas = cGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. Top-Left Top-Down Dust II Minimap Radar
            var radarBg = CreatePanel(cGo.transform, "RadarBG", new Vector2(0, 1), new Vector2(20, -20), new Vector2(188, 188), new Color(0.04f, 0.06f, 0.09f, 0.88f));
            var radarTexGo = new GameObject("RadarTexture");
            radarTexGo.transform.SetParent(radarBg, false);
            var rtMap = radarTexGo.AddComponent<RectTransform>();
            rtMap.anchorMin = Vector2.zero; rtMap.anchorMax = Vector2.one;
            rtMap.offsetMin = new Vector2(4, 4); rtMap.offsetMax = new Vector2(-4, -4);
            radarMapImage = radarTexGo.AddComponent<RawImage>();
            radarMapImage.texture = GenerateDust2RadarTexture(128);

            CreateText(radarBg, "SiteA", new Vector2(138, -125), new Vector2(28, 22), "A", 14, new Color(0.96f, 0.78f, 0.28f), font);
            CreateText(radarBg, "SiteB", new Vector2(25, -128), new Vector2(28, 22), "B", 14, new Color(0.30f, 0.82f, 1.0f), font);
            var dotPanel = CreatePanel(radarBg, "PlayerDot", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), new Color(0.25f, 0.95f, 0.55f, 1f));
            radarPlayerDot = dotPanel.GetComponent<RectTransform>();

            for (int i = 0; i < 6; i++)
            {
                var ed = CreatePanel(radarBg, "EnemyDot_" + i, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8), new Color(1f, 0.28f, 0.22f, 0.95f));
                ed.gameObject.SetActive(false);
                radarEnemyDots.Add(ed.GetComponent<RectTransform>());
            }

            zoneText = CreateText(cGo.transform, "ZoneText", new Vector2(20, -214), new Vector2(260, 24), "T SPAWN", 13, new Color(0.96f, 0.78f, 0.28f), font, TextAnchor.MiddleLeft, new Vector2(0, 1));

            // 2. Top-Center Round Timer & Score
            var topCenter = CreatePanel(cGo.transform, "RoundCard", new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(250, 64), new Color(0.04f, 0.06f, 0.09f, 0.85f));
            topTimerText = CreateText(topCenter, "Timer", new Vector2(0, -10), new Vector2(230, 26), "01:55", 22, Color.white, font, TextAnchor.MiddleCenter, new Vector2(0.5f, 1));
            scoreText = CreateText(topCenter, "Score", new Vector2(0, -36), new Vector2(230, 22), "YOU 0  :  0 BOTS", 13, new Color(0.96f, 0.78f, 0.28f), font, TextAnchor.MiddleCenter, new Vector2(0.5f, 1));

            // 3. Top-Right Dynamic Killfeed
            killfeedText = CreateText(cGo.transform, "Killfeed", new Vector2(-20, -20), new Vector2(440, 140), "", 13, Color.white, font, TextAnchor.UpperRight, new Vector2(1, 1));

            // 4. Center Round Banner & Bomb Progress
            bannerText = CreateText(cGo.transform, "RoundBanner", new Vector2(0, 140), new Vector2(720, 44), "", 22, new Color(0.96f, 0.78f, 0.28f), font, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            var bombPanel = CreatePanel(cGo.transform, "BombBar", new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(260, 18), new Color(0.05f, 0.06f, 0.08f, 0.9f));
            bombBarObj = bombPanel.gameObject;
            var fillPanel = CreatePanel(bombPanel, "Fill", new Vector2(0, 0.5f), Vector2.zero, new Vector2(260, 14), new Color(0.96f, 0.78f, 0.28f, 1f));
            bombFill = fillPanel.GetComponent<Image>();
            bombFill.type = Image.Type.Filled;
            bombFill.fillMethod = Image.FillMethod.Horizontal;
            bombBarObj.SetActive(false);

            // 5. Bottom-Left Vitals & Cash
            var vitals = CreatePanel(cGo.transform, "VitalsCard", new Vector2(0, 0), new Vector2(24, 24), new Vector2(280, 88), new Color(0.04f, 0.06f, 0.09f, 0.85f));
            hpText = CreateText(vitals, "HP", new Vector2(16, 46), new Vector2(110, 32), "+ 100", 24, new Color(0.25f, 0.90f, 0.50f), font, TextAnchor.MiddleLeft, new Vector2(0, 0));
            armorText = CreateText(vitals, "ARMOR", new Vector2(130, 46), new Vector2(110, 32), "A 100", 20, new Color(0.30f, 0.78f, 0.98f), font, TextAnchor.MiddleLeft, new Vector2(0, 0));
            cashText = CreateText(vitals, "CASH", new Vector2(16, 12), new Vector2(240, 26), "$800 // [B] ARMORY", 15, new Color(0.96f, 0.78f, 0.28f), font, TextAnchor.MiddleLeft, new Vector2(0, 0));

            // 6. Bottom-Right Weapon & Grenades
            var weapCard = CreatePanel(cGo.transform, "WeaponCard", new Vector2(1, 0), new Vector2(-24, 24), new Vector2(340, 88), new Color(0.04f, 0.06f, 0.09f, 0.85f));
            weaponNameText = CreateText(weapCard, "WName", new Vector2(16, 48), new Vector2(200, 28), "AK-47", 18, new Color(0.96f, 0.78f, 0.28f), font, TextAnchor.MiddleLeft, new Vector2(0, 0));
            nadeText = CreateText(weapCard, "Nades", new Vector2(16, 14), new Vector2(200, 24), "[G] FRAG x1", 12, new Color(0.75f, 0.82f, 0.90f), font, TextAnchor.MiddleLeft, new Vector2(0, 0));
            ammoText = CreateText(weapCard, "Ammo", new Vector2(-16, 28), new Vector2(130, 40), "30 / 90", 24, Color.white, font, TextAnchor.MiddleRight, new Vector2(1, 0));

            // 7. Mount Prompt, Recon Cam PIP & Directional Damage Indicator
            mountPromptText = CreateText(cGo.transform, "MountPrompt", new Vector2(0, -130), new Vector2(280, 26), "", 13, new Color(0.96f, 0.78f, 0.28f), font, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            var reconGo = CreatePanel(cGo.transform, "ReconFeed", new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(240, 140), new Color(0.05f, 0.1f, 0.08f, 0.9f));
            reconFeedObj = reconGo.gameObject;
            DestroyImmediate(reconGo.GetComponent<Image>());
            reconCamFeed = reconGo.gameObject.AddComponent<RawImage>();
            reconCamFeed.color = new Color(0.7f, 1.0f, 0.8f, 0.92f);
            reconFeedObj.SetActive(false);

            var dmgPivot = CreatePanel(cGo.transform, "DamageArc", new Vector2(0.5f, 0.5f), new Vector2(0, 95), new Vector2(64, 14), new Color(1f, 0.18f, 0.15f, 0f));
            damageArc = dmgPivot.GetComponent<Image>();

            // 8. Tab Scoreboard
            var sbPanel = CreatePanel(cGo.transform, "Scoreboard", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 320), new Color(0.04f, 0.06f, 0.09f, 0.94f));
            scoreboardObj = sbPanel.gameObject;
            scoreboardText = CreateText(sbPanel, "SBText", new Vector2(20, -20), new Vector2(520, 280), "", 14, Color.white, font, TextAnchor.UpperLeft, new Vector2(0, 1));
            scoreboardObj.SetActive(false);

            // 9. Flashbang Whiteout Overlay
            var flashGo = CreatePanel(cGo.transform, "FlashOverlay", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2200, 1400), new Color(1, 1, 1, 0));
            flashOverlay = flashGo.GetComponent<Image>();
            flashOverlay.raycastTarget = false;
        }

        private void Update()
        {
            if (menuManager == null) menuManager = FindFirstObjectByType<TacticalMenuManager>();
            if (buyMenu == null) buyMenu = FindFirstObjectByType<RadialBuyMenu>();

            bool showHud = (menuManager == null || menuManager.currentState == GameMenuState.Playing) && (buyMenu == null || !buyMenu.IsOpen);
            if (canvas != null) canvas.enabled = showHud;
            if (!showHud) return;

            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.Max(0f, flashAlpha - Time.deltaTime * 0.45f);
                flashOverlay.color = new Color(1f, 1f, 1f, flashAlpha);
            }

            if (damageFlashAlpha > 0f && damageArc != null)
            {
                damageFlashAlpha = Mathf.Max(0f, damageFlashAlpha - Time.deltaTime * 1.4f);
                damageArc.color = new Color(1f, 0.18f, 0.15f, damageFlashAlpha);
                float rad = damageAngleDeg * Mathf.Deg2Rad;
                damageArc.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(rad) * 110f, Mathf.Cos(rad) * 110f);
                damageArc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -damageAngleDeg);
            }

            if (player != null)
            {
                hpText.text = $"+ {Mathf.RoundToInt(player.health)}";
                armorText.text = $"A {Mathf.RoundToInt(player.armor)}";
                zoneText.text = Dust2LevelBuilder.GetDust2ZoneName(player.transform.position);
                if (mountPromptText != null)
                {
                    if (player.IsMounted) mountPromptText.text = "[MOUNTED // -55% RECOIL]";
                    else if (player.CanMountCover) mountPromptText.text = $"[{Valgo.InputSystem.InputBindingsManager.GetBinding(Valgo.InputSystem.BOPAction.MountWeapon)}] MOUNT COVER";
                    else mountPromptText.text = "";
                }

                if (radarPlayerDot != null)
                {
                    radarPlayerDot.anchoredPosition = WorldToRadar(player.transform.position);
                    radarPlayerDot.localRotation = Quaternion.Euler(0f, 0f, -player.CameraYaw);
                }
            }

            if (Valgo.InputSystem.InputBindingsManager.GetKeyDown(Valgo.InputSystem.BOPAction.ReconCam) && TacticalGrenade.ActiveReconCamera != null)
            {
                showReconFeed = !showReconFeed;
                TacticalGrenade.ActiveReconCamera.enabled = showReconFeed;
            }
            if (reconFeedObj != null)
            {
                bool activeCam = showReconFeed && TacticalGrenade.ActiveReconCamera != null && TacticalGrenade.ReconRenderTexture != null;
                reconFeedObj.SetActive(activeCam);
                if (activeCam) reconCamFeed.texture = TacticalGrenade.ReconRenderTexture;
            }

            if (weapon != null && weapon.CurrentWeapon != null)
            {
                weaponNameText.text = weapon.CurrentWeapon.displayName;
                ammoText.text = weapon.IsMelee ? "READY" : $"{weapon.currentAmmo} / {weapon.reserveAmmo}";
                int gCount = weapon.selectedGrenade switch
                {
                    GrenadeType.Frag => weapon.fragCount,
                    GrenadeType.Flashbang => weapon.flashCount,
                    GrenadeType.Smoke => weapon.smokeCount,
                    _ => weapon.reconCamCount
                };
                nadeText.text = $"[{Valgo.InputSystem.InputBindingsManager.GetBinding(Valgo.InputSystem.BOPAction.Grenade)}] {weapon.selectedGrenade.ToString().ToUpper()} x{gCount}";
            }

            var rm = RoundManager.Instance;
            if (rm != null)
            {
                int mins = Mathf.Max(0, Mathf.FloorToInt(rm.phaseTimer / 60f));
                int secs = Mathf.Max(0, Mathf.FloorToInt(rm.phaseTimer % 60f));
                topTimerText.text = rm.currentPhase == RoundPhase.BombPlanted ? $"BOMB {secs:D2}s" : $"{mins:D2}:{secs:D2}";
                scoreText.text = $"YOU {rm.playerScore}  :  {rm.botScore} BOTS";
                cashText.text = $"${rm.playerCash} // [{Valgo.InputSystem.InputBindingsManager.GetBinding(Valgo.InputSystem.BOPAction.BuyMenu)}] ARMORY";
                bannerText.text = !string.IsNullOrEmpty(rm.killstreakBanner) ? rm.killstreakBanner : rm.roundBannerText;

                bombBarObj.SetActive(rm.bombPlantProgress > 0.01f);
                if (bombBarObj.activeSelf) bombFill.fillAmount = rm.bombPlantProgress;

                System.Text.StringBuilder kf = new System.Text.StringBuilder();
                foreach (var entry in rm.killFeed)
                    kf.AppendLine($"{entry.killer} [{entry.weapon}{(entry.headshot ? " HS" : "")}] {entry.victim}");
                killfeedText.text = kf.ToString();

                // Update Radar Enemy Blips (cached array eliminates per-frame scene scans)
                if (cachedBots == null || cachedBots.Length == 0)
                    cachedBots = FindObjectsByType<TacticalBotController>(FindObjectsSortMode.None);
                var bots = cachedBots;
                for (int i = 0; i < radarEnemyDots.Count; i++)
                {
                    if (i < bots.Length)
                    {
                        var td = bots[i].GetComponent<TargetDummy>();
                        bool showDot = td != null && !td.IsDead && (rm.uavTimer > 0f || (player != null && Vector3.Distance(player.transform.position, bots[i].transform.position) < 22f));
                        radarEnemyDots[i].gameObject.SetActive(showDot);
                        if (showDot) radarEnemyDots[i].anchoredPosition = WorldToRadar(bots[i].transform.position);
                    }
                    else radarEnemyDots[i].gameObject.SetActive(false);
                }

                // Tab Scoreboard
                bool tabHeld = Input.GetKey(KeyCode.Tab);
                scoreboardObj.SetActive(tabHeld);
                if (tabHeld)
                {
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    sb.AppendLine($"PROJECT BOP // DE_DUST2 // ROUND {rm.currentRound}");
                    sb.AppendLine($"SCORE: YOU {rm.playerScore}  -  {rm.botScore} BOTS\n");
                    sb.AppendLine($"YOU          | STREAK: {rm.killStreakCount} | CASH: ${rm.playerCash} | HP: {Mathf.RoundToInt(player != null ? player.health : 100)}");
                    sb.AppendLine("--------------------------------------------------");
                    foreach (var b in bots)
                    {
                        var td = b.GetComponent<TargetDummy>();
                        string status = (td != null && td.IsDead) ? "ELIMINATED" : $"ALIVE ({Mathf.RoundToInt(td.currentHealth)} HP)";
                        sb.AppendLine($"{b.botName,-22} | {b.role,-12} | {status}");
                    }
                    scoreboardText.text = sb.ToString();
                }
            }
        }

        private Vector2 WorldToRadar(Vector3 worldPos)
        {
            float rx = Mathf.Clamp(worldPos.x / 46f, -1f, 1f) * 82f;
            float ry = Mathf.Clamp(-worldPos.z / 58f, -1f, 1f) * 82f;
            return new Vector2(rx, ry);
        }

        private Texture2D GenerateDust2RadarTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color bg = new Color(0.05f, 0.08f, 0.12f, 1f);
            Color lane = new Color(0.24f, 0.28f, 0.34f, 1f);
            Color site = new Color(0.45f, 0.38f, 0.22f, 1f);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float wx = ((x / (float)size) * 2f - 1f) * 46f;
                float wz = -((y / (float)size) * 2f - 1f) * 58f;
                Color c = bg;
                if (Mathf.Abs(wx) < 15 && wz > 32 && wz < 56) c = lane; // T Spawn
                if (wx > 16 && wx < 34 && wz > -24 && wz < 42) c = lane; // Long A
                if (wx > -8 && wx < 8 && wz > -26 && wz < 32) c = lane; // Mid / CT
                if (wx > -37 && wx < -20 && wz > -26 && wz < 32) c = lane; // B Tunnels / B
                if (wx > 15 && wx < 29 && wz < -10 && wz > -24) c = site; // A Site
                if (wx < -21 && wx > -36 && wz < -11 && wz > -26) c = site; // B Site
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }

        private Transform CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = col; img.raycastTarget = false;
            return go.transform;
        }

        private Text CreateText(Transform parent, string name, Vector2 pos, Vector2 size, string content, int fontSize, Color col, Font font, TextAnchor align = TextAnchor.MiddleLeft, Vector2? anchor = null)
        {
            Vector2 a = anchor ?? new Vector2(0, 1);
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = a; rt.anchorMax = a; rt.pivot = a;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var txt = go.AddComponent<Text>();
            txt.font = font; txt.fontSize = fontSize; txt.color = col; txt.alignment = align;
            txt.text = content; txt.raycastTarget = false;
            return txt;
        }
    }
}
