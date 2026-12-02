using UnityEngine;
using Valgo.Player;
using Valgo.Weapons;
using Valgo.Map;
using Valgo.Rendering;

namespace Valgo.UI
{
    public class EsportsHUD : MonoBehaviour
    {
        public TacticalPlayerController player;
        public WeaponController weapon;
        public GraphicsSettingsController graphicsController;

        private GUIStyle labelStyle;
        private GUIStyle titleStyle;
        private GUIStyle boldStyle;
        private GUIStyle smallStyle;
        private Texture2D whiteTexture;

        private float hitmarkerTimer = 0f;
        private bool lastHitWasHeadshot = false;
        private string lastHitFeed = "";
        private float hitFeedTimer = 0f;

        private void Awake()
        {
            if (player == null) player = FindFirstObjectByType<TacticalPlayerController>();
            if (weapon == null) weapon = FindFirstObjectByType<WeaponController>();
            if (graphicsController == null) graphicsController = FindFirstObjectByType<GraphicsSettingsController>();

            if (weapon != null)
            {
                weapon.OnTargetHit += HandleTargetHit;
            }

            whiteTexture = new Texture2D(1, 1);
            whiteTexture.SetPixel(0, 0, Color.white);
            whiteTexture.Apply();
        }

        private void OnDestroy()
        {
            if (weapon != null) weapon.OnTargetHit -= HandleTargetHit;
        }

        private void HandleTargetHit(bool isHeadshot, float damage, string zone)
        {
            hitmarkerTimer = 0.22f;
            lastHitWasHeadshot = isHeadshot;
            lastHitFeed = isHeadshot
                ? $"HEADSHOT // {zone} (-{Mathf.RoundToInt(damage)})"
                : $"HIT // {zone} (-{Mathf.RoundToInt(damage)})";
            hitFeedTimer = 2.0f;
        }

        private void Update()
        {
            if (hitmarkerTimer > 0f) hitmarkerTimer -= Time.deltaTime;
            if (hitFeedTimer > 0f) hitFeedTimer -= Time.deltaTime;
        }

        private void InitStyles()
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                labelStyle.normal.textColor = new Color(0.92f, 0.90f, 0.85f);

                titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                titleStyle.normal.textColor = new Color(0.96f, 0.78f, 0.28f);

                boldStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 24,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleRight
                };
                boldStyle.normal.textColor = Color.white;

                smallStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Normal,
                    alignment = TextAnchor.MiddleLeft
                };
                smallStyle.normal.textColor = new Color(0.65f, 0.72f, 0.80f);
            }
        }

        private TacticalMenuManager menuManager;
        private RadialBuyMenu buyMenu;
        private BOPCanvasHUD canvasHud;

        private void OnGUI()
        {
            if (menuManager == null) menuManager = FindFirstObjectByType<TacticalMenuManager>();
            if (menuManager != null && menuManager.currentState != GameMenuState.Playing) return;

            if (buyMenu == null) buyMenu = FindFirstObjectByType<RadialBuyMenu>();
            if (buyMenu != null && buyMenu.IsOpen) return;

            if (canvasHud == null) canvasHud = FindFirstObjectByType<BOPCanvasHUD>();

            InitStyles();

            float screenW = Screen.width;
            float screenH = Screen.height;

            // Crosshair + Hitmarkers (uGUI BOPCanvasHUD draws all panels/radar/killfeed)
            float cx = screenW * 0.5f;
            float cy = screenH * 0.5f;

            if (weapon != null && weapon.IsScoped)
            {
                float scopeHalf = screenH * 0.42f;
                DrawRect(new Rect(0, 0, cx - scopeHalf, screenH), Color.black);
                DrawRect(new Rect(cx + scopeHalf, 0, screenW - (cx + scopeHalf), screenH), Color.black);
                DrawRect(new Rect(0, 0, screenW, cy - scopeHalf), Color.black);
                DrawRect(new Rect(0, cy + scopeHalf, screenW, screenH - (cy + scopeHalf)), Color.black);
                DrawRect(new Rect(0, cy - 0.5f, screenW, 1.5f), new Color(0f, 0f, 0f, 0.9f));
                DrawRect(new Rect(cx - 0.5f, 0, 1.5f, screenH), new Color(0f, 0f, 0f, 0.9f));
                DrawRect(new Rect(cx - 2f, cy - 2f, 4f, 4f), new Color(1f, 0.25f, 0.2f, 0.95f));
            }
            else
            {
                bool ads = weapon != null && weapon.isAiming;
                Color reticleCol = new Color(0.96f, 0.78f, 0.28f, ads ? 0.65f : 0.9f);
                if (!ads)
                {
                    float spread = weapon != null ? Mathf.Clamp(weapon.CurrentSpreadRad * 900f, 4f, 26f) : 8f;
                    DrawRect(new Rect(cx - 1f, cy - spread - 8f, 2f, 8f), reticleCol);
                    DrawRect(new Rect(cx - 1f, cy + spread, 2f, 8f), reticleCol);
                    DrawRect(new Rect(cx - spread - 8f, cy - 1f, 8f, 2f), reticleCol);
                    DrawRect(new Rect(cx + spread, cy - 1f, 8f, 2f), reticleCol);
                }
                DrawRect(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), reticleCol);
            }

            if (hitmarkerTimer > 0f)
            {
                Color hmCol = lastHitWasHeadshot ? new Color(1f, 0.22f, 0.18f, 0.95f) : Color.white;
                DrawRect(new Rect(cx - 10f, cy - 10f, 6f, 2f), hmCol);
                DrawRect(new Rect(cx + 4f, cy - 10f, 6f, 2f), hmCol);
                DrawRect(new Rect(cx - 10f, cy + 8f, 6f, 2f), hmCol);
                DrawRect(new Rect(cx + 4f, cy + 8f, 6f, 2f), hmCol);
            }
            if (hitFeedTimer > 0f && !string.IsNullOrEmpty(lastHitFeed))
            {
                GUI.Label(new Rect(screenW * 0.5f - 160f, screenH * 0.5f + 42f, 320f, 24f), lastHitFeed, titleStyle);
            }
        }

        private string GetHeadingString(float yaw)
        {
            if (yaw >= 337.5f || yaw < 22.5f) return "N";
            if (yaw >= 22.5f && yaw < 67.5f) return "NE";
            if (yaw >= 67.5f && yaw < 112.5f) return "E";
            if (yaw >= 112.5f && yaw < 157.5f) return "SE";
            if (yaw >= 157.5f && yaw < 202.5f) return "S";
            if (yaw >= 202.5f && yaw < 247.5f) return "SW";
            if (yaw >= 247.5f && yaw < 292.5f) return "W";
            return "NW";
        }

        private void DrawRect(Rect rect, Color col)
        {
            Color old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = old;
        }

        private void DrawRectOutline(Rect rect, Color col, float thickness)
        {
            DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), col);
            DrawRect(new Rect(rect.x, rect.y + rect.height - thickness, rect.width, thickness), col);
            DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), col);
            DrawRect(new Rect(rect.x + rect.width - thickness, rect.y, thickness, rect.height), col);
        }
    }
}
