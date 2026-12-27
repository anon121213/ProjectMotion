using System;
using System.IO;
using MotionMatching.Animation;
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
    public static SkeletonClip HipsClip(params float3[] steps)
    {
      var positions = new float3[steps.Length + 1];
      for (int i = 0; i < steps.Length; i++)
        positions[i + 1] = positions[i] + steps[i];

      return PosedClip(new[] { "Hips" }, new[] { -1 }, new float3[1], 1f, positions.Length,
        frame => positions[frame], (frame, joint) => quaternion.identity);
    }

    // A clip made of two functions: where the hips are in a frame, and how a joint is rotated in it.
    public static SkeletonClip PosedClip(string[] names, int[] parents, float3[] offsets, float frameTime, int frameCount,
      Func<int, float3> hipsPosition, Func<int, string, quaternion> rotation)
    {
      var hipsPositions = new float3[frameCount];
      var rotations = new quaternion[frameCount * names.Length];
      for (int frame = 0; frame < frameCount; frame++)
      {
        hipsPositions[frame] = hipsPosition(frame);
        for (int joint = 0; joint < names.Length; joint++)
          rotations[frame * names.Length + joint] = rotation(frame, names[joint]);
      }

      return new SkeletonClip(names, parents, offsets, frameTime, frameCount, Array.IndexOf(names, "Hips"), rotations, hipsPositions);
    }

    // x is the lean forward, y is the turn to the right, z lifts the right side.
    public static quaternion Rotation(float3 degrees) => quaternion.EulerZXY(math.radians(degrees));

    private static FeatureExtractor HipsExtractor(SkeletonClip data) =>
      new FeatureExtractor(data, Array.Empty<string>(), "Hips", Array.Empty<float>());

    // Useful frames from Frame_Cuts.csv, without the T-poses. Row 681 is frame 1008.
    public const int NeutralFirstFrame = 327;
    public const int NeutralLastFrame = 7445;
    public const int NeutralRunFirstFrame = 357;
    public const int NeutralRunLastFrame = 4227;
    private const int NeutralIdleFirstFrame = 655;
    private const int NeutralIdleLastFrame = 1555;

    public static SkeletonClip NeutralWalkClip() => ReadClip(WalkPath);
    public static SkeletonClip NeutralRunClip() => ReadClip(RunPath);

    // Walk, run and idle, the same clips as in the game. Nobody changes them, so the files are read only once.
    public static MotionClip[] NeutralClips() => _neutralClips ??= new[]
    {
      new MotionClip(NeutralWalkClip(), NeutralFirstFrame, NeutralLastFrame),
      new MotionClip(NeutralRunClip(), NeutralRunFirstFrame, NeutralRunLastFrame),
      new MotionClip(ReadClip(IdlePath), NeutralIdleFirstFrame, NeutralIdleLastFrame)
    };

    public static FeatureDatabase NeutralWalk(float trajectoryWeight = 1f) =>
      new FeatureDatabase(FeetExtractor(NeutralWalkClip()), NeutralFirstFrame, NeutralLastFrame, trajectoryWeight);

    public static FeatureExtractor FeetExtractor(SkeletonClip data) =>
      new FeatureExtractor(data, new[] { "LeftAnkle", "RightAnkle" }, "Hips", new[] { 0.2f, 0.4f, 0.6f });

    private static SkeletonClip ReadClip(string path)
    {
      Assume.That(File.Exists(path), $"{path} is not on this machine");
      return BvhParser.ParseBvh(File.ReadAllText(path)).ToUnityInPlace().ToSkeletonClip("Hips");
    }
  }
}
