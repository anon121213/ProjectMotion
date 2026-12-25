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
    private const string WalkPath = "../Data/100STYLE/Neutral/Neutral_FW.bvh";
    private const string RunPath = "../Data/100STYLE/Neutral/Neutral_FR.bvh";
    private const string IdlePath = "../Data/100STYLE/Neutral/Neutral_ID.bvh";

    private static MotionClip[] _neutralClips;

    public static float3 Step(float z) => new float3(0f, 0f, z);

    // The smallest database: no joints and no trajectory, so a row has three features, the hips velocity x, y, z.
    public static FeatureDatabase Database(int firstFrame, int lastFrame, params float3[] steps) =>
      new FeatureDatabase(HipsExtractor(HipsClip(steps)), firstFrame, lastFrame);

    // The same, but from several clips.
    public static FeatureDatabase Database(params MotionClip[] clips) =>
      new FeatureDatabase(Array.ConvertAll(clips, clip => HipsExtractor(clip.Data)), new MotionClips(clips));

    // One frame lasts one second, so the velocity is the step from the previous frame.
    // Frame 0 is at the origin, frame 1 is one step away, frame 2 is two steps away and so on.
    public static BvhData HipsClip(params float3[] steps)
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

      return new BvhData(
        new[] { "Hips" },
        new[] { -1 },
        new float3[1],
        new[] { 0 },
        new[] { 3 },
        new[] { BvhChannel.XPosition, BvhChannel.YPosition, BvhChannel.ZPosition },
        steps.Length + 1, 1f, motion);
    }

    private static FeatureExtractor HipsExtractor(BvhData data) =>
      new FeatureExtractor(data, Array.Empty<string>(), "Hips", Array.Empty<float>());

    // Useful frames from Frame_Cuts.csv, without the T-poses. Row 681 is frame 1008.
    public const int NeutralFirstFrame = 327;
    public const int NeutralLastFrame = 7445;
    public const int NeutralRunFirstFrame = 357;
    public const int NeutralRunLastFrame = 4227;
    private const int NeutralIdleFirstFrame = 655;
    private const int NeutralIdleLastFrame = 1555;

    public static BvhData NeutralWalkClip() => ReadClip(WalkPath);
    public static BvhData NeutralRunClip() => ReadClip(RunPath);

    // Walk, run and idle, the same clips as in the game. Nobody changes them, so the files are read only once.
    public static MotionClip[] NeutralClips() => _neutralClips ??= new[]
    {
      new MotionClip(NeutralWalkClip(), NeutralFirstFrame, NeutralLastFrame),
      new MotionClip(NeutralRunClip(), NeutralRunFirstFrame, NeutralRunLastFrame),
      new MotionClip(ReadClip(IdlePath), NeutralIdleFirstFrame, NeutralIdleLastFrame)
    };

    public static FeatureDatabase NeutralWalk(float trajectoryWeight = 1f) =>
      new FeatureDatabase(FeetExtractor(NeutralWalkClip()), NeutralFirstFrame, NeutralLastFrame, trajectoryWeight);

    public static FeatureExtractor FeetExtractor(BvhData data) =>
      new FeatureExtractor(data, new[] { "LeftAnkle", "RightAnkle" }, "Hips", new[] { 0.2f, 0.4f, 0.6f });

    private static BvhData ReadClip(string path)
    {
      Assume.That(File.Exists(path), $"{path} is not on this machine");
      return BvhParser.ParseBvh(File.ReadAllText(path)).ToUnityInPlace();
    }
  }
}
