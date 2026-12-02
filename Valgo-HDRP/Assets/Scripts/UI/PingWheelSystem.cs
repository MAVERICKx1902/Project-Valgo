using System.Collections.Generic;
using UnityEngine;

namespace Valgo.UI
{
    public struct WorldPing
    {
        public string label;
        public Vector3 worldPos;
        public Color color;
        public float expireTime;
    }

    /// <summary>
    /// Valorant-style Contextual 3D Ping Wheel (toggled via InputBindingsManager PingWheel).
    /// Projects world-space markers and broadcasts coordinates to the HUD radar.
    /// </summary>
    public class PingWheelSystem : MonoBehaviour
    {
        public static readonly List<WorldPing> ActivePings = new List<WorldPing>();

        private bool wheelOpen = false;
        private Texture2D whiteTex;
        private GUIStyle labelStyle;
        private TacticalMenuManager menuManager;
        private RadialBuyMenu buyMenu;
        private Camera cachedCamera;

        private readonly string[] pingLabels = { "DANGER // ENEMY", "WATCH ANGLE", "PLANT BOMB", "NEED BACKUP" };
        private readonly Color[] pingColors =
        {
            new Color(1.0f, 0.28f, 0.24f),
            new Color(0.96f, 0.78f, 0.28f),
            new Color(0.25f, 0.90f, 0.50f),
            new Color(0.30f, 0.78f, 0.98f)
        };

        private void Awake()
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
        }

        private void Update()
        {
            for (int i = ActivePings.Count - 1; i >= 0; i--)
            {
                if (Time.time >= ActivePings[i].expireTime) ActivePings.RemoveAt(i);
            }

            if (menuManager == null) menuManager = FindFirstObjectByType<TacticalMenuManager>();
            if (buyMenu == null) buyMenu = FindFirstObjectByType<RadialBuyMenu>();
            bool canUsePing = (menuManager == null || menuManager.currentState == GameMenuState.Playing) && (buyMenu == null || !buyMenu.IsOpen);
            if (!canUsePing)
            {
                wheelOpen = false;
                return;
            }

            if (Valgo.InputSystem.InputBindingsManager.GetKeyDown(Valgo.InputSystem.BOPAction.PingWheel))
            {
                wheelOpen = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (Valgo.InputSystem.InputBindingsManager.GetKeyUp(Valgo.InputSystem.BOPAction.PingWheel) && wheelOpen)
            {
                wheelOpen = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnGUI()
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                labelStyle.normal.textColor = Color.white;
            }

            if (cachedCamera == null) cachedCamera = Camera.main ?? FindFirstObjectByType<Camera>();
            Camera cam = cachedCamera;
            if (cam != null)
            {
                foreach (var p in ActivePings)
                {
                    Vector3 sp = cam.WorldToScreenPoint(p.worldPos);
                    if (sp.z > 0.2f)
                    {
                        float gy = Screen.height - sp.y;
                        GUI.color = p.color;
                        GUI.DrawTexture(new Rect(sp.x - 6, gy - 6, 12, 12), whiteTex);
                        GUI.Label(new Rect(sp.x - 75, gy - 28, 150, 20), p.label, labelStyle);
                        GUI.color = Color.white;
                    }
                }
            }

            if (!wheelOpen) return;

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float rad = (-90f + i * 90f) * Mathf.Deg2Rad;
                Rect r = new Rect(cx + Mathf.Cos(rad) * 125f - 68f, cy + Mathf.Sin(rad) * 125f - 22f, 136f, 44f);
                GUI.color = new Color(0.05f, 0.07f, 0.10f, 0.92f);
                GUI.DrawTexture(r, whiteTex);
                GUI.color = pingColors[i];
                GUI.Label(r, pingLabels[i], labelStyle);
                GUI.color = Color.white;

                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    PlacePing(i);
                    wheelOpen = false;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        private void PlacePing(int idx)
        {
            if (cachedCamera == null) cachedCamera = Camera.main ?? FindFirstObjectByType<Camera>();
            Camera cam = cachedCamera;
            if (cam == null) return;
            if (Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                ActivePings.Add(new WorldPing
                {
                    label = pingLabels[idx],
                    worldPos = hit.point + Vector3.up * 0.5f,
                    color = pingColors[idx],
                    expireTime = Time.time + 8.0f
                });
            }
        }
    }
}
