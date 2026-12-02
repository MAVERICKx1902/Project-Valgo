using UnityEngine;

namespace Valgo.Weapons
{
    /// <summary>
    /// Articulated tactical gloved FPS hands & forearms that adapt their grip
    /// pose to every weapon in Project BOP (supports HQ Blender prefabs or fallback build).
    /// </summary>
    public class AdaptiveFPSHands : MonoBehaviour
    {
        public Transform rightArmRoot;
        public Transform leftArmRoot;
        private bool built = false;

        private Vector3 targetRightPos, targetLeftPos;
        private Quaternion targetRightRot, targetLeftRot;

        private void Awake()
        {
            EnsureBuilt();
            ApplyGripForWeapon(0, true);
        }

        public void EnsureBuilt()
        {
            if (built) return;
            built = true;

            if (rightArmRoot == null) rightArmRoot = transform.Find("RightHand_Rig");
            if (leftArmRoot == null) leftArmRoot = transform.Find("LeftHand_Rig");
            if (rightArmRoot != null && leftArmRoot != null) return;

            Shader hdrpLit = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard");
            Material gloveMat = MakeMat(hdrpLit, "Adaptive_Glove", new Color(0.11f, 0.11f, 0.12f), 0.08f, 0.38f);
            Material sleeveMat = MakeMat(hdrpLit, "Adaptive_Sleeve", new Color(0.17f, 0.19f, 0.17f), 0.04f, 0.28f);
            Material cuffMat = MakeMat(hdrpLit, "Adaptive_Cuff", new Color(0.24f, 0.25f, 0.20f), 0.10f, 0.35f);
            Material skinMat = MakeMat(hdrpLit, "Adaptive_Skin", new Color(0.68f, 0.50f, 0.39f), 0.02f, 0.32f);

            if (rightArmRoot == null) rightArmRoot = BuildFallbackArm("RightHand_Rig", true, gloveMat, sleeveMat, cuffMat, skinMat);
            if (leftArmRoot == null) leftArmRoot = BuildFallbackArm("LeftHand_Rig", false, gloveMat, sleeveMat, cuffMat, skinMat);
        }

        private Transform BuildFallbackArm(string name, bool isRight, Material gloveMat, Material sleeveMat, Material cuffMat, Material skinMat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(transform, false);

            CreatePart(root.transform, "Forearm", PrimitiveType.Capsule,
                new Vector3(isRight ? 0.04f : -0.04f, -0.08f, -0.22f),
                new Vector3(0.068f, 0.17f, 0.068f),
                Quaternion.Euler(78f, isRight ? -10f : 10f, 0f), sleeveMat);

            CreatePart(root.transform, "WristCuff", PrimitiveType.Cylinder,
                new Vector3(0f, -0.02f, -0.07f),
                new Vector3(0.066f, 0.022f, 0.066f),
                Quaternion.Euler(82f, 0f, 0f), cuffMat);

            CreatePart(root.transform, "Palm", PrimitiveType.Cube,
                Vector3.zero,
                new Vector3(0.056f, 0.042f, 0.085f),
                Quaternion.identity, gloveMat);

            return root.transform;
        }

        public void ApplyGripForWeapon(int weaponIndex, bool instant = false)
        {
            EnsureBuilt();

            switch (weaponIndex)
            {
                case 0: // AK-47
                case 1: // M4A4
                case 5: // MP5-SD
                case 6: // P90
                case 7: // SPAS-12
                    targetRightPos = new Vector3(0.014f, -0.062f, -0.055f);
                    targetRightRot = Quaternion.Euler(10f, -4f, -8f);
                    targetLeftPos = new Vector3(-0.042f, -0.052f, 0.21f);
                    targetLeftRot = Quaternion.Euler(8f, 22f, 28f);
                    break;
                case 2: // AWP
                    targetRightPos = new Vector3(0.02f, -0.068f, -0.08f);
                    targetRightRot = Quaternion.Euler(8f, -4f, -6f);
                    targetLeftPos = new Vector3(-0.048f, -0.058f, 0.25f);
                    targetLeftRot = Quaternion.Euler(8f, 20f, 26f);
                    break;
                case 3: // Desert Eagle
                case 8: // USP-S
                    targetRightPos = new Vector3(0.01f, -0.058f, -0.03f);
                    targetRightRot = Quaternion.Euler(12f, -3f, -6f);
                    targetLeftPos = new Vector3(-0.025f, -0.072f, -0.02f);
                    targetLeftRot = Quaternion.Euler(14f, 18f, 18f);
                    break;
                case 4: // Butterfly Knife
                case 9: // Karambit
                default:
                    targetRightPos = new Vector3(0.005f, -0.055f, 0.01f);
                    targetRightRot = Quaternion.Euler(14f, -12f, 10f);
                    targetLeftPos = new Vector3(-0.22f, -0.35f, -0.15f);
                    targetLeftRot = Quaternion.Euler(25f, 15f, 0f);
                    break;
            }

            if (instant && rightArmRoot != null && leftArmRoot != null)
            {
                rightArmRoot.localPosition = targetRightPos;
                rightArmRoot.localRotation = targetRightRot;
                leftArmRoot.localPosition = targetLeftPos;
                leftArmRoot.localRotation = targetLeftRot;
            }
        }

        private void Update()
        {
            if (!built || rightArmRoot == null || leftArmRoot == null) return;
            float t = Time.deltaTime * 14f;
            rightArmRoot.localPosition = Vector3.Lerp(rightArmRoot.localPosition, targetRightPos, t);
            rightArmRoot.localRotation = Quaternion.Slerp(rightArmRoot.localRotation, targetRightRot, t);
            leftArmRoot.localPosition = Vector3.Lerp(leftArmRoot.localPosition, targetLeftPos, t);
            leftArmRoot.localRotation = Quaternion.Slerp(leftArmRoot.localRotation, targetLeftRot, t);
        }

        private void CreatePart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private Material MakeMat(Shader shader, string name, Color col, float metallic, float smoothness)
        {
            Material m = new Material(shader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }
}
