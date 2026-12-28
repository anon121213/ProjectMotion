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

      var config = (MMCharacterConfig)target;

      if (!string.IsNullOrEmpty(config.SourceFolder) && GUILayout.Button("Collect clips"))
        CollectClips(config);

      if (GUILayout.Button("Bake"))
        Bake(config);
    }

    private static void CollectClips(MMCharacterConfig config)
    {
      var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { config.SourceFolder });
      var motions = new MotionsData[guids.Length];

      for (var i = 0; i < guids.Length; i++)
      {
        var path = AssetDatabase.GUIDToAssetPath(guids[i]);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        var asset = AssetDatabase.LoadAssetAtPath<SkeletonClipAsset>($"{ClipsFolder}{Path.GetFileNameWithoutExtension(path)}.asset");

        var frameCount = Mathf.RoundToInt(clip.length * clip.frameRate) + 1;
        var futureFrames = Mathf.RoundToInt(Mathf.Max(config.TrajectoryTimes) * clip.frameRate);
        var lastFrame = frameCount - futureFrames - 1;

          motions[i] = new MotionsData(asset, clip, 1, lastFrame);
      }

      config.MotionData = motions;
      EditorUtility.SetDirty(config);
    }
    
    private static void Bake(MMCharacterConfig config)
    {
      for (var i = 0; i < config.MotionData.Length; i++)
      {
        var data = config.MotionData[i];
        var path = data.Clip ? AssetDatabase.GetAssetPath(data.Clip) : data.Path;
        var clip = data.Clip
          ? HumanoidClipBaker.Bake(data.Clip, config.Model)
          : BvhParser.ParseBvh(File.ReadAllText(path)).ToUnityInPlace().ToSkeletonClip(config.HipsName);
        
        if (config.MotionData[i].Asset == null)
        {
          var asset = CreateInstance<SkeletonClipAsset>();
          var fileName = Path.GetFileNameWithoutExtension(path);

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