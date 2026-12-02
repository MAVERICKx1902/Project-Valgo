using UnityEngine;
using Valgo.InputSystem;

namespace Valgo.Weapons
{
    /// <summary>
    /// Physical dropped weapon pickup preserving remaining magazine and reserve ammo.
    /// </summary>
    public class DroppedWeaponPickup : MonoBehaviour
    {
        public int weaponIndex;
        public int ammoInMag;
        public int reserveAmmo;
        private float spawnTime;

        private void Awake()
        {
            spawnTime = Time.time;
        }

        private void OnTriggerStay(Collider other)
        {
            if (Time.time - spawnTime < 0.75f) return;
            var wc = other.GetComponentInParent<WeaponController>();
            if (wc == null) return;

            if (InputBindingsManager.GetKeyDown(BOPAction.PlantBomb) || wc.currentWeaponIndex == weaponIndex)
            {
                wc.EquipFromPickup(weaponIndex, ammoInMag, reserveAmmo);
                Destroy(gameObject);
            }
        }
    }
}
