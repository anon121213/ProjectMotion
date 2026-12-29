using System;
using System.IO;
using MotionMatching.Animation;
using MotionMatching.Databases;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  public class FeatureExtractorTests
  {
    private const float Tolerance = 1e-4f;
    private const float FrameTime = 0.5f;

    // Two joints with position and velocity, the hips velocity, two trajectory points.
    private const int FeatureCount = 23;
    private const int TrajectoryStart = 15;

    private static readonly string[] Feet = { "LeftFoot", "RightFoot" };

    // One step along Z: the hips move 0.5 m ahead, the left foot stands on the floor,
    // the right foot flies 1 m ahead and 0.1 m up. All points are in the room.
    private static readonly float3 HipsBefore = new float3(1f, 0.9f, 1.5f);
    private static readonly float3 HipsAfter = new float3(1f, 0.9f, 2f);
    private static readonly float3 LeftFoot = new float3(0.9f, 0f, 2.1f);
    private static readonly float3 RightBefore = new float3(1.1f, 0.1f, 1.3f);
    private static readonly float3 RightAfter = new float3(1.1f, 0.2f, 2.3f);

    // Where the hips go next: ahead and to the right looking 30 degrees right, then back a little looking left.
    private static readonly float3 HipsNext = new float3(1.3f, 0.8f, 2.6f);
    private static readonly float3 HipsLater = new float3(1.5f, 0.95f, 2.4f);
    private const float TurnNext = 30f;
    private const float TurnLater = -90f;

    // The feet of the future frames are not features, so they stay far away to be noticed if they get in.
    private static readonly float3 Far = new float3(7f, 3f, -4f);

    // Two bones reach every point of these tests.
    private const float BoneLength = 6f;

    // The same step in the character space, meters and meters per second.
    private static readonly float[] StepFeatures =
    {
      -0.1f, -0.9f, 0.1f, // left foot position
      0f, 0f, 0f,         // left foot velocity
      0.1f, -0.7f, 0.3f,  // right foot position
      0f, 0.2f, 2f,       // right foot velocity
      0f, 0f, 1f,         // hips velocity
      0.3f, 0.6f,         // one frame later: hips position x z
      0.5f, 0.8660254f,   // one frame later: facing x z
      0.5f, 0.4f,         // two frames later: hips position x z
      -1f, 0f,            // two frames later: facing x z
    };

    // ---------- Values and layout ----------

    [Test]
    public void Extract_Step_WritesJointsThenHipsThenTrajectory()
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
        0.3f, 0.6f, 0.5f, 0.8660254f,
        0.5f, 0.4f, -1f, 0f,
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

      SkeletonClip data = Clip(FrameTime,
        Frame(Place(HipsBefore), Place(LeftFoot), Place(RightBefore), turn + 30f, lean + 5f),
        Frame(Place(HipsAfter), Place(LeftFoot), Place(RightAfter), turn, lean),
        Frame(Place(HipsNext), Far, Far, turn + TurnNext, lean + 7f),
        Frame(Place(HipsLater), Far, Far, turn + TurnLater, lean - 12f));

      AssertFeatures(StepFeatures, Extract(data, Feet, 1));
    }

    // A character that walks sideways turns the hips away from where it faces. The features follow the facing, not the hips.
    [TestCase(0f)]
    [TestCase(90f)]
    [TestCase(-120f)]
    public void Extract_HipsAreTurnedAway_FollowsTheFacing(float turn)
    {
      float3 Place(float3 point) => math.mul(quaternion.RotateY(math.radians(turn)), point);

      SkeletonClip data = Clip(FrameTime,
        Frame(Place(HipsBefore), Place(LeftFoot), Place(RightBefore), turn + 15f, hipsTurn: 25f),
        Frame(Place(HipsAfter), Place(LeftFoot), Place(RightAfter), turn, hipsTurn: 38f),
        Frame(Place(HipsNext), Far, Far, turn + TurnNext, hipsTurn: -30f),
        Frame(Place(HipsLater), Far, Far, turn + TurnLater, hipsTurn: 12f));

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
      SkeletonClip data = Clip(FrameTime,
        Frame(Far, Far, Far),
        Frame(HipsBefore, LeftFoot, RightBefore),
        Frame(HipsAfter, LeftFoot, RightAfter),
        Frame(HipsNext, Far, Far, TurnNext),
        Frame(HipsLater, Far, Far, TurnLater),
        Frame(Far, Far, Far));

      AssertFeatures(StepFeatures, Extract(data, Feet, 2));
    }

    // ---------- Trajectory ----------

    [Test]
    public void Extract_TrajectoryTimes_FollowTheList()
    {
      var features = new float[FeatureCount];
      new FeatureExtractor(StepClip(FrameTime), Feet, "Hips", new[] { 2f * FrameTime, FrameTime }).Extract(1, features);

      AssertFeatures(new[] { 0.5f, 0.4f, -1f, 0f, 0.3f, 0.6f, 0.5f, 0.8660254f }, features[TrajectoryStart..]);
    }

    // 0.2 / 0.016667 is 11.99976: the time must be rounded, not cut to 11 frames.
    [TestCase(0.2f, 12)]
    [TestCase(0.4f, 24)]
    [TestCase(0.6f, 36)]
    public void Extract_TrajectoryTime_IsRoundedToNearestFrame(float time, int expectedFrames)
    {
      const float metersPerFrame = 0.1f;
      var frames = new Points[40];
      for (int i = 0; i < frames.Length; i++)
        frames[i] = Frame(new float3(0f, 0.9f, i * metersPerFrame), Far, Far);

      var features = new float[TrajectoryStart + 4];
      new FeatureExtractor(Clip(0.016667f, frames), Feet, "Hips", new[] { time }).Extract(1, features);

      Assert.AreEqual(expectedFrames * metersPerFrame, features[TrajectoryStart + 1], Tolerance, "trajectory position z");
    }

    // ---------- Writing to the span ----------

    // The count is a formula and the numbers are written by Extract: a new feature must change both.
    [TestCase(2, 2, 23)]
    [TestCase(1, 2, 17)]
    [TestCase(2, 1, 19)]
    [TestCase(2, 0, 15)]
    public void FeaturesCount_IsWhatExtractWrites(int joints, int times, int expected)
    {
      var extractor = new FeatureExtractor(StepClip(FrameTime), Feet[..joints], "Hips", Times(FrameTime)[..times]);
      var features = new float[100];
      Array.Fill(features, float.NaN);

      extractor.Extract(1, features);

      Assert.AreEqual(expected, Array.FindIndex(features, float.IsNaN), "numbers written by Extract");
      Assert.AreEqual(expected, extractor.FeaturesCount, "FeaturesCount");
    }

    [Test]
    public void Extract_CalledTwice_WritesFromTheStart()
    {
      var extractor = new FeatureExtractor(StepClip(FrameTime), Feet, "Hips", Times(FrameTime));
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

      new FeatureExtractor(StepClip(FrameTime), Feet, "Hips", Times(FrameTime))
        .Extract(1, all.AsSpan(FeatureCount, FeatureCount));

      AssertFeatures(StepFeatures, all.AsSpan(FeatureCount, FeatureCount).ToArray());
      for (int i = 0; i < FeatureCount; i++)
      {
        Assert.AreEqual(100f, all[i], $"cell {i} belongs to the previous frame");
        Assert.AreEqual(100f, all[FeatureCount * 2 + i], $"cell {FeatureCount * 2 + i} belongs to the next frame");
      }
    }

    // ---------- Weights ----------

    // The weights lie in the same order as the numbers of Extract: joint by joint, then the hips, then the trajectory.
    // The second call starts from the first cell again, and so does the call after Extract.
    [Test]
    public void CreateWeights_EveryWeightIsInTheCellsOfItsNumbers()
    {
      var extractor = new FeatureExtractor(StepClip(FrameTime), Feet, "Hips", Times(FrameTime));
      JointWeightData[] joints = { new JointWeightData(Feet[0], 10f, 20f), new JointWeightData(Feet[1], 11f, 21f) };
      float[] expected =
      {
        10f, 10f, 10f, 20f, 20f, 20f,
        11f, 11f, 11f, 21f, 21f, 21f,
        30f, 30f, 30f,
        40f, 40f, 50f, 50f, 40f, 40f, 50f, 50f
      };

      CollectionAssert.AreEqual(expected, extractor.CreateWeights(joints, 30f, 40f, 50f));
      CollectionAssert.AreEqual(expected, extractor.CreateWeights(joints, 30f, 40f, 50f), "second call");

      extractor.Extract(1, new float[FeatureCount]);
      CollectionAssert.AreEqual(expected, extractor.CreateWeights(joints, 30f, 40f, 50f), "after Extract");
    }

    // ---------- Bad input ----------

    // The clip has frames 0 to 3 and the trajectory looks 2 frames ahead, so only frame 1 has all its neighbours:
    // frame 0 has no previous frame, frames 2 and 3 have no frame at the end of the trajectory.
    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void Extract_FrameWithoutNeighbour_Throws(int frame)
    {
      var extractor = new FeatureExtractor(StepClip(FrameTime), Feet, "Hips", Times(FrameTime));

      Assert.Throws<ArgumentOutOfRangeException>(() => extractor.Extract(frame, new float[FeatureCount]));
    }

    // The longest time decides where the clip ends, wherever it is in the list.
    [TestCase(2)]
    [TestCase(3)]
    public void Extract_LongestTimeIsFirst_StillThrowsAtTheEnd(int frame)
    {
      var extractor = new FeatureExtractor(StepClip(FrameTime), Feet, "Hips", new[] { 2f * FrameTime, FrameTime });

      Assert.Throws<ArgumentOutOfRangeException>(() => extractor.Extract(frame, new float[FeatureCount]));
    }

    [TestCase("LeftHand")]
    [TestCase("Left")]
    [TestCase("leftfoot")]
    public void Constructor_UnknownJoint_ThrowsWithItsName(string joint)
    {
      SkeletonClip data = StepClip(FrameTime);

      var exception = Assert.Throws<InvalidDataException>(() =>
        new FeatureExtractor(data, new[] { joint }, "Hips", Times(FrameTime)));
      StringAssert.Contains(joint, exception.Message);
    }

    [Test]
    public void Constructor_UnknownHips_ThrowsWithItsName()
    {
      SkeletonClip data = StepClip(FrameTime);

      var exception = Assert.Throws<InvalidDataException>(() =>
        new FeatureExtractor(data, Feet, "Pelvis", Times(FrameTime)));
      StringAssert.Contains("Pelvis", exception.Message);
    }

    // ---------- Real file ----------

    // The right ankle is almost at the same place in both frames, only the velocity tells them apart.
    [Test]
    public void Extract_NeutralWalk_TellsStandingFootFromFlying()
    {
      FeatureExtractor extractor = NeutralWalk();
      var standing = new float[21];
      var flying = new float[21];
      extractor.Extract(968, standing);
      extractor.Extract(1008, flying);

      Assert.AreEqual(standing[2], flying[2], 0.1f, "position z");
      Assert.Less(math.length(new float3(standing[3], standing[4], standing[5])), 0.1f, "standing foot speed");
      Assert.Greater(flying[5], 2f, "flying foot velocity z");
    }

    // At frame 1008 the character walks straight, at frame 2000 it turns left.
    [Test]
    public void Extract_NeutralWalk_TellsStraightFromTurn()
    {
      FeatureExtractor extractor = NeutralWalk();
      var straight = new float[21];
      var turning = new float[21];
      extractor.Extract(1008, straight);
      extractor.Extract(2000, turning);

      // The last trajectory point, 0.6 s ahead: position x z, facing x z.
      Assert.Greater(straight[18], 0.5f, "straight: position z");
      Assert.Greater(straight[20], 0.99f, "straight: still looks ahead");
      Assert.Less(turning[19], -0.8f, "turning: looks left");
    }

    // ---------- Helpers ----------

    // One joint: 9 numbers, then 12 of the trajectory.
    private static FeatureExtractor NeutralWalk() =>
      new FeatureExtractor(FeatureTestData.NeutralWalkClip(), new[] { "RightAnkle" }, "Hips", new[] { 0.2f, 0.4f, 0.6f });

    // One and two frames ahead.
    private static float[] Times(float frameTime) => new[] { frameTime, 2f * frameTime };

    private static float[] Extract(SkeletonClip data, string[] joints, int frame)
    {
      var features = new float[FeatureCount];
      new FeatureExtractor(data, joints, "Hips", Times(data.FrameTime)).Extract(frame, features);
      return features;
    }

    private static SkeletonClip StepClip(float frameTime) => Clip(frameTime,
      Frame(HipsBefore, LeftFoot, RightBefore),
      Frame(HipsAfter, LeftFoot, RightAfter),
      Frame(HipsNext, Far, Far, TurnNext),
      Frame(HipsLater, Far, Far, TurnLater));

    // Where the hips and the feet are in one frame, in the room, how the hips are turned and where the character faces.
    private struct Points
    {
      public float3 Hips;
      public float3 Left;
      public float3 Right;
      public quaternion HipsRotation;
      public quaternion Heading;
    }

    private static Points Frame(float3 hips, float3 left, float3 right, float turn = 0f, float lean = 0f, float hipsTurn = 0f) =>
      new Points
      {
        Hips = hips, Left = left, Right = right,
        HipsRotation = FeatureTestData.Rotation(new float3(lean, turn + hipsTurn, 0f)),
        Heading = FeatureTestData.Rotation(new float3(0f, turn, 0f))
      };

    // The first joint of a skeleton is not always the hips: here it is a root that stays at the origin.
    // Only the hips can be moved, other joints can only be turned. So a foot is the end of a leg of two bones,
    // which hangs under the root and bends until the foot is at its point.
    private static SkeletonClip Clip(float frameTime, params Points[] frames)
    {
      var bone = new float3(0f, 0f, BoneLength);
      return FeatureTestData.PosedClip(
        new[] { "Root", "Hips", "LeftLeg", "LeftKnee", "LeftFoot", "RightLeg", "RightKnee", "RightFoot" },
        new[] { -1, 0, 0, 2, 3, 0, 5, 6 },
        new[] { float3.zero, float3.zero, float3.zero, bone, bone, float3.zero, bone, bone },
        frameTime, frames.Length,
        frame => frames[frame].Hips,
        (frame, joint) => joint switch
        {
          "Hips" => frames[frame].HipsRotation,
          "LeftLeg" => LegRotation(frames[frame].Left),
          "LeftKnee" => KneeRotation(frames[frame].Left),
          "RightLeg" => LegRotation(frames[frame].Right),
          "RightKnee" => KneeRotation(frames[frame].Right),
          _ => quaternion.identity
        },
        frame => frames[frame].Heading);
    }

    // The leg looks at the point and leans back by half of the knee, so the foot stays on the line to the point.
    private static quaternion LegRotation(float3 foot) =>
      math.mul(quaternion.LookRotation(math.normalize(foot), math.up()), quaternion.RotateX(-HalfKnee(foot)));

    private static quaternion KneeRotation(float3 foot) => quaternion.RotateX(2f * HalfKnee(foot));

    private static float HalfKnee(float3 foot) => math.acos(math.length(foot) / (2f * BoneLength));

    private static void AssertFeatures(float[] expected, float[] actual)
    {
      Assert.AreEqual(expected.Length, actual.Length, "feature count");
      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"feature {i}");
    }
  }
}
