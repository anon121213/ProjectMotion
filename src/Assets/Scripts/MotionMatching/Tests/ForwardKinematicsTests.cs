using MotionMatching.Animation;
using MotionMatching.Bvh;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  public class ForwardKinematicsTests
  {
    // Positions are in centimeters here, so this is a hundredth of a millimeter.
    private const float PositionTolerance = 1e-3f;
    private const float RotationTolerance = 1e-4f;

    // ---------- Local rotation ----------

    [Test]
    public void GetLocalRotation_ZeroAngles_ReturnsIdentity()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);

      for (int joint = 0; joint < data.Parents.Length; joint++)
        AssertRotation(quaternion.identity, ForwardKinematics.GetLocalRotation(data, 0, joint), data.Names[joint]);
    }

    // LeftLeg in frame 1: Y = 11, X = 12, Z = 13 degrees, multiplied in the file order.
    // A joint far from the root also proves that its own channels are read, not the root ones.
    [Test]
    public void GetLocalRotation_ThreeAngles_FollowsChannelOrderFromFile()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      var expected = new quaternion(0.114169f, 0.082929f, 0.102111f, 0.984714f);
      AssertRotation(expected, ForwardKinematics.GetLocalRotation(data, 1, 5), "LeftLeg");
    }

    // ---------- Pose without rotations ----------

    // Frame 0 of the test skeleton has zero rotations: world position = sum of offsets up to the root.
    [Test]
    public void ComputePose_ZeroRotations_ReturnsSumOfOffsets()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      var expected = new[]
      {
        new float3(0f, 90f, 0f),                  // Hips
        new float3(0f, 102.953391f, -0.028419f),  // Spine
        new float3(0f, 113.233645f, 0.023203f),   // Head
        new float3(0f, 130.354982f, 0.062506f),   // Head_End
        new float3(9f, 88f, 0f),                  // LeftUpLeg
        new float3(9f, 46f, 0f),                  // LeftLeg
        new float3(9f, 6f, 0f),                   // LeftLeg_End
      };

      AssertPositions(expected, Compute(data, 0).positions, data.Names);
    }

    [Test]
    public void ComputePose_SecondFrame_ReadsRootFromThatFrame()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      AssertFloat3(new float3(1f, 91f, 2f), Compute(data, 1).positions[0], "Hips");
    }

    [Test]
    public void ComputePose_RotationChannelBeforePosition_ReadsPositionByType()
    {
      BvhData data = BvhParser.ParseBvh(SingleJoint("0 0 0"));
      AssertFloat3(new float3(1f, 0f, 2f), Compute(data, 0).positions[0], "Hips");
    }

    [Test]
    public void ComputePose_RootWithOffset_AddsOffsetToMotion()
    {
      BvhData data = BvhParser.ParseBvh(SingleJoint("0 5 0"));
      AssertFloat3(new float3(1f, 5f, 2f), Compute(data, 0).positions[0], "Hips");
    }

    // ---------- Pose with rotations ----------

    [Test]
    public void ComputePose_JointWithoutOwnRotation_InheritsParentRotation()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      quaternion[] rotations = Compute(data, 1).rotations;
      AssertRotation(rotations[5], rotations[6], "LeftLeg_End");
    }

    // The character turns its back: the left leg moves from x = 9 to x = -9, heights stay the same.
    [Test]
    public void ComputePose_HipsTurnedAround_MovesChildrenToOtherSide()
    {
      BvhData data = BvhParser.ParseBvh(
        BvhTestData.TwoBranchSkeleton.Replace("0 90 0 0 0 0", "0 90 0 180 0 0"));
      var expected = new[]
      {
        new float3(0f, 90f, 0f),                  // Hips
        new float3(0f, 102.953391f, 0.028419f),   // Spine
        new float3(0f, 113.233645f, -0.023203f),  // Head
        new float3(0f, 130.354982f, -0.062506f),  // Head_End
        new float3(-9f, 88f, 0f),                 // LeftUpLeg
        new float3(-9f, 46f, 0f),                 // LeftLeg
        new float3(-9f, 6f, 0f),                  // LeftLeg_End
      };

      AssertPositions(expected, Compute(data, 0).positions, data.Names);
    }

    // Every joint is rotated in frame 1. The reference pose was computed by a separate script.
    [Test]
    public void ComputePose_AllJointsRotated_MatchesReferenceRotations()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      var expected = new[]
      {
        new quaternion(0.189308f, 0.038135f, 0.239298f, 0.951549f), // Hips
        new quaternion(0.205040f, 0.045283f, 0.264821f, 0.941158f), // Spine
        new quaternion(0.240825f, 0.077386f, 0.316433f, 0.914267f), // Head
        new quaternion(0.240825f, 0.077386f, 0.316433f, 0.914267f), // Head_End
        new quaternion(0.248168f, 0.094207f, 0.315543f, 0.911027f), // LeftUpLeg
        new quaternion(0.331837f, 0.179002f, 0.413570f, 0.828735f), // LeftLeg
        new quaternion(0.331837f, 0.179002f, 0.413570f, 0.828735f), // LeftLeg_End
      };

      quaternion[] actual = Compute(data, 1).rotations;

      for (int joint = 0; joint < expected.Length; joint++)
        AssertRotation(expected[joint], actual[joint], data.Names[joint]);
    }

    [Test]
    public void ComputePose_AllJointsRotated_MatchesReferencePositions()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      var expected = new[]
      {
        new float3(1f, 91f, 2f),                             // Hips
        new float3(-4.716689f, 101.551159f, 6.876848f),      // Spine
        new float3(-9.640258f, 109.506419f, 11.138139f),     // Head
        new float3(-18.897105f, 121.197686f, 19.550438f),    // Head_End
        new float3(9.825016f, 93.601021f, 1.405210f),        // LeftUpLeg
        new float3(32.008477f, 65.138008f, -20.083181f),     // LeftLeg
        new float3(54.675685f, 47.630487f, -48.006010f),     // LeftLeg_End
      };

      AssertPositions(expected, Compute(data, 1).positions, data.Names);
    }

    // ---------- Buffers ----------

    [Test]
    public void ComputePose_ReusedBuffers_OverwritePreviousPose()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      var positions = new float3[data.Parents.Length];
      var rotations = new quaternion[data.Parents.Length];

      ForwardKinematics.ComputePose(data, 1, positions, rotations);
      ForwardKinematics.ComputePose(data, 0, positions, rotations);

      var expected = Compute(data, 0);
      AssertPositions(expected.positions, positions, data.Names);
      for (int joint = 0; joint < rotations.Length; joint++)
        AssertRotation(expected.rotations[joint], rotations[joint], data.Names[joint]);
    }

    // ---------- Skeleton clip ----------

    // The rotations lie frame after frame, three joints in each.
    [TestCase(0, 0f, 10f, 20f)]
    [TestCase(1, 30f, 40f, 50f)]
    [TestCase(2, 60f, 70f, 80f)]
    public void ReadLocalPose_SkeletonClip_TakesRotationsOfThatFrame(int frame, float root, float hips, float knee)
    {
      var rotations = new quaternion[3];
      ForwardKinematics.ReadLocalPose(SmallClip(), frame, new float3[3], rotations);

      AssertRotation(Turn(root), rotations[0], "Root");
      AssertRotation(Turn(hips), rotations[1], "Hips");
      AssertRotation(Turn(knee), rotations[2], "Knee");
    }

    // The bones keep their length in every frame. The place of the hips is already full, their offset is not added to it.
    [TestCase(0, 100f)]
    [TestCase(1, 200f)]
    [TestCase(2, 300f)]
    public void ReadLocalPose_SkeletonClip_OnlyTheHipsMove(int frame, float hipsHeight)
    {
      var positions = new float3[3];
      ForwardKinematics.ReadLocalPose(SmallClip(), frame, positions, new quaternion[3]);

      AssertPositions(new[] { new float3(1f, 2f, 3f), new float3(-5f, hipsHeight, 7f), new float3(0f, -40f, 0f) },
        positions, SmallClip().Names);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void ComputePose_SkeletonClip_IsTheSamePoseAsFromBvh(int frame)
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      var expected = Compute(data, frame);
      var positions = new float3[data.Parents.Length];
      var rotations = new quaternion[data.Parents.Length];

      ForwardKinematics.ComputePose(data.ToSkeletonClip("Hips"), frame, positions, rotations);

      AssertPositions(expected.positions, positions, data.Names);
      for (int joint = 0; joint < rotations.Length; joint++)
        AssertRotation(expected.rotations[joint], rotations[joint], data.Names[joint]);
    }

    // ---------- Helpers ----------

    // Three joints, three frames. The hips are joint 1 and have an offset of their own.
    private static SkeletonClip SmallClip() => new SkeletonClip(
      new[] { "Root", "Hips", "Knee" },
      new[] { -1, 0, 1 },
      new[] { new float3(1f, 2f, 3f), new float3(0f, 9f, 0f), new float3(0f, -40f, 0f) },
      0.016667f, 3, 1,
      new[]
      {
        Turn(0f), Turn(10f), Turn(20f),
        Turn(30f), Turn(40f), Turn(50f),
        Turn(60f), Turn(70f), Turn(80f)
      },
      new[] { new float3(-5f, 100f, 7f), new float3(-5f, 200f, 7f), new float3(-5f, 300f, 7f) },
      new[] { quaternion.identity, quaternion.identity, quaternion.identity });

    private static quaternion Turn(float degrees) => quaternion.RotateY(math.radians(degrees));

    // One joint with a rotation first, no Yposition, and a single frame: Y = 45 deg, X = 1, Z = 2.
    private static string SingleJoint(string offset) => $@"HIERARCHY
ROOT Hips
{{
  OFFSET {offset}
  CHANNELS 3 Yrotation Xposition Zposition
}}
MOTION
Frames: 1
Frame Time: 0.016667
45 1 2";

    private static (float3[] positions, quaternion[] rotations) Compute(in BvhData data, int frame)
    {
      var positions = new float3[data.Parents.Length];
      var rotations = new quaternion[data.Parents.Length];
      ForwardKinematics.ComputePose(data, frame, positions, rotations);
      return (positions, rotations);
    }

    private static void AssertPositions(float3[] expected, float3[] actual, string[] names)
    {
      Assert.AreEqual(expected.Length, actual.Length);
      for (int joint = 0; joint < expected.Length; joint++)
        AssertFloat3(expected[joint], actual[joint], names[joint]);
    }

    private static void AssertFloat3(float3 expected, float3 actual, string joint)
    {
      Assert.AreEqual(expected.x, actual.x, PositionTolerance, $"{joint}.x");
      Assert.AreEqual(expected.y, actual.y, PositionTolerance, $"{joint}.y");
      Assert.AreEqual(expected.z, actual.z, PositionTolerance, $"{joint}.z");
    }

    // q and -q describe the same rotation, so the sign is aligned before comparing.
    private static void AssertRotation(quaternion expected, quaternion actual, string joint)
    {
      float4 e = expected.value;
      float4 a = math.dot(expected.value, actual.value) < 0f ? -actual.value : actual.value;
      Assert.AreEqual(e.x, a.x, RotationTolerance, $"{joint}.x");
      Assert.AreEqual(e.y, a.y, RotationTolerance, $"{joint}.y");
      Assert.AreEqual(e.z, a.z, RotationTolerance, $"{joint}.z");
      Assert.AreEqual(e.w, a.w, RotationTolerance, $"{joint}.w");
    }
  }
}
