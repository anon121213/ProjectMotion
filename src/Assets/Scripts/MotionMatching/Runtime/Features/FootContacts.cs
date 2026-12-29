using MotionMatching.Animation;
using Unity.Mathematics;

namespace MotionMatching.Features
{
  internal static class FootContacts
  {
    private const float MaxSpeed = 0.5f;
    private const float MaxHeightAboveLowest = 0.04f;
    
    public static bool[] Detect(SkeletonClip clip, int toesIndex)
    {
      var isStanding = new bool[clip.FrameCount];
      var speeds =  new float[clip.FrameCount];
      var heights =  new float[clip.FrameCount];

      var lowestHeight = float.MaxValue;
      
      var positions = new float3[clip.Parents.Length];
      var rotations = new quaternion[clip.Parents.Length];
      
      var toesPositions = new float3[clip.FrameCount];

      for (var frame = 0; frame < clip.FrameCount; frame++)
      {
        ForwardKinematics.ComputePose(clip, frame, positions, rotations);
        toesPositions[frame] = positions[toesIndex];

        if (lowestHeight > positions[toesIndex].y) 
          lowestHeight = positions[toesIndex].y;
        
        heights[frame] = positions[toesIndex].y;

        if (frame == 0)
          continue;
        
        var speed = math.length((toesPositions[frame] - toesPositions[frame - 1]).xz) / clip.FrameTime;
        speeds[frame] = speed;
      }

      speeds[0] = speeds[1];
      
      for (var frame = 0; frame < clip.FrameCount; frame++)
        isStanding[frame] = speeds[frame] < MaxSpeed && heights[frame] < MaxHeightAboveLowest + lowestHeight;
      
      return isStanding;
    }
  }
}