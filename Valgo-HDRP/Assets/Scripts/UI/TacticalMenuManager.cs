using System;
using UnityEngine;
using Valgo.InputSystem;

namespace Valgo.UI
{
    public enum GameMenuState
    {
        MainMenu,
        Playing,
        Paused,
        Settings
    }

    public class TacticalMenuManager : MonoBehaviour
    {
        public GameMenuState currentState = GameMenuState.MainMenu;

        private GameMenuState previousState = GameMenuState.MainMenu;
        private GUIStyle titleStyle, buttonStyle, labelStyle, smallStyle;
        private Texture2D whiteTex;

        private int selectedResolution = 0;
        private readonly string[] resolutions = { "1920x1080 (FHD)", "2560x1440 (2K)", "3840x2160 (4K)", "1280x720 (HD)" };
        private int selectedDlss = 1;
        private readonly string[] dlssModes = { "QUALITY (1.5X BOOST)", "BALANCED (1.7X BOOST)", "PERFORMANCE (2.0X BOOST)", "ULTRA PERFORMANCE", "OFF (NATIVE)" };
        private int selectedQuality = 1;
        private readonly string[] qualityModes = { "COMPETITIVE (MAX FPS)", "BALANCED HDRP", "ULTRA HDRP" };
        private float fov = 75f;
        private bool isFullscreen = true;

        private int settingsTab = 0; // 0 = Display, 1 = Keybinds
        private BOPAction? waitingForRebind = null;
        private Vector2 keybindScroll = Vector2.zero;

        private Valgo.Player.TacticalPlayerController cachedPlayer;
        private Valgo.Weapons.WeaponController cachedWeapon;
        private Valgo.Rendering.GraphicsSettingsController cachedGfx;
        private RadialBuyMenu buyMenu;

        private void Awake()
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();

            cachedPlayer = FindFirstObjectByType<Valgo.Player.TacticalPlayerController>();
            cachedWeapon = FindFirstObjectByType<Valgo.Weapons.WeaponController>();
            cachedGfx = FindFirstObjectByType<Valgo.Rendering.GraphicsSettingsController>();
            buyMenu = GetComponent<RadialBuyMenu>() ?? FindFirstObjectByType<RadialBuyMenu>();
            SyncFromGraphicsController();
            SetState(currentState);
        }

        private void Start()
        {
            SyncFromGraphicsController();
            SetState(currentState);
        }

        private void SyncFromGraphicsController()
        {
            if (cachedGfx == null) cachedGfx = FindFirstObjectByType<Valgo.Rendering.GraphicsSettingsController>();
            if (cachedGfx != null)
            {
                selectedResolution = cachedGfx.ResolutionIndex;
                selectedDlss = cachedGfx.UpscalerIndex;
                selectedQuality = cachedGfx.QualityPreset;
                fov = cachedGfx.FieldOfView;
                isFullscreen = cachedGfx.IsFullscreen;
            }
        }

        private void Update()
        {
            if (waitingForRebind.HasValue)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    waitingForRebind = null;
                    return;
                }
                foreach (KeyCode kc in Enum.GetValues(typeof(KeyCode)))
                {
                    if (kc != KeyCode.None && Input.GetKeyDown(kc))
                    {
                        InputBindingsManager.SetBinding(waitingForRebind.Value, kc);
                        waitingForRebind = null;
                        break;
                    }
                }
                return;
            }

            if (currentState == GameMenuState.Playing && InputBindingsManager.GetKeyDown(BOPAction.BuyMenu))
            {
                if (buyMenu == null) buyMenu = GetComponent<RadialBuyMenu>() ?? FindFirstObjectByType<RadialBuyMenu>();
                if (buyMenu != null) buyMenu.Toggle();
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (buyMenu != null && buyMenu.IsOpen)
                {
                    buyMenu.SetOpen(false);
                    return;
                }
                if (currentState == GameMenuState.Playing) SetState(GameMenuState.Paused);
                else if (currentState == GameMenuState.Paused) SetState(GameMenuState.Playing);
                else if (currentState == GameMenuState.Settings) SaveAndCloseSettings();
            }
        }

        private void SaveAndCloseSettings()
        {
            if (cachedGfx == null) cachedGfx = FindFirstObjectByType<Valgo.Rendering.GraphicsSettingsController>();
            if (cachedGfx != null)
            {
                cachedGfx.ApplyQualityPreset(selectedQuality);
                cachedGfx.ApplyDisplaySettings(selectedResolution, isFullscreen, fov, selectedDlss);
            }
            if (cachedWeapon != null) cachedWeapon.SetBaseFov(fov);
            SetState(previousState);
        }

        private void LateUpdate()
        {
            bool menuOrBuyOpen = (currentState != GameMenuState.Playing) || (buyMenu != null && buyMenu.IsOpen);
            if (menuOrBuyOpen)
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
            }
        }

        public void SetState(GameMenuState newState)
        {
            previousState = currentState;
            currentState = newState;
            bool isPlaying = currentState == GameMenuState.Playing;

            if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<Valgo.Player.TacticalPlayerController>();
            if (cachedWeapon == null) cachedWeapon = FindFirstObjectByType<Valgo.Weapons.WeaponController>();

            if (cachedPlayer != null) cachedPlayer.enabled = isPlaying;
            if (cachedWeapon != null) cachedWeapon.enabled = isPlaying;

            if (isPlaying)
            {
                Time.timeScale = 1.0f;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                // Pause world simulation & AI during MainMenu, Paused, and Settings
                Time.timeScale = 0.0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void InitStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            titleStyle.normal.textColor = new Color(0.96f, 0.78f, 0.28f);

            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            buttonStyle.normal.textColor = new Color(0.92f, 0.90f, 0.85f);

            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft };
            labelStyle.normal.textColor = new Color(0.85f, 0.82f, 0.75f);

            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            smallStyle.normal.textColor = new Color(0.65f, 0.78f, 0.90f);
        }

        private void OnGUI()
        {
            InitStyles();
            if (currentState == GameMenuState.Playing) return;

            float screenW = Screen.width, screenH = Screen.height;
            DrawRect(new Rect(0, 0, screenW, screenH), new Color(0.02f, 0.02f, 0.03f, 0.78f));

            if (currentState == GameMenuState.MainMenu) DrawMainMenu(screenW, screenH);
            else if (currentState == GameMenuState.Paused) DrawPauseMenu(screenW, screenH);
            else if (currentState == GameMenuState.Settings) DrawSettingsMenu(screenW, screenH);
        }

        private void DrawMainMenu(float w, float h)
        {
            float dockW = 350f, dockH = h - 60f;
            DrawRect(new Rect(30, 30, dockW, dockH), new Color(0.04f, 0.05f, 0.07f, 0.92f));
            DrawRectOutline(new Rect(30, 30, dockW, dockH), new Color(0.25f, 0.75f, 0.95f, 0.6f), 1.5f);

            GUI.Label(new Rect(45, 50, dockW - 30, 32), "PROJECT BOP", titleStyle);
            GUI.Label(new Rect(45, 82, dockW - 30, 20), "// INTERROGATION ARMORY // UNITY 6 HDRP", smallStyle);

            float btnY = 130f, btnH = 42f, gap = 12f;
            if (GUI.Button(new Rect(50, btnY, dockW - 40, btnH), "[ > ] DEPLOY MISSION (DE_DUST2)", buttonStyle)) SetState(GameMenuState.Playing);
            btnY += btnH + gap;
            if (GUI.Button(new Rect(50, btnY, dockW - 40, btnH), "[ S ] SETTINGS & KEYBINDS", buttonStyle)) SetState(GameMenuState.Settings);
            btnY += btnH + gap;
            if (GUI.Button(new Rect(50, btnY, dockW - 40, btnH), "[ X ] QUIT TO DESKTOP", buttonStyle)) Application.Quit();

            float cardW = 400f, cardH = 260f, cardX = w - cardW - 40f, cardY = 40f;
            DrawRect(new Rect(cardX, cardY, cardW, cardH), new Color(0.04f, 0.05f, 0.07f, 0.90f));
            DrawRectOutline(new Rect(cardX, cardY, cardW, cardH), new Color(0.96f, 0.78f, 0.28f, 0.6f), 1.5f);
            GUI.Label(new Rect(cardX + 20, cardY + 16, cardW - 40, 24), "// ACTIVE MISSION BRIEFING //", titleStyle);
            GUI.Label(new Rect(cardX + 20, cardY + 52, cardW - 40, 18), "THEATER: DE_DUST2 (POLY HAVEN HDRP)", labelStyle);
            GUI.Label(new Rect(cardX + 20, cardY + 74, cardW - 40, 18), "KINEMATICS: 128-TICK SUB-TICK + WALL-RUN + DIVE", labelStyle);
            GUI.Label(new Rect(cardX + 20, cardY + 96, cardW - 40, 18), "BALLISTICS: SPRING RECOIL + WALLBANG + DROP", labelStyle);
            GUI.Label(new Rect(cardX + 20, cardY + 118, cardW - 40, 18), "UTILITY: VOLUMETRIC SMOKE + RECON CAM + PINGS", labelStyle);
            GUI.Label(new Rect(cardX + 20, cardY + 140, cardW - 40, 18), "ARSENAL: 10 WEAPONS + KEVLAR + KILLSTREAKS", labelStyle);
            GUI.Label(new Rect(cardX + 20, cardY + 162, cardW - 40, 18), "CONTROLS: FULLY REBINDABLE IN SETTINGS", smallStyle);
        }

        private void DrawPauseMenu(float w, float h)
        {
            float panelW = 340f, panelH = 280f;
            float panelX = w * 0.5f - panelW * 0.5f, panelY = h * 0.5f - panelH * 0.5f;
            DrawRect(new Rect(panelX, panelY, panelW, panelH), new Color(0.04f, 0.05f, 0.07f, 0.94f));
            DrawRectOutline(new Rect(panelX, panelY, panelW, panelH), new Color(0.96f, 0.78f, 0.28f, 0.7f), 1.5f);

            GUI.Label(new Rect(panelX, panelY + 16, panelW, 28), "// TACTICAL PAUSE //", titleStyle);
            float btnY = panelY + 60f, btnH = 38f, gap = 10f;
            if (GUI.Button(new Rect(panelX + 30, btnY, panelW - 60, btnH), "[ > ] RESUME MISSION", buttonStyle)) SetState(GameMenuState.Playing);
            btnY += btnH + gap;
            if (GUI.Button(new Rect(panelX + 30, btnY, panelW - 60, btnH), "[ S ] SETTINGS & KEYBINDS", buttonStyle)) SetState(GameMenuState.Settings);
            btnY += btnH + gap;
            if (GUI.Button(new Rect(panelX + 30, btnY, panelW - 60, btnH), "[ M ] MAIN MENU", buttonStyle)) SetState(GameMenuState.MainMenu);
            btnY += btnH + gap;
            if (GUI.Button(new Rect(panelX + 30, btnY, panelW - 60, btnH), "[ X ] QUIT GAME", buttonStyle)) Application.Quit();
        }

        private void DrawSettingsMenu(float w, float h)
        {
            float panelW = 620f, panelH = 480f;
            float panelX = w * 0.5f - panelW * 0.5f, panelY = h * 0.5f - panelH * 0.5f;
            DrawRect(new Rect(panelX, panelY, panelW, panelH), new Color(0.04f, 0.05f, 0.07f, 0.95f));
            DrawRectOutline(new Rect(panelX, panelY, panelW, panelH), new Color(0.25f, 0.75f, 0.95f, 0.7f), 1.5f);

            GUI.Label(new Rect(panelX, panelY + 14, panelW, 28), "SYSTEM, DISPLAY & KEYBIND SETTINGS", titleStyle);

            // Tabs
            if (GUI.Button(new Rect(panelX + 30, panelY + 50, 270, 32), settingsTab == 0 ? "[ DISPLAY & GAMEPLAY ]" : "DISPLAY & GAMEPLAY", buttonStyle)) settingsTab = 0;
            if (GUI.Button(new Rect(panelX + 320, panelY + 50, 270, 32), settingsTab == 1 ? "[ CONTROLS & KEYBINDS ]" : "CONTROLS & KEYBINDS", buttonStyle)) settingsTab = 1;

            if (settingsTab == 0)
            {
                if (cachedGfx == null) cachedGfx = FindFirstObjectByType<Valgo.Rendering.GraphicsSettingsController>();
                var gfx = cachedGfx;
                float rowY = panelY + 92f, rowH = 34f;

                GUI.Label(new Rect(panelX + 30, rowY, 180, 24), "PC QUALITY PRESET:", labelStyle);
                if (GUI.Button(new Rect(panelX + 230, rowY, 32, 26), "<", buttonStyle)) selectedQuality = (selectedQuality + qualityModes.Length - 1) % qualityModes.Length;
                GUI.Label(new Rect(panelX + 270, rowY + 2, 210, 24), qualityModes[selectedQuality], labelStyle);
                if (GUI.Button(new Rect(panelX + 490, rowY, 32, 26), ">", buttonStyle)) selectedQuality = (selectedQuality + 1) % qualityModes.Length;
                rowY += rowH;

                GUI.Label(new Rect(panelX + 30, rowY, 180, 24), "RESOLUTION:", labelStyle);
                if (GUI.Button(new Rect(panelX + 230, rowY, 32, 26), "<", buttonStyle)) selectedResolution = (selectedResolution - 1 + resolutions.Length) % resolutions.Length;
                GUI.Label(new Rect(panelX + 270, rowY + 2, 210, 24), resolutions[selectedResolution], labelStyle);
                if (GUI.Button(new Rect(panelX + 490, rowY, 32, 26), ">", buttonStyle)) selectedResolution = (selectedResolution + 1) % resolutions.Length;
                rowY += rowH;

                GUI.Label(new Rect(panelX + 30, rowY, 180, 24), "HDRP UPSCALER:", labelStyle);
                if (GUI.Button(new Rect(panelX + 230, rowY, 32, 26), "<", buttonStyle)) selectedDlss = (selectedDlss - 1 + dlssModes.Length) % dlssModes.Length;
                GUI.Label(new Rect(panelX + 270, rowY + 2, 210, 24), dlssModes[selectedDlss], labelStyle);
                if (GUI.Button(new Rect(panelX + 490, rowY, 32, 26), ">", buttonStyle)) selectedDlss = (selectedDlss + 1) % dlssModes.Length;
                rowY += rowH;

                GUI.Label(new Rect(panelX + 30, rowY, 190, 24), $"FIELD OF VIEW ({Mathf.RoundToInt(fov)}°):", labelStyle);
                float newFov = GUI.HorizontalSlider(new Rect(panelX + 230, rowY + 6, 290, 20), fov, 60f, 110f);
                if (Mathf.Abs(newFov - fov) > 0.1f)
                {
                    fov = newFov;
                    if (cachedWeapon == null) cachedWeapon = FindFirstObjectByType<Valgo.Weapons.WeaponController>();
                    if (cachedWeapon != null) cachedWeapon.SetBaseFov(fov);
                }
                rowY += rowH;

                float sens = gfx != null ? gfx.MouseSensitivity : 2.0f;
                GUI.Label(new Rect(panelX + 30, rowY, 190, 24), $"SENSITIVITY ({sens:F1}):", labelStyle);
                float newSens = GUI.HorizontalSlider(new Rect(panelX + 230, rowY + 6, 290, 20), sens, 0.3f, 6.0f);
                if (Mathf.Abs(newSens - sens) > 0.05f && gfx != null) gfx.ApplySensitivity(newSens);
                rowY += rowH;

                string[] botModes = { "PRACTICE (PASSIVE)", "EASY BOTS", "NORMAL BOTS", "HARD BOTS" };
                int bMode = Valgo.AI.TacticalBotController.BotMode;
                GUI.Label(new Rect(panelX + 30, rowY, 180, 24), "BOT DIFFICULTY:", labelStyle);
                if (GUI.Button(new Rect(panelX + 230, rowY, 32, 26), "<", buttonStyle)) Valgo.AI.TacticalBotController.BotMode = (bMode + 3) % 4;
                GUI.Label(new Rect(panelX + 270, rowY + 2, 210, 24), botModes[bMode], labelStyle);
                if (GUI.Button(new Rect(panelX + 490, rowY, 32, 26), ">", buttonStyle)) Valgo.AI.TacticalBotController.BotMode = (bMode + 1) % 4;
                rowY += rowH;

                bool vsyncOn = gfx == null || gfx.VSyncEnabled;
                bool newVsync = GUI.Toggle(new Rect(panelX + 30, rowY, 260, 24), vsyncOn, " V-SYNC (ELIMINATE TEARING)");
                if (newVsync != vsyncOn && gfx != null) gfx.SetVSync(newVsync);

                isFullscreen = GUI.Toggle(new Rect(panelX + 310, rowY, 240, 24), isFullscreen, " FULLSCREEN BORDERLESS");
                rowY += rowH;

                bool streaks = InputBindingsManager.ArcadeKillstreaksEnabled;
                bool newStreaks = GUI.Toggle(new Rect(panelX + 30, rowY, 380, 24), streaks, " ARCADE KILLSTREAKS (3 UAV / 5 ARMOR / 7 MORTAR)");
                if (newStreaks != streaks) InputBindingsManager.ArcadeKillstreaksEnabled = newStreaks;
            }
            else
            {
                BOPAction[] actions = (BOPAction[])Enum.GetValues(typeof(BOPAction));
                Rect viewRect = new Rect(panelX + 30, panelY + 95, panelW - 60, 310);
                Rect contentRect = new Rect(0, 0, panelW - 85, actions.Length * 34f);

                keybindScroll = GUI.BeginScrollView(viewRect, keybindScroll, contentRect);
                for (int i = 0; i < actions.Length; i++)
                {
                    BOPAction act = actions[i];
                    float y = i * 34f;
                    GUI.Label(new Rect(8, y + 4, 240, 24), act.ToString().ToUpperInvariant(), labelStyle);
                    string btnText = (waitingForRebind.HasValue && waitingForRebind.Value == act)
                        ? ">> PRESS KEY / MOUSE <<"
                        : InputBindingsManager.GetBinding(act).ToString();
                    if (GUI.Button(new Rect(270, y, 220, 28), btnText, buttonStyle))
                    {
                        waitingForRebind = act;
                    }
                }
                GUI.EndScrollView();

                if (GUI.Button(new Rect(panelX + 30, panelY + panelH - 54, 180, 34), "RESET DEFAULTS", buttonStyle))
                {
                    InputBindingsManager.ResetDefaults();
                    waitingForRebind = null;
                }
            }

            if (GUI.Button(new Rect(panelX + panelW - 230, panelY + panelH - 54, 200, 34), "[ ESC ] SAVE & RETURN", buttonStyle))
            {
                SaveAndCloseSettings();
            }
        }

        private void DrawRect(Rect rect, Color col)
        {
            Color old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(rect, whiteTex);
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
