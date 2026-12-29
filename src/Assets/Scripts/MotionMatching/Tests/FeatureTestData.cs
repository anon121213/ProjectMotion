using System;
using System.Collections.Generic;
using System.IO;
using MotionMatching.Animation;
using MotionMatching.Bvh;
using MotionMatching.Databases;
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

    private static readonly List<IDisposable> _databases = new List<IDisposable>();
    private static readonly Dictionary<MotionMatcher, float[]> _trajectoryTimes = new Dictionary<MotionMatcher, float[]>();
    private static MotionClip[] _neutralClips;

    // The rows of a database are in native memory. Nobody frees it by itself, so the fixtures call this after every test.
    public static void DisposeDatabases()
    {
      foreach (IDisposable database in _databases)
        database.Dispose();
      _databases.Clear();
      _trajectoryTimes.Clear();
    }

    public static MotionMatcher GameMatcher(MotionClip[] clips, float[] trajectoryTimes, params string[] joints)
    {
      var matcher = new MotionMatcher(GameDatabase(clips, trajectoryTimes, joints));
      _trajectoryTimes.Add(matcher, trajectoryTimes);
      return matcher;
    }

    // In the game the trajectory comes from the player. Most tests need only the simplest one: from now on the character goes
    // straight at the same speed and looks where it goes. With zero speed it stays and looks where it already looks.
    public static void Update(this MotionMatcher matcher, float deltaTime, float2 velocity, quaternion heading) =>
      matcher.Update(deltaTime, StraightTrajectory(velocity, heading, _trajectoryTimes[matcher]), heading);

    public static TrajectoryPoint[] StraightTrajectory(float2 velocity, quaternion heading, params float[] times)
    {
      float2 forward = math.mul(heading, new float3(0f, 0f, 1f)).xz;
      return Array.ConvertAll(times, time => new TrajectoryPoint
      {
        Position = velocity * time,
        Look = math.normalizesafe(velocity, forward)
      });
    }

    public static float3 Step(float z) => new float3(0f, 0f, z);

    // The smallest database: no joints and no trajectory, so a row has three features, the hips velocity x, y, z.
    public static FeatureDatabase Database(int firstFrame, int lastFrame, params float3[] steps) =>
      Database(new MotionClip(HipsClip(steps), firstFrame, lastFrame));

    // The same, but from several clips.
    public static FeatureDatabase Database(params MotionClip[] clips) =>
      Database(Array.ConvertAll(clips, clip => HipsExtractor(clip.Data)), 1f, clips);

    // The joints and the hips have weight 1.
    public static FeatureDatabase Database(FeatureExtractor[] extractors, float trajectoryWeight, params MotionClip[] clips)
    {
      var weights = new float[extractors[0].FeaturesCount];
      for (int i = 0; i < weights.Length; i++)
        weights[i] = i < extractors[0].TrajectoryStart ? 1f : trajectoryWeight;

      var database = new FeatureDatabase(extractors, new MotionClips(clips), weights);
      _databases.Add(database);
      return database;
    }

    // What the character has in the game: the joints and the hips have weight 1, the trajectory has weight 2.
    // The matcher does not look at the contacts of the feet, so any joint can be the toes here.
    public static MotionDatabase GameDatabase(MotionClip[] clips, float[] trajectoryTimes, params string[] joints)
    {
      JointWeightData[] weights = Array.ConvertAll(joints, joint => new JointWeightData(joint, 1f, 1f));
      string anyJoint = clips[0].Data.Names[^1];
      var database = new MotionDatabase(clips, weights, "Hips", anyJoint, anyJoint, trajectoryTimes, 1f, 2f, 2f);
      _databases.Add(database);
      return database;
    }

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

    // A clip made of functions: where the hips are in a frame, how a joint is rotated in it and where the character faces.
    // Without the last one the character faces where the hips do.
    public static SkeletonClip PosedClip(string[] names, int[] parents, float3[] offsets, float frameTime, int frameCount,
      Func<int, float3> hipsPosition, Func<int, string, quaternion> rotation, Func<int, quaternion> heading = null)
    {
      var hipsPositions = new float3[frameCount];
      var rotations = new quaternion[frameCount * names.Length];
      var headings = new quaternion[frameCount];
      for (int frame = 0; frame < frameCount; frame++)
      {
        hipsPositions[frame] = hipsPosition(frame);
        headings[frame] = heading?.Invoke(frame) ?? CharacterSpace.GetHeading(rotation(frame, "Hips"));
        for (int joint = 0; joint < names.Length; joint++)
          rotations[frame * names.Length + joint] = rotation(frame, names[joint]);
      }

      return new SkeletonClip(names, parents, offsets, frameTime, frameCount, Array.IndexOf(names, "Hips"), rotations, hipsPositions, headings);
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

    public static FeatureDatabase NeutralWalk(float trajectoryWeight = 1f)
    {
      SkeletonClip walk = NeutralWalkClip();
      return Database(new[] { FeetExtractor(walk) }, trajectoryWeight, new MotionClip(walk, NeutralFirstFrame, NeutralLastFrame));
    }

    public static FeatureExtractor FeetExtractor(SkeletonClip data) =>
      new FeatureExtractor(data, new[] { "LeftAnkle", "RightAnkle" }, "Hips", new[] { 0.2f, 0.4f, 0.6f });

    private static SkeletonClip ReadClip(string path)
    {
      Assume.That(File.Exists(path), $"{path} is not on this machine");
      return BvhParser.ParseBvh(File.ReadAllText(path)).ToUnityInPlace().ToSkeletonClip("Hips");
    }
  }
}
