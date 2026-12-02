using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using Valgo.Game;
using Valgo.InputSystem;
using Valgo.Map;
using Valgo.Player;
using Valgo.Rendering;
using Valgo.UI;
using Valgo.Weapons;

namespace Valgo.Editor.Tests
{
    public class ProjectBOPTests
    {
        [Test]
        public void RequiredTags_WoodAndHead_AreRegistered()
        {
            var tags = InternalEditorUtility.tags;
            Assert.Contains("Wood", tags, "Tag 'Wood' must be registered in TagManager.asset");
            Assert.Contains("Head", tags, "Tag 'Head' must be registered in TagManager.asset");
        }

        [Test]
        public void InputBindings_DefaultsHaveNoCollisions()
        {
            InputBindingsManager.ResetDefaults();
            var used = new Dictionary<KeyCode, BOPAction>();
            foreach (BOPAction act in System.Enum.GetValues(typeof(BOPAction)))
            {
                KeyCode key = InputBindingsManager.GetBinding(act);
                Assert.IsFalse(used.TryGetValue(key, out BOPAction conflict),
                    $"Default key collision on {key}: {conflict} and {act}");
                used[key] = act;
            }
        }

        [Test]
        public void HQModels_AllWeaponsHandsBotAndProps_ExistWithValidMeshesAndMaterials()
        {
            string[] weaponKeys = { "ak47", "awp", "deagle", "mp5", "p90", "spas12", "usps", "knife", "karambit" };
            foreach (string key in weaponKeys)
            {
                string prefabPath = $"Assets/Models/Custom/WeaponsHQ/{key}/{key}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.IsNotNull(prefab, $"Missing HQ weapon prefab: {prefabPath}");
                var mfs = prefab.GetComponentsInChildren<MeshFilter>(true);
                Assert.IsTrue(mfs.Any(m => m.sharedMesh != null && m.sharedMesh.vertexCount > 24),
                    $"HQ weapon '{key}' should contain detailed mesh geometry");
                foreach (var rend in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    Assert.IsTrue(rend.sharedMaterials.All(m => m != null), $"Null material on HQ weapon '{key}'");
                }
            }

            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Custom/M4A4/M4A4.prefab"), "Missing M4A4 prefab");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Custom/FPSHands/FPSHand_Left/FPSHand_Left.prefab"), "Missing FPSHand_Left prefab");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Custom/FPSHands/FPSHand_Right/FPSHand_Right.prefab"), "Missing FPSHand_Right prefab");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Custom/Characters/OperatorBot.prefab"), "Missing OperatorBot prefab");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Custom/Container/Container.prefab"), "Missing Container prefab");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Custom/DoubleDoor/DoubleDoor.prefab"), "Missing DoubleDoor prefab");
        }

        [Test]
        public void Dust2Scene_ContainsMainCameraAndCoreManagers()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/de_dust2.unity", OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "de_dust2.unity must be a valid scene");

            var player = Object.FindFirstObjectByType<TacticalPlayerController>();
            Assert.IsNotNull(player, "TacticalPlayerController missing in scene");
            Assert.IsNotNull(player.playerCamera, "Player camera missing");
            Assert.AreEqual("MainCamera", player.playerCamera.gameObject.tag, "Player camera must be tagged MainCamera");

            var wc = Object.FindFirstObjectByType<WeaponController>();
            Assert.IsNotNull(wc, "WeaponController missing");
            Assert.AreEqual(10, wc.weaponMeshHolders.Length, "All 10 weapon holders must be wired");
            Assert.IsNotNull(wc.adaptiveHands, "AdaptiveFPSHands missing");
            Assert.IsNotNull(wc.adaptiveHands.rightArmRoot, "RightHand_Rig missing");
            Assert.IsNotNull(wc.adaptiveHands.leftArmRoot, "LeftHand_Rig missing");

            Assert.IsNotNull(Object.FindFirstObjectByType<Dust2LevelBuilder>(), "Dust2LevelBuilder missing");
            Assert.IsNotNull(Object.FindFirstObjectByType<RoundManager>(), "RoundManager missing");
            Assert.IsNotNull(Object.FindFirstObjectByType<TacticalMenuManager>(), "TacticalMenuManager missing");
            Assert.IsNotNull(Object.FindFirstObjectByType<BOPCanvasHUD>(), "BOPCanvasHUD missing");
            Assert.IsNotNull(Object.FindFirstObjectByType<GraphicsSettingsController>(), "GraphicsSettingsController missing");
        }

        [Test]
        public void TargetDummy_ResetDummy_ClearsDeadStateAndRestoresHealth()
        {
            var go = new GameObject("TestDummy");
            try
            {
                var dummy = go.AddComponent<TargetDummy>();
                dummy.maxHealth = 100f;
                dummy.TakeDamage(150f, true, Vector3.zero);
                Assert.IsTrue(dummy.IsDead);
                Assert.LessOrEqual(dummy.currentHealth, 0f);

                dummy.ResetDummy();
                Assert.IsFalse(dummy.IsDead);
                Assert.AreEqual(100f, dummy.currentHealth);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WeaponController_SelectWeapon_ClearsReloadingAndSwitchesActiveMesh()
        {
            var go = new GameObject("TestWeaponHolder");
            try
            {
                var wc = go.AddComponent<WeaponController>();
                wc.isReloading = true;
                wc.currentReloadStage = ReloadStage.MagOut;
                wc.SelectWeapon(2);

                Assert.AreEqual(2, wc.currentWeaponIndex);
                Assert.IsFalse(wc.isReloading);
                Assert.AreEqual(ReloadStage.None, wc.currentReloadStage);
                Assert.IsTrue(wc.CurrentWeapon.hasScope);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
