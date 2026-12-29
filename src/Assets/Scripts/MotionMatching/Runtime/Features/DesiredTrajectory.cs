using System;
using Unity.Mathematics;

namespace MotionMatching.Features
{
  internal static class DesiredTrajectory
  {
    private const int FeaturesCount = FeatureExtractor.FeaturesPerTrajectory;
    
    public static void Write(ReadOnlySpan<TrajectoryPoint> points, quaternion heading, Span<float> trajectory)
    {
      for (var i = 0; i < points.Length; i++)
      {
        var position = points[i].Position;
        var look = points[i].Look;
        var localPosition = CharacterSpace.GetLocalDirection(new float3(position.x, 0, position.y), heading).xz;
        var localLook = CharacterSpace.GetLocalDirection(new float3(look.x, 0, look.y), heading).xz;

        trajectory[FeaturesCount * i] = localPosition.x;
        trajectory[FeaturesCount * i + 1] = localPosition.y;
        trajectory[FeaturesCount * i + 2] = localLook.x;
        trajectory[FeaturesCount * i + 3] = localLook.y;
      }
    }
  }
}