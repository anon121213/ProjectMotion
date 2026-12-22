using MotionMatching.Animation;
using MotionMatching.Bvh;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  public class ForwardKinematicsTests
  {
    // Positions are in centimeters here, so this is a hundredth of a millimeter.
    private const float Tolerance = 1e-3f;

    // Frame 0 of the test skeleton has zero rotations: world position = sum of offsets up to the root.
    [Test]
    public void ComputePositions_ZeroRotations_ReturnsWorldPositions()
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

      float3[] actual = Compute(data, 0);

      for (int joint = 0; joint < expected.Length; joint++)
        AssertFloat3(expected[joint], actual[joint], data.Names[joint]);
    }

    [Test]
    public void ComputePositions_SecondFrame_ReadsRootFromThatFrame()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      AssertFloat3(new float3(1f, 91f, 2f), Compute(data, 1)[0], "Hips");
    }

    [Test]
    public void ComputePositions_ReusedBuffer_OverwritesPreviousPose()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      var buffer = new float3[data.Parents.Length];

      ForwardKinematics.ComputePositions(data, 1, buffer);
      ForwardKinematics.ComputePositions(data, 0, buffer);

      float3[] expected = Compute(data, 0);
      for (int joint = 0; joint < expected.Length; joint++)
        AssertFloat3(expected[joint], buffer[joint], data.Names[joint]);
    }

    [Test]
    public void ComputePositions_RotationChannelBeforePosition_ReadsPositionByType()
    {
      BvhData data = BvhParser.ParseBvh(SingleJoint("0 0 0"));
      AssertFloat3(new float3(1f, 0f, 2f), Compute(data, 0)[0], "Hips");
    }

    [Test]
    public void ComputePositions_RootWithOffset_AddsOffsetToMotion()
    {
      BvhData data = BvhParser.ParseBvh(SingleJoint("0 5 0"));
      AssertFloat3(new float3(1f, 5f, 2f), Compute(data, 0)[0], "Hips");
    }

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

    private static float3[] Compute(in BvhData data, int frame)
    {
      var positions = new float3[data.Parents.Length];
      ForwardKinematics.ComputePositions(data, frame, positions);
      return positions;
    }

    private static void AssertFloat3(float3 expected, float3 actual, string joint)
    {
      Assert.AreEqual(expected.x, actual.x, Tolerance, $"{joint}.x");
      Assert.AreEqual(expected.y, actual.y, Tolerance, $"{joint}.y");
      Assert.AreEqual(expected.z, actual.z, Tolerance, $"{joint}.z");
    }
  }
}
