using System;
using System.IO;
using MotionMatching.Bvh;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  internal static class FeatureTestData
  {
    private const string FilePath = "../Data/100STYLE/Neutral/Neutral_FW.bvh";

    public static float3 Step(float z) => new float3(0f, 0f, z);

    // The smallest database: no joints and no trajectory, so a row has three features, the hips velocity x, y, z.
    // One frame lasts one second, so the velocity is the step from the previous frame.
    // Frame 0 is at the origin, frame 1 is one step away, frame 2 is two steps away and so on.
    public static FeatureDatabase Database(int firstFrame, int lastFrame, params float3[] steps)
    {
      var motion = new float[(steps.Length + 1) * 3];
      float3 position = float3.zero;
      for (int i = 0; i < steps.Length; i++)
      {
        position += steps[i];
        motion[(i + 1) * 3] = position.x;
        motion[(i + 1) * 3 + 1] = position.y;
        motion[(i + 1) * 3 + 2] = position.z;
      }

      var data = new BvhData(
        new[] { "Hips" },
        new[] { -1 },
        new float3[1],
        new[] { 0 },
        new[] { 3 },
        new[] { BvhChannel.XPosition, BvhChannel.YPosition, BvhChannel.ZPosition },
        steps.Length + 1, 1f, motion);

      var extractor = new FeatureExtractor(data, Array.Empty<string>(), "Hips", Array.Empty<float>());
      return new FeatureDatabase(extractor, firstFrame, lastFrame);
    }

    // Useful frames from Frame_Cuts.csv, without the T-poses. Row 681 is frame 1008.
    public const int NeutralFirstFrame = 327;
    public const int NeutralLastFrame = 7445;

    public static BvhData NeutralWalkClip()
    {
      Assume.That(File.Exists(FilePath), $"{FilePath} is not on this machine");
      return BvhParser.ParseBvh(File.ReadAllText(FilePath)).ToUnityInPlace();
    }

    public static FeatureDatabase NeutralWalk()
    {
      var extractor = new FeatureExtractor(NeutralWalkClip(), new[] { "LeftAnkle", "RightAnkle" }, "Hips", new[] { 0.2f, 0.4f, 0.6f });
      return new FeatureDatabase(extractor, NeutralFirstFrame, NeutralLastFrame);
    }
  }
}
