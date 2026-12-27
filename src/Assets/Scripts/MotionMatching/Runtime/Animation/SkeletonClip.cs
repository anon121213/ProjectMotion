using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal sealed class SkeletonClip
  {
    public string[] Names { get; }
    public int[] Parents { get; }
    public float3[] Offsets { get; }

    public float FrameTime { get; }
    public int FrameCount { get; }
    public int HipsIndex { get; }

    public quaternion[] Rotations { get; }
    public float3[] HipsPositions { get; }

    public SkeletonClip(string[] names, int[] parents, float3[] offsets, float frameTime, 
      int frameCount, int hipsIndex, quaternion[] rotations, float3[] hipsPositions)
    {
      Names = names;
      Parents = parents;
      Offsets = offsets;
      FrameTime = frameTime;
      FrameCount = frameCount;
      HipsIndex = hipsIndex;
      Rotations = rotations;
      HipsPositions = hipsPositions;
    }
  }
}