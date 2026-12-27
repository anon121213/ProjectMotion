using System;
using MotionMatching.Features;

namespace MotionMatching.Databases
{
  internal sealed class MotionDatabase : IDisposable
  {
    private const float TrajectoryWeight = 2f;

    private readonly MotionClip[] _clips;

    public int HipsIndex { get; }
    public float[] TrajectoryTimes { get; }
    public MotionClips MotionClips { get; }
    public FeatureDatabase FeatureDatabase { get; }
    public FeatureExtractor[] Extractors { get; }
    
    public ReadOnlySpan<MotionClip> Clips => _clips;

    public MotionDatabase(MotionClip[] clips, string[] jointNames, string hipsName, float[] trajectoryTimes)
    {
      _clips = clips;
      TrajectoryTimes = trajectoryTimes;
      
      MotionClips = new MotionClips(clips);
      Extractors = new FeatureExtractor[clips.Length];
      
      for (var i = 0; i < clips.Length; i++) 
        Extractors[i] = new FeatureExtractor(clips[i].Data, jointNames, hipsName, TrajectoryTimes);
      
      FeatureDatabase = new FeatureDatabase(Extractors, MotionClips, TrajectoryWeight);
      HipsIndex = Array.IndexOf(clips[0].Data.Names, hipsName);
    }

    public void Dispose() => 
      FeatureDatabase?.Dispose();
  }
}