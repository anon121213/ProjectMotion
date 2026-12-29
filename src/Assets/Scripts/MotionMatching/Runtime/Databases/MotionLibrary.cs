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

      var clipsCount = 0;

      foreach (var t in config.MotionSets)
        for (var data = 0; data < t.MotionData.Length; data++)
          clipsCount++;

      var clips = new MotionClip[clipsCount];
      var index = 0;

      for (var set = 0; set < config.MotionSets.Length; set++)
        foreach (var motion in config.MotionSets[set].MotionData)
        {
          if (motion.Asset == null)
            throw new Exception($"Motion asset {motion.Path} is missing, you need to bake firs");
          
          var clip = motion.Asset.Clip;
          clips[index] = new MotionClip(clip, motion.FirstFrame, motion.LastFrame, set);
          index++;
        }

      var dataBase = new MotionDatabase(clips, config.JointData, config.HipsName, config.LeftToesName, config.RightToesName,
        config.TrajectoryTimes, config.HipsVelocityWeight, config.TrajectoryPositionWeight, config.TrajectoryFacingWeight);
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