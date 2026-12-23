using System;
using System.Collections.Generic;
using System.IO;
using MotionMatching.Bvh;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  public class FeatureExtractorTests
  {
    private const float Tolerance = 1e-4f;
    private const float FrameTime = 0.5f;
    private const string FilePath = "../Data/100STYLE/Neutral/Neutral_FW.bvh";

    // Two joints with position and velocity, then the hips velocity.
    private const int FeatureCount = 15;

    private static readonly string[] Feet = { "LeftFoot", "RightFoot" };

    // One step along Z: the hips move 0.5 m ahead, the left foot stands on the floor,
    // the right foot flies 1 m ahead and 0.1 m up. All points are in the room.
    private static readonly float3 HipsBefore = new float3(1f, 0.9f, 1.5f);
    private static readonly float3 HipsAfter = new float3(1f, 0.9f, 2f);
    private static readonly float3 LeftFoot = new float3(0.9f, 0f, 2.1f);
    private static readonly float3 RightBefore = new float3(1.1f, 0.1f, 1.3f);
    private static readonly float3 RightAfter = new float3(1.1f, 0.2f, 2.3f);

    // The same step in the character space, meters and meters per second.
    private static readonly float[] StepFeatures =
    {
      -0.1f, -0.9f, 0.1f, // left foot position
      0f, 0f, 0f,         // left foot velocity
      0.1f, -0.7f, 0.3f,  // right foot position
      0f, 0.2f, 2f,       // right foot velocity
      0f, 0f, 1f,         // hips velocity
    };

    // ---------- Values and layout ----------

    [Test]
    public void Extract_Step_WritesEveryJointThenHips()
    {
      AssertFeatures(StepFeatures, Extract(StepClip(FrameTime), Feet, 1));
    }

    [Test]
    public void Extract_OtherJointOrder_FollowsTheList()
    {
      float[] actual = Extract(StepClip(FrameTime), new[] { "RightFoot", "LeftFoot" }, 1);

      AssertFeatures(new[]
      {
        0.1f, -0.7f, 0.3f,
        0f, 0.2f, 2f,
        -0.1f, -0.9f, 0.1f,
        0f, 0f, 0f,
        0f, 0f, 1f,
      }, actual);
    }

    // The hips lean and look another way one frame earlier: only the turn of the current frame matters.
    [TestCase(0f, 0f)]
    [TestCase(90f, 0f)]
    [TestCase(180f, 0f)]
    [TestCase(-90f, 0f)]
    [TestCase(90f, 19f)]
    [TestCase(-120f, -10f)]
    public void Extract_TurnedCharacterInOtherPlace_ReturnsSameFeatures(float turn, float lean)
    {
      var room = new float3(-3f, 0f, 5f);
      float3 Place(float3 point) => room + math.mul(quaternion.RotateY(math.radians(turn)), point);

      BvhData data = Clip(FrameTime,
        Frame(Place(HipsBefore), Place(LeftFoot), Place(RightBefore), turn + 30f, lean + 5f),
        Frame(Place(HipsAfter), Place(LeftFoot), Place(RightAfter), turn, lean));

      AssertFeatures(StepFeatures, Extract(data, Feet, 1));
    }

    // ---------- Velocity ----------

    [TestCase(0.5f, 2f, 1f)]
    [TestCase(0.25f, 4f, 2f)]
    public void Extract_Velocity_IsPerSecond(float frameTime, float expectedFoot, float expectedHips)
    {
      float[] actual = Extract(StepClip(frameTime), Feet, 1);

      Assert.AreEqual(expectedFoot, actual[11], Tolerance, "right foot velocity z");
      Assert.AreEqual(expectedHips, actual[14], Tolerance, "hips velocity z");
    }

    [Test]
    public void Extract_Velocity_UsesPreviousFrame()
    {
      var far = new float3(7f, 3f, -4f);
      BvhData data = Clip(FrameTime,
        Frame(far, far, far),
        Frame(HipsBefore, LeftFoot, RightBefore),
        Frame(HipsAfter, LeftFoot, RightAfter),
        Frame(far, far, far));

      AssertFeatures(StepFeatures, Extract(data, Feet, 2));
    }

    // ---------- Writing to the span ----------

    [Test]
    public void Extract_CalledTwice_WritesFromTheStart()
    {
      var extractor = new FeatureExtractor(StepClip(FrameTime), Feet, "Hips");
      var features = new float[FeatureCount];

      extractor.Extract(1, features);
      extractor.Extract(1, features);

      AssertFeatures(StepFeatures, features);
    }

    // This is how the database will use it: a window into one big array.
    [Test]
    public void Extract_WindowOfBigArray_KeepsNeighbours()
    {
      var all = new float[FeatureCount * 3];
      Array.Fill(all, 100f);

      new FeatureExtractor(StepClip(FrameTime), Feet, "Hips").Extract(1, all.AsSpan(FeatureCount, FeatureCount));

      AssertFeatures(StepFeatures, all.AsSpan(FeatureCount, FeatureCount).ToArray());
      for (int i = 0; i < FeatureCount; i++)
      {
        Assert.AreEqual(100f, all[i], $"cell {i} belongs to the previous frame");
        Assert.AreEqual(100f, all[FeatureCount * 2 + i], $"cell {FeatureCount * 2 + i} belongs to the next frame");
      }
    }

    // ---------- Bad input ----------

    // The clip has frames 0 and 1. Frame 0 has no previous frame, so it has no velocity.
    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(2)]
    public void Extract_FrameWithoutNeighbour_Throws(int frame)
    {
      var extractor = new FeatureExtractor(StepClip(FrameTime), Feet, "Hips");

      Assert.Throws<ArgumentOutOfRangeException>(() => extractor.Extract(frame, new float[FeatureCount]));
    }

    [TestCase("LeftHand")]
    [TestCase("Left")]
    [TestCase("leftfoot")]
    public void Constructor_UnknownJoint_ThrowsWithItsName(string joint)
    {
      BvhData data = StepClip(FrameTime);

      var exception = Assert.Throws<InvalidDataException>(() => new FeatureExtractor(data, new[] { joint }, "Hips"));
      StringAssert.Contains(joint, exception.Message);
    }

    [Test]
    public void Constructor_UnknownHips_ThrowsWithItsName()
    {
      BvhData data = StepClip(FrameTime);

      var exception = Assert.Throws<InvalidDataException>(() => new FeatureExtractor(data, Feet, "Pelvis"));
      StringAssert.Contains("Pelvis", exception.Message);
    }

    // ---------- Real file ----------

    // The right ankle is almost at the same place in both frames, only the velocity tells them apart.
    [Test]
    public void Extract_NeutralWalk_TellsStandingFootFromFlying()
    {
      Assume.That(File.Exists(FilePath), $"{FilePath} is not on this machine");
      BvhData data = BvhParser.ParseBvh(File.ReadAllText(FilePath)).ToUnityInPlace();
      var joints = new[] { "RightAnkle" };

      var standing = new float[9];
      var flying = new float[9];
      var extractor = new FeatureExtractor(data, joints, "Hips");
      extractor.Extract(968, standing);
      extractor.Extract(1008, flying);

      Assert.AreEqual(standing[2], flying[2], 0.1f, "position z");
      Assert.Less(math.length(new float3(standing[3], standing[4], standing[5])), 0.1f, "standing foot speed");
      Assert.Greater(flying[5], 2f, "flying foot velocity z");
    }

    // ---------- Helpers ----------

    private static float[] Extract(BvhData data, string[] joints, int frame)
    {
      var features = new float[FeatureCount];
      new FeatureExtractor(data, joints, "Hips").Extract(frame, features);
      return features;
    }

    private static BvhData StepClip(float frameTime) => Clip(frameTime,
      Frame(HipsBefore, LeftFoot, RightBefore),
      Frame(HipsAfter, LeftFoot, RightAfter));

    private static float[] Frame(float3 hips, float3 left, float3 right, float turn = 0f, float lean = 0f) => new[]
    {
      hips.x, hips.y, hips.z, turn, lean,
      left.x, left.y, left.z,
      right.x, right.y, right.z,
    };

    // Every joint hangs right under a root that stays at the origin, so channel values are points in the room.
    // The hips are joint 1 here: the first joint of a skeleton is not always the hips.
    private static BvhData Clip(float frameTime, params float[][] frames)
    {
      var motion = new List<float>();
      foreach (float[] frame in frames)
        motion.AddRange(frame);

      return new BvhData(
        new[] { "Root", "Hips", "LeftFoot", "RightFoot" },
        new[] { -1, 0, 0, 0 },
        new float3[4],
        new[] { 0, 0, 5, 8 },
        new[] { 0, 5, 3, 3 },
        new[]
        {
          BvhChannel.XPosition, BvhChannel.YPosition, BvhChannel.ZPosition, BvhChannel.YRotation, BvhChannel.XRotation,
          BvhChannel.XPosition, BvhChannel.YPosition, BvhChannel.ZPosition,
          BvhChannel.XPosition, BvhChannel.YPosition, BvhChannel.ZPosition,
        },
        frames.Length, frameTime, motion.ToArray());
    }

    private static void AssertFeatures(float[] expected, float[] actual)
    {
      Assert.AreEqual(expected.Length, actual.Length, "feature count");
      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"feature {i}");
    }
  }
}
