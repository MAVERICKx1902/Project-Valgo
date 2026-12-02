using System;
using UnityEngine;

namespace Valgo.AI
{
    public enum SoundType
    {
        Footstep,
        Gunfire,
        Reload,
        BombPlant,
        Explosion
    }

    /// <summary>
    /// Global acoustic event bus so Tactical AI Bots perceive sprinting, gunfire,
    /// reloads, and bomb plants within audible radius.
    /// </summary>
    public static class SoundEventBus
    {
        public static event Action<Vector3, float, SoundType> OnSoundEmitted;

        public static void Broadcast(Vector3 origin, float radius, SoundType type)
        {
            OnSoundEmitted?.Invoke(origin, radius, type);
        }
    }
}
