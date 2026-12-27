using System;
using System.Collections.Generic;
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
        if (config.MotionData[i].Asset == null)
          throw new Exception($"Motion asset {config.MotionData[i].Path} is missing, you need to bake firs");
        
        var clip = config.MotionData[i].Asset.Clip;
        clips[i] = new MotionClip(clip, config.MotionData[i].FirstFrame, config.MotionData[i].LastFrame);
      }

      var dataBase = new MotionDatabase(clips, config.JointData, config.HipsName, config.TrajectoryTimes,
        config.HipsVelocityWeight, config.TrajectoryPositionWeight, config.TrajectoryFacingWeight);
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