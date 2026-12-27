using System.IO;
using MotionMatching.Bvh;
using MotionMatching.Databases;
using UnityEditor;
using UnityEngine;

namespace MotionMatching.Editor
{
  [CustomEditor(typeof(MMCharacterConfig))]
  internal sealed class MMCharacterConfigEditor : UnityEditor.Editor
  {
    private const string ClipsFolder = "Assets/Configs/Clips/";
    
    public override void OnInspectorGUI()
    {
      DrawDefaultInspector();

      if (!GUILayout.Button("Bake"))
        return;
      
      Bake((MMCharacterConfig)target);
    }
    
    private static void Bake(MMCharacterConfig config)
    {
      for (var i = 0; i < config.MotionData.Length; i++)
      {
        var text = File.ReadAllText(config.MotionData[i].Path);
        var clip = BvhParser.ParseBvh(text).ToUnityInPlace().ToSkeletonClip(config.HipsName);

        if (config.MotionData[i].Asset == null)
        {
          var asset = CreateInstance<SkeletonClipAsset>();
          var fileName = Path.GetFileNameWithoutExtension(config.MotionData[i].Path);

          if (!Directory.Exists(ClipsFolder)) 
            Directory.CreateDirectory(ClipsFolder);
          
          AssetDatabase.CreateAsset(asset, $"{ClipsFolder}{fileName}.asset");
          config.MotionData[i].Asset = asset;
        }
        
        config.MotionData[i].Asset.Clip = clip;
        EditorUtility.SetDirty(config.MotionData[i].Asset);
      }

      EditorUtility.SetDirty(config);
      AssetDatabase.SaveAssets();
    }
  }
}