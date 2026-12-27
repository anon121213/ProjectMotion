using System;
using Unity.Mathematics;

namespace MotionMatching.Features
{
  internal static class DesiredTrajectory
  {
    private const int FeaturesCount = FeatureExtractor.FeaturesPerTrajectory;
    
    public static void Write(float2 velocity, float2 look, float[] times, Span<float> trajectory)
    {
      for (var i = 0; i < times.Length; i++)
      {
        trajectory[FeaturesCount * i] = velocity.x * times[i];
        trajectory[FeaturesCount * i + 1] = velocity.y * times[i];
        trajectory[FeaturesCount * i + 2] = look.x;
        trajectory[FeaturesCount * i + 3] = look.y;
      }
    }
  }
}