using System;
using System.Collections.Generic;
using System.IO;
using MotionMatching.Bvh;
using MotionMatching.Features;

namespace MotionMatching.Databases
{
  public sealed class MotionLibrary : IDisposable
  {
    private readonly Dictionary<MMCharacterConfig, MotionDatabase> _configs = new();

    internal MotionDatabase Get(MMCharacterConfig config)
    {
      if (_configs.TryGetValue(config, out var foundDataBase))
        return foundDataBase;
      
      var clips = new MotionClip[config.MotionData.Length];

      for (var i = 0; i < config.MotionData.Length; i++)
      {
        var text = File.ReadAllText(config.MotionData[i].Path);
        var clip = BvhParser.ParseBvh(text).ToUnityInPlace().ToSkeletonClip(config.HipsName);
        clips[i] = new MotionClip(clip, config.MotionData[i].FirstFrame, config.MotionData[i].LastFrame);
      }
      
      var dataBase = new MotionDatabase(clips, config.JointNames, config.HipsName, config.TrajectoryTimes);
      _configs.TryAdd(config, dataBase);
      return dataBase;
    }
    
    public void Dispose()
    {
      foreach (var dataBase in _configs.Values) 
        dataBase?.Dispose();
    }
  }
}