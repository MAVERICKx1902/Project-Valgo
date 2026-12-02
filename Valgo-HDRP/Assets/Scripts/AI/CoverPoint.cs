using UnityEngine;

namespace Valgo.AI
{
    /// <summary>
    /// Tactical cover node placed behind crates, barriers, and corners.
    /// Scored against threat direction so bots retreat behind cover normals facing the threat.
    /// </summary>
    public class CoverPoint : MonoBehaviour
    {
        public Vector3 coverNormal = Vector3.forward;

        public float EvaluateScore(Vector3 botPos, Vector3 threatPos)
        {
            float dist = Vector3.Distance(botPos, transform.position);
            Vector3 dirToThreat = (threatPos - transform.position).normalized;
            // Higher alignment between coverNormal and threat direction means the cover shields the bot
            float shieldDot = Vector3.Dot(coverNormal.normalized, dirToThreat);
            return shieldDot * 12f - dist * 0.45f;
        }
    }
}
