using UnityEngine;
using Valgo.Weapons;

namespace Valgo.Map
{
    /// <summary>
    /// Rainbow Six Siege-style destructible wooden doorway barricade.
    /// Bullets punch individual plank holes; 3 melee strikes or 1 Frag shatters the frame.
    /// </summary>
    public class DestructibleBarricade : MonoBehaviour
    {
        public int plankCount = 5;
        private int intactPlanks;
        private GameObject[] planks;
        private int meleeHits = 0;

        public void BuildPlanks(Material woodMat, float width, float height)
        {
            intactPlanks = plankCount;
            planks = new GameObject[plankCount];
            float plankH = height / plankCount;

            for (int i = 0; i < plankCount; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = $"BarricadePlank_{i}";
                p.tag = "Wood";
                p.transform.SetParent(transform, false);
                p.transform.localPosition = new Vector3(0f, (i - (plankCount - 1) * 0.5f) * (plankH + 0.02f), 0f);
                p.transform.localScale = new Vector3(width, plankH * 0.92f, 0.08f);
                if (woodMat != null) p.GetComponent<Renderer>().sharedMaterial = woodMat;
                planks[i] = p;
            }
        }

        public void OnBulletHit(Collider hitCol, Vector3 point, bool isMelee)
        {
            if (isMelee)
            {
                meleeHits++;
                if (meleeHits >= 3) ShatterAll();
                else if (hitCol != null && hitCol.transform.parent == transform)
                {
                    hitCol.gameObject.SetActive(false);
                }
                return;
            }

            if (hitCol != null && hitCol.transform.parent == transform)
            {
                hitCol.gameObject.SetActive(false);
                intactPlanks--;
                if (intactPlanks <= 0) Destroy(gameObject);
            }
        }

        public void ShatterAll()
        {
            var vfx = FindFirstObjectByType<WeaponVFXManager>();
            if (vfx != null) vfx.SpawnImpact(transform.position, Vector3.up, false, SurfaceType.Wood);
            Destroy(gameObject);
        }
    }
}
