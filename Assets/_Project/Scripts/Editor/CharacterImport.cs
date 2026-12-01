using UnityEditor;

namespace MFR.Editor
{
    /// <summary>Import settings for the Blender-made footballer parts: readable meshes, no materials or animation.</summary>
    public sealed class CharacterImport : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.Contains("Resources/Characters")) return;
            var mi = (ModelImporter)assetImporter;
            mi.isReadable = true;
            mi.importAnimation = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.useFileScale = true;
        }
    }
}
