using System;
using MotionMatching.Features;

namespace MotionMatching.Databases
{
  internal sealed class MotionDatabase : IDisposable
  {
    private readonly MotionClip[] _clips;

    
    public int HipsIndex { get; }
    public int LeftToesIndex { get; }
    public int RightToesIndex { get; }
    public float[] TrajectoryTimes { get; }
    public bool[][] LeftFootContacts { get; }
    public bool[][] RightFootContacts { get; }
    public MotionClips MotionClips { get; }
    public FeatureDatabase FeatureDatabase { get; }
    public FeatureExtractor[] Extractors { get; }
    
    public ReadOnlySpan<MotionClip> Clips => _clips;

    public MotionDatabase(MotionClip[] clips, JointWeightData[] weightData, string hipsName, string leftToesName, string rightToesName,
      float[] trajectoryTimes, float hipsVelocityWeight, float trajectoryPositionWeight, float trajectoryFacingWeight)
    {
      _clips = clips;
      TrajectoryTimes = trajectoryTimes;
      
      MotionClips = new MotionClips(clips);
      Extractors = new FeatureExtractor[clips.Length];
      LeftFootContacts = new bool[clips.Length][];
      RightFootContacts = new bool[clips.Length][];
      
      var names = Array.ConvertAll(weightData, joint => joint.JointName);
      LeftToesIndex = Array.IndexOf(clips[0].Data.Names, leftToesName);
      RightToesIndex = Array.IndexOf(clips[0].Data.Names, rightToesName);
      HipsIndex = Array.IndexOf(clips[0].Data.Names, hipsName);

      if (LeftToesIndex == -1)
        throw new Exception($"Left toes with name {leftToesName} not found.");

      if (RightToesIndex == -1)
        throw new Exception($"Right toes with name {rightToesName} not found.");
      
      if (HipsIndex == -1)
        throw new Exception($"Hips with name {hipsName} not found.");
      
      for (var i = 1; i < clips.Length; i++)
        if (!clips[0].Data.Names.AsSpan().SequenceEqual(clips[i].Data.Names.AsSpan()))
          throw new Exception($"Clip {i} has other joint names than clip 0. All clips of one database must share one skeleton.");

      for (var i = 1; i < clips.Length; i++)
        if (!clips[0].Data.Parents.AsSpan().SequenceEqual(clips[i].Data.Parents.AsSpan()))
          throw new Exception($"Clip {i} has other joint parents than clip 0. All clips of one database must share one skeleton.");

      for (var i = 0; i < clips.Length; i++) 
        Extractors[i] = new FeatureExtractor(clips[i].Data, names, hipsName, TrajectoryTimes);
      
      var weights = Extractors[0].CreateWeights(weightData, hipsVelocityWeight, trajectoryPositionWeight, trajectoryFacingWeight);
      FeatureDatabase = new FeatureDatabase(Extractors, MotionClips, weights);
      
      for (var i = 0; i < clips.Length; i++)
      {
        LeftFootContacts[i] = FootContacts.Detect(clips[i].Data, LeftToesIndex);
        RightFootContacts[i] = FootContacts.Detect(clips[i].Data, RightToesIndex);
      }
    }

    public void Dispose() => 
      FeatureDatabase?.Dispose();
  }
}