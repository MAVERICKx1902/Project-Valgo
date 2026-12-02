using System.Collections;
using UnityEngine;
using Valgo.AI;

namespace Valgo.Map
{
    public class TargetDummy : MonoBehaviour
    {
        public float maxHealth = 100f;
        public float currentHealth = 100f;
        public float respawnTime = 5.0f;
        public string dummyLocationName = "PIT SNIPER";

        private bool isDead = false;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private Coroutine fallCoroutine;
        private Coroutine respawnCoroutine;

        public bool IsDead => isDead;

        private void Awake()
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            currentHealth = maxHealth;
        }

        public void TakeDamage(float damage, bool isHeadshot, Vector3 hitPoint)
        {
            if (isDead) return;

            currentHealth -= damage;
            if (currentHealth <= 0f)
            {
                Die(hitPoint, isHeadshot);
            }
        }

        public void ResetDummy()
        {
            if (fallCoroutine != null) { StopCoroutine(fallCoroutine); fallCoroutine = null; }
            if (respawnCoroutine != null) { StopCoroutine(respawnCoroutine); respawnCoroutine = null; }
            transform.position = initialPosition;
            transform.rotation = initialRotation;
            currentHealth = maxHealth;
            isDead = false;
        }

        private void Die(Vector3 hitPoint, bool isHeadshot)
        {
            isDead = true;
            var rm = Valgo.Game.RoundManager.Instance;
            if (rm != null)
            {
                var wc = FindFirstObjectByType<Valgo.Weapons.WeaponController>();
                string wName = (wc != null && wc.CurrentWeapon != null) ? wc.CurrentWeapon.displayName : "WEAPON";
                rm.RegisterKill("YOU", wName, dummyLocationName, isHeadshot);
            }

            fallCoroutine = StartCoroutine(FallAnimation());

            // Auto-respawn mid-round only in Practice mode so live rounds can conclude cleanly
            if (TacticalBotController.BotMode == 0)
            {
                respawnCoroutine = StartCoroutine(RespawnRoutine());
            }
        }

        private IEnumerator FallAnimation()
        {
            float elapsed = 0f;
            Quaternion startRot = transform.rotation;
            Quaternion endRot = startRot * Quaternion.Euler(-80f, 0f, 0f);

            while (elapsed < 0.4f)
            {
                elapsed += Time.deltaTime;
                transform.rotation = Quaternion.Slerp(startRot, endRot, elapsed / 0.4f);
                yield return null;
            }
            fallCoroutine = null;
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnTime);
            ResetDummy();
        }
    }
}
