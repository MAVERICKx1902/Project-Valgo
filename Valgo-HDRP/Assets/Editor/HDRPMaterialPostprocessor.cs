using UnityEditor;
using UnityEngine;

namespace Valgo.Editor
{
    /// <summary>
    /// Auto-configures imported models (readable geometry, hierarchy preservation)
    /// and PBR textures (Normal maps & linear HDRP MaskMaps) under Assets/Models/ and Resources/Textures/.
    /// </summary>
    public class HDRPMaterialPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            ModelImporter importer = (ModelImporter)assetImporter;
            if (importer.assetPath.Contains("Assets/Models/"))
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.preserveHierarchy = true;
                importer.isReadable = true;
                importer.meshCompression = ModelImporterMeshCompression.Off;
                // OperatorBot uses articulated child pivots (Leg_L, Leg_R, Arm_L) rather than Humanoid Avatar
                if (importer.assetPath.Contains("Assets/Models/Custom/Characters/") &&
                    !importer.assetPath.Contains("OperatorBot"))
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                }
            }
        }

        private void OnPostprocessTexture(Texture2D texture)
        {
            string lower = texture.name.ToLowerInvariant();
            TextureImporter texImp = (TextureImporter)assetImporter;

            if (lower.EndsWith("_maskmap"))
            {
                if (texImp.sRGBTexture)
                {
                    texImp.sRGBTexture = false;
                    texImp.SaveAndReimport();
                }
            }
            else if (lower.EndsWith("_normal") || lower.EndsWith("_nor_gl") || lower.EndsWith("_nrm"))
            {
                if (texImp.textureType != TextureImporterType.NormalMap)
                {
                    texImp.textureType = TextureImporterType.NormalMap;
                    texImp.SaveAndReimport();
                }
            }
        }
    }
}
