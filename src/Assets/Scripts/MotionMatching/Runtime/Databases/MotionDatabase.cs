using System;
using MotionMatching.Features;

namespace MotionMatching.Databases
{
  internal sealed class MotionDatabase : IDisposable
  {
    private readonly MotionClip[] _clips;

    public int HipsIndex { get; }
    public float[] TrajectoryTimes { get; }
    public MotionClips MotionClips { get; }
    public FeatureDatabase FeatureDatabase { get; }
    public FeatureExtractor[] Extractors { get; }
    
    public ReadOnlySpan<MotionClip> Clips => _clips;

    public MotionDatabase(MotionClip[] clips, JointWeightData[] weightData, string hipsName, 
      float[] trajectoryTimes, float hipsVelocityWeight, float trajectoryPositionWeight, float trajectoryFacingWeight)
    {
      _clips = clips;
      TrajectoryTimes = trajectoryTimes;
      
      MotionClips = new MotionClips(clips);
      Extractors = new FeatureExtractor[clips.Length];
      
      var names = Array.ConvertAll(weightData, joint => joint.JointName);
      
      for (var i = 0; i < clips.Length; i++) 
        Extractors[i] = new FeatureExtractor(clips[i].Data, names, hipsName, TrajectoryTimes);

      for (var i = 1; i < clips.Length; i++)
        if (!clips[0].Data.Names.AsSpan().SequenceEqual(clips[i].Data.Names.AsSpan()))
          throw new Exception($"Clip {i} has other joint names than clip 0. All clips of one database must share one skeleton.");

      for (var i = 1; i < clips.Length; i++)
        if (!clips[0].Data.Parents.AsSpan().SequenceEqual(clips[i].Data.Parents.AsSpan()))
          throw new Exception($"Clip {i} has other joint parents than clip 0. All clips of one database must share one skeleton.");

      var weights = Extractors[0].CreateWeights(weightData, hipsVelocityWeight, trajectoryPositionWeight, trajectoryFacingWeight);
      FeatureDatabase = new FeatureDatabase(Extractors, MotionClips, weights);
      HipsIndex = Array.IndexOf(clips[0].Data.Names, hipsName);
    }

    public void Dispose() => 
      FeatureDatabase?.Dispose();
  }
}