using System;
using System.Collections.Generic;
using UnityEngine;

namespace Valgo.InputSystem
{
    public enum BOPAction
    {
        PeekLeft,
        PeekRight,
        Sprint,
        Crouch,
        Jump,
        QuickSwitch,
        DropWeapon,
        Inspect,
        Reload,
        Grenade,
        CycleGrenade,
        JumpThrow,
        BuyMenu,
        MountWeapon,
        ReconCam,
        PingWheel,
        PlantBomb
    }

    /// <summary>
    /// Persistent runtime keybind registry allowing the player to rebind any control
    /// in Settings without conflicts.
    /// </summary>
    public static class InputBindingsManager
    {
        private static readonly Dictionary<BOPAction, KeyCode> defaults = new Dictionary<BOPAction, KeyCode>
        {
            { BOPAction.PeekLeft, KeyCode.Q },
            { BOPAction.PeekRight, KeyCode.E },
            { BOPAction.Sprint, KeyCode.LeftShift },
            { BOPAction.Crouch, KeyCode.LeftControl },
            { BOPAction.Jump, KeyCode.Space },
            { BOPAction.QuickSwitch, KeyCode.BackQuote },
            { BOPAction.DropWeapon, KeyCode.Z },
            { BOPAction.Inspect, KeyCode.Y },
            { BOPAction.Reload, KeyCode.R },
            { BOPAction.Grenade, KeyCode.G },
            { BOPAction.CycleGrenade, KeyCode.X },
            { BOPAction.JumpThrow, KeyCode.V },
            { BOPAction.BuyMenu, KeyCode.B },
            { BOPAction.MountWeapon, KeyCode.Mouse2 },
            { BOPAction.ReconCam, KeyCode.T },
            { BOPAction.PingWheel, KeyCode.LeftAlt },
            { BOPAction.PlantBomb, KeyCode.F }
        };

        private static Dictionary<BOPAction, KeyCode> bindings;
        private const string PrefPrefix = "BOP_KEY_";
        private const string StreakPref = "BOP_ARCADE_KILLSTREAKS";

        public static bool ArcadeKillstreaksEnabled
        {
            get => PlayerPrefs.GetInt(StreakPref, 1) == 1;
            set { PlayerPrefs.SetInt(StreakPref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        private static void EnsureLoaded()
        {
            if (bindings != null) return;
            bindings = new Dictionary<BOPAction, KeyCode>();
            foreach (var kv in defaults)
            {
                int saved = PlayerPrefs.GetInt(PrefPrefix + kv.Key, (int)kv.Value);
                bindings[kv.Key] = (KeyCode)saved;
            }
        }

        public static KeyCode GetBinding(BOPAction action)
        {
            EnsureLoaded();
            return bindings.TryGetValue(action, out var kc) ? kc : defaults[action];
        }

        public static void SetBinding(BOPAction action, KeyCode key)
        {
            EnsureLoaded();
            bindings[action] = key;
            PlayerPrefs.SetInt(PrefPrefix + action, (int)key);
            PlayerPrefs.Save();
        }

        public static void ResetDefaults()
        {
            bindings = new Dictionary<BOPAction, KeyCode>(defaults);
            foreach (var kv in defaults)
            {
                PlayerPrefs.SetInt(PrefPrefix + kv.Key, (int)kv.Value);
            }
            PlayerPrefs.Save();
        }

        public static bool GetKey(BOPAction action) => Input.GetKey(GetBinding(action));
        public static bool GetKeyDown(BOPAction action) => Input.GetKeyDown(GetBinding(action));
        public static bool GetKeyUp(BOPAction action) => Input.GetKeyUp(GetBinding(action));
    }
}
