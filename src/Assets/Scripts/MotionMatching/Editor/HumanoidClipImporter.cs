using System.IO;
using UnityEditor;
using UnityEngine;

namespace MotionMatching.Editor
{
  internal sealed class HumanoidClipImporter : AssetPostprocessor
  {
    private const string ClipsFolder = "Assets/Epic/";
    private const string AvatarPath = ClipsFolder + "Walk/M_Neutral_Walk_Loop_F.fbx";

    private void OnPreprocessModel()
    {
      var importer = (ModelImporter)assetImporter;

      if (!assetPath.StartsWith(ClipsFolder) || !importer.importSettingsMissing)
        return;

      importer.animationType = ModelImporterAnimationType.Human;
      importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
      importer.sourceAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
      importer.materialImportMode = ModelImporterMaterialImportMode.None;
    }

    private void OnPreprocessAnimation()
    {
      var importer = (ModelImporter)assetImporter;

      if (!assetPath.StartsWith(ClipsFolder) || !importer.importSettingsMissing)
        return;

      var clips = importer.defaultClipAnimations;

      foreach (var clip in clips)
      {
        clip.name = Path.GetFileNameWithoutExtension(assetPath);
        clip.lockRootRotation = true;
        clip.lockRootHeightY = true;
        clip.lockRootPositionXZ = true;
        clip.keepOriginalOrientation = true;
        clip.keepOriginalPositionY = true;
        clip.keepOriginalPositionXZ = true;
      }

      importer.clipAnimations = clips;
    }
  }
}