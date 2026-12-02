using System.Collections.Generic;
using UnityEngine;
using Valgo.Game;
using Valgo.Player;
using Valgo.Weapons;

namespace Valgo.UI
{
    /// <summary>
    /// Categorized Economy Radial Buy Menu toggled with [B].
    /// Supports 100% Buy-Phase Sell-Back on Right-Click, Kevlar/Helmet, and Recon Cam.
    /// </summary>
    public class RadialBuyMenu : MonoBehaviour
    {
        public WeaponController weaponController;
        public TacticalPlayerController playerController;

        public bool IsOpen { get; private set; } = false;

        private Texture2D whiteTex;
        private GUIStyle titleStyle, itemStyle, subStyle;
        private int activeCategory = 0;
        private readonly string[] catNames = { "RIFLES", "SMG / HEAVY", "PISTOLS", "MELEE & GEAR" };
        private readonly Dictionary<int, int> roundPurchases = new Dictionary<int, int>();

        private readonly int[][] catWeaponIndices =
        {
            new[] { 0, 1, 2 },
            new[] { 5, 6, 7 },
            new[] { 3, 8 },
            new[] { 4, 9 }
        };

        private void Awake()
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            IsOpen = open;
            if (playerController == null) playerController = FindFirstObjectByType<TacticalPlayerController>();
            if (weaponController == null) weaponController = FindFirstObjectByType<WeaponController>();

            if (playerController != null) playerController.enabled = !open;
            if (weaponController != null) weaponController.enabled = !open;

            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        private void InitStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            titleStyle.normal.textColor = new Color(0.96f, 0.78f, 0.28f);

            itemStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            itemStyle.normal.textColor = Color.white;

            subStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleCenter };
            subStyle.normal.textColor = new Color(0.70f, 0.78f, 0.86f);
        }

        private void OnGUI()
        {
            if (!IsOpen) return;
            InitStyles();

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            var rm = RoundManager.Instance;
            int cash = rm != null ? rm.playerCash : 800;
            bool inBuyPhase = rm == null || rm.currentPhase == RoundPhase.BuyPhase;

            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 0.72f));

            float tabW = 132f;
            float totalTabsW = tabW * 4 + 24f;
            for (int c = 0; c < 4; c++)
            {
                Rect tr = new Rect(cx - totalTabsW * 0.5f + c * (tabW + 8f), cy - 275f, tabW, 32f);
                DrawRect(tr, c == activeCategory ? new Color(0.18f, 0.28f, 0.40f, 0.96f) : new Color(0.05f, 0.07f, 0.10f, 0.9f));
                DrawOutline(tr, c == activeCategory ? new Color(0.96f, 0.78f, 0.28f) : new Color(0.25f, 0.75f, 0.95f, 0.4f), 1.5f);
                if (GUI.Button(tr, catNames[c], itemStyle)) activeCategory = c;
            }

            float hub = 152f;
            DrawRect(new Rect(cx - hub * 0.5f, cy - hub * 0.5f, hub, hub), new Color(0.05f, 0.07f, 0.10f, 0.95f));
            DrawOutline(new Rect(cx - hub * 0.5f, cy - hub * 0.5f, hub, hub), new Color(0.96f, 0.78f, 0.28f, 0.85f), 1.5f);
            GUI.Label(new Rect(cx - 72f, cy - 48f, 144f, 24f), "ARMORY", titleStyle);
            GUI.Label(new Rect(cx - 72f, cy - 18f, 144f, 24f), $"CASH: ${cash}", itemStyle);
            GUI.Label(new Rect(cx - 72f, cy + 12f, 144f, 44f), "LMB: BUY\nRMB: REFUND (BUY)\n[B] CLOSE", subStyle);

            int[] indices = catWeaponIndices[activeCategory];
            int itemCount = activeCategory == 3 ? indices.Length + 6 : indices.Length;
            float radius = 198f;

            for (int i = 0; i < itemCount; i++)
            {
                float deg = -90f + i * (360f / itemCount);
                float rad = deg * Mathf.Deg2Rad;
                float wx = cx + Mathf.Cos(rad) * radius;
                float wy = cy + Mathf.Sin(rad) * radius;

                Rect card = new Rect(wx - 76f, wy - 33f, 152f, 66f);
                if (i < indices.Length && weaponController != null)
                {
                    int wIdx = indices[i];
                    var w = weaponController.weapons[wIdx];
                    bool canAfford = cash >= w.price || w.price == 0;
                    bool equipped = weaponController.currentWeaponIndex == wIdx;
                    bool canRefund = inBuyPhase && roundPurchases.ContainsKey(wIdx);

                    DrawRect(card, equipped ? new Color(0.12f, 0.24f, 0.18f, 0.95f) : new Color(0.05f, 0.07f, 0.10f, 0.92f));
                    DrawOutline(card, canAfford ? new Color(0.25f, 0.75f, 0.95f, 0.8f) : new Color(0.75f, 0.22f, 0.22f, 0.8f), 1.5f);
                    GUI.Label(new Rect(card.x + 4, card.y + 6, 144, 20), w.displayName, itemStyle);
                    GUI.Label(new Rect(card.x + 4, card.y + 26, 144, 16), w.caliber, subStyle);
                    GUI.Label(new Rect(card.x + 4, card.y + 42, 144, 16), canRefund ? "RMB REFUND" : (equipped ? "EQUIPPED" : (w.price == 0 ? "FREE" : $"${w.price}")), subStyle);

                    if (Event.current.type == EventType.MouseDown && card.Contains(Event.current.mousePosition))
                    {
                        if (Event.current.button == 0 && canAfford)
                        {
                            if (w.price > 0 && rm != null)
                            {
                                rm.TrySpendCash(w.price);
                                roundPurchases[wIdx] = w.price;
                            }
                            weaponController.SelectWeapon(wIdx);
                            SetOpen(false);
                        }
                        else if (Event.current.button == 1 && canRefund && rm != null)
                        {
                            rm.playerCash = Mathf.Min(16000, rm.playerCash + roundPurchases[wIdx]);
                            roundPurchases.Remove(wIdx);
                            weaponController.SelectWeapon(4);
                        }
                        Event.current.Use();
                    }
                }
                else
                {
                    int gIdx = i - indices.Length;
                    string gName = gIdx switch { 0 => "FRAG", 1 => "FLASH", 2 => "SMOKE", 3 => "RECON CAM", 4 => "KEVLAR VEST", _ => "VEST + HELM" };
                    int gPrice = gIdx switch { 0 => 300, 1 => 200, 2 => 300, 3 => 250, 4 => 650, _ => 1000 };
                    bool canAfford = cash >= gPrice;

                    DrawRect(card, new Color(0.05f, 0.07f, 0.10f, 0.92f));
                    DrawOutline(card, canAfford ? new Color(0.96f, 0.78f, 0.28f, 0.8f) : new Color(0.75f, 0.22f, 0.22f, 0.8f), 1.5f);
                    GUI.Label(new Rect(card.x + 4, card.y + 8, 144, 20), gName, itemStyle);
                    GUI.Label(new Rect(card.x + 4, card.y + 28, 144, 16), gIdx >= 4 ? "ARMOR" : "UTILITY", subStyle);
                    GUI.Label(new Rect(card.x + 4, card.y + 44, 144, 16), $"${gPrice}", subStyle);

                    if (GUI.Button(card, GUIContent.none, GUIStyle.none) && canAfford)
                    {
                        if (rm == null || rm.TrySpendCash(gPrice))
                        {
                            if (gIdx == 0 && weaponController != null) { weaponController.fragCount++; weaponController.selectedGrenade = GrenadeType.Frag; }
                            else if (gIdx == 1 && weaponController != null) { weaponController.flashCount++; weaponController.selectedGrenade = GrenadeType.Flashbang; }
                            else if (gIdx == 2 && weaponController != null) { weaponController.smokeCount++; weaponController.selectedGrenade = GrenadeType.Smoke; }
                            else if (gIdx == 3 && weaponController != null) { weaponController.reconCamCount++; weaponController.selectedGrenade = GrenadeType.ReconCam; }
                            else if (gIdx == 4 && playerController != null) { playerController.armor = playerController.maxArmor; }
                            else if (gIdx == 5 && playerController != null) { playerController.armor = playerController.maxArmor; playerController.hasHelmet = true; }
                        }
                        SetOpen(false);
                    }
                }
            }
        }

        private void DrawRect(Rect rect, Color col)
        {
            Color old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(rect, whiteTex);
            GUI.color = old;
        }

        private void DrawOutline(Rect rect, Color col, float t)
        {
            DrawRect(new Rect(rect.x, rect.y, rect.width, t), col);
            DrawRect(new Rect(rect.x, rect.y + rect.height - t, rect.width, t), col);
            DrawRect(new Rect(rect.x, rect.y, t, rect.height), col);
            DrawRect(new Rect(rect.x + rect.width - t, rect.y, t, rect.height), col);
        }
    }
}
