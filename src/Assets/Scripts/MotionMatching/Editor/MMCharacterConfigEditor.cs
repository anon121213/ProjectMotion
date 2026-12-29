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

      if (GUILayout.Button("Collect clips"))
        foreach (var set in config.MotionSets)
          CollectClips(set, config);

      if (GUILayout.Button("Bake"))
        foreach (var set in config.MotionSets)
          Bake(set, config);
    }

    private static void CollectClips(MotionSet set, MMCharacterConfig config)
    {
      if (string.IsNullOrEmpty(set.SourceFolder))
        return;
      
      var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { set.SourceFolder });
      var motions = new MotionsData[guids.Length];

      for (var i = 0; i < guids.Length; i++)
      {
        var path = AssetDatabase.GUIDToAssetPath(guids[i]);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        var asset = AssetDatabase.LoadAssetAtPath<SkeletonClipAsset>($"{ClipsFolder}{Path.GetFileNameWithoutExtension(path)}.asset");

        var frameCount = Mathf.RoundToInt(clip.length * clip.frameRate) + 1;
        var futureFrames = Mathf.RoundToInt(Mathf.Max(config.TrajectoryTimes) * clip.frameRate);
        var lastFrame = frameCount - futureFrames - 1;

        var old = System.Array.Find(set.MotionData, data => data.Clip == clip);
        var firstFrame = old.Clip ? old.FirstFrame : 1;

        motions[i] = new MotionsData(asset, clip, firstFrame, lastFrame);
      }

      set.MotionData = motions;
      EditorUtility.SetDirty(set);
    }
    
    private static void Bake(MotionSet set, MMCharacterConfig config)
    {
      for (var i = 0; i < set.MotionData.Length; i++)
      {
        var data = set.MotionData[i];
        var path = data.Clip ? AssetDatabase.GetAssetPath(data.Clip) : data.Path;
        var clip = data.Clip
          ? HumanoidClipBaker.Bake(data.Clip, config.Model)
          : BvhParser.ParseBvh(File.ReadAllText(path)).ToUnityInPlace().ToSkeletonClip(config.HipsName);
        
        if (!set.MotionData[i].Asset)
        {
          var asset = CreateInstance<SkeletonClipAsset>();
          var fileName = Path.GetFileNameWithoutExtension(path);

          if (!Directory.Exists(ClipsFolder)) 
            Directory.CreateDirectory(ClipsFolder);
          
          AssetDatabase.CreateAsset(asset, $"{ClipsFolder}{fileName}.asset");
          set.MotionData[i].Asset = asset;
        }
        
        set.MotionData[i].Asset.Clip = clip;
        EditorUtility.SetDirty(set.MotionData[i].Asset);
      }

      EditorUtility.SetDirty(set);
      AssetDatabase.SaveAssets();
    }
  }
}