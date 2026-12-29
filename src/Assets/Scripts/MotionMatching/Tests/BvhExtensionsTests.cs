using System;
using System.IO;
using MotionMatching.Animation;
using MotionMatching.Bvh;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  public class BvhExtensionsTests
  {
    // Positions are in meters here, so this is a hundredth of a millimeter.
    private const float Tolerance = 1e-5f;
    private const string FilePath = "../Data/100STYLE/Neutral/Neutral_FW.bvh";

    // ---------- Offsets ----------

    [Test]
    public void ToUnityInPlace_Offsets_AreMirroredAndInMeters()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton).ToUnityInPlace();

      AssertFloat3(new float3(0f, 0.12953391f, -0.00028419f), data.Offsets[1], "Spine");
      AssertFloat3(new float3(-0.09f, -0.02f, 0f), data.Offsets[4], "LeftUpLeg");
    }

    // ---------- Motion ----------

    // Frame 1 also proves that the channel types start over after the first frame.
    [Test]
    public void ToUnityInPlace_Motion_ConvertsEveryChannelOfEveryFrame()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton).ToUnityInPlace();
      var expected = new[]
      {
        // Frame 0
        0f, 0.9f, 0f, 0f, 0f, 0f,
        0f, 0f, 0f,
        0f, 0f, 0f,
        0f, 0f, 0f,
        0f, 0f, 0f,

        // Frame 1
        -0.01f, 0.91f, 0.02f, -10f, 20f, -30f, // Hips: Xpos Ypos Zpos Yrot Xrot Zrot
        -1f, 2f, -3f,                          // Spine: Yrot Xrot Zrot
        -4f, 5f, -6f,                          // Head
        -7f, 8f, -9f,                          // LeftUpLeg
        -11f, 12f, -13f,                       // LeftLeg
      };

      AssertMotion(expected, data.Motion);
    }

    [Test]
    public void ToUnityInPlace_OtherChannelOrder_ConvertsByType()
    {
      const string singleJoint = @"HIERARCHY
ROOT Hips
{
  OFFSET 0 0 0
  CHANNELS 6 Zrotation Xrotation Yrotation Zposition Xposition Yposition
}
MOTION
Frames: 1
Frame Time: 0.016667
10 20 30 100 200 300";

      BvhData data = BvhParser.ParseBvh(singleJoint).ToUnityInPlace();

      AssertMotion(new[] { -10f, 20f, -30f, 1f, -2f, 3f }, data.Motion);
    }

    // ---------- Pose ----------

    // Every joint is rotated in frame 1. The converted pose must be the mirror image of the source pose.
    [Test]
    public void ToUnityInPlace_AllJointsRotated_MirrorsWholePose()
    {
      var source = Compute(BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton), 1);
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton).ToUnityInPlace();
      var converted = Compute(data, 1);

      for (int joint = 0; joint < data.Parents.Length; joint++)
      {
        float3 p = source.positions[joint];
        float4 q = source.rotations[joint].value;

        AssertFloat3(new float3(-p.x, p.y, p.z) * 0.01f, converted.positions[joint], data.Names[joint]);
        AssertRotation(new quaternion(q.x, -q.y, -q.z, q.w), converted.rotations[joint], data.Names[joint]);
      }
    }

    // ---------- Contract ----------

    [Test]
    public void ToUnityInPlace_ReturnedData_SharesArraysWithSource()
    {
      BvhData source = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);
      BvhData converted = source.ToUnityInPlace();

      Assert.AreSame(source.Offsets, converted.Offsets);
      Assert.AreSame(source.Motion, converted.Motion);
    }

    // ---------- Real file ----------

    // In Unity +X is right and +Z is forward.
    [Test]
    public void ToUnityInPlace_NeutralWalk_RightSideIsOnTheRight()
    {
      Assume.That(File.Exists(FilePath), $"Dataset not found: {FilePath}");

      BvhData data = BvhParser.ParseBvh(File.ReadAllText(FilePath)).ToUnityInPlace();

      Assert.Greater(data.Offsets[Array.IndexOf(data.Names, "RightHip")].x, 0f, "RightHip is on the right");
      Assert.Less(data.Offsets[Array.IndexOf(data.Names, "LeftHip")].x, 0f, "LeftHip is on the left");
      Assert.Greater(data.Offsets[Array.IndexOf(data.Names, "RightToe")].z, 0f, "Toes point forward");
      Assert.AreEqual(0.98648898f, data.Motion[1], Tolerance, "Hips height in meters");
    }

    // ---------- Skeleton clip ----------

    [Test]
    public void ToSkeletonClip_Skeleton_IsTheSame()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton).ToUnityInPlace();
      SkeletonClip clip = data.ToSkeletonClip("Hips");

      CollectionAssert.AreEqual(data.Names, clip.Names);
      CollectionAssert.AreEqual(data.Parents, clip.Parents);
      CollectionAssert.AreEqual(data.Offsets, clip.Offsets);
      Assert.AreEqual(2, clip.FrameCount);
      Assert.AreEqual(0.016667f, clip.FrameTime);
      Assert.AreEqual(0, clip.HipsIndex);
    }

    // In frame 1 every joint has its own angles, so a rotation of another joint or of another frame is noticed.
    [Test]
    public void ToSkeletonClip_Rotations_KeepsEveryJointOfEveryFrame()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton).ToUnityInPlace();
      SkeletonClip clip = data.ToSkeletonClip("Hips");

      Assert.AreEqual(14, clip.Rotations.Length, "7 joints in 2 frames");
      for (int joint = 0; joint < 7; joint++)
      {
        AssertRotation(quaternion.identity, clip.Rotations[joint], $"frame 0, {data.Names[joint]}");
        AssertRotation(ForwardKinematics.GetLocalRotation(data, 1, joint), clip.Rotations[7 + joint], $"frame 1, {data.Names[joint]}");
      }
    }

    [Test]
    public void ToSkeletonClip_HipsPositions_OneForEveryFrame()
    {
      SkeletonClip clip = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton).ToUnityInPlace().ToSkeletonClip("Hips");

      Assert.AreEqual(2, clip.HipsPositions.Length);
      AssertFloat3(new float3(0f, 0.9f, 0f), clip.HipsPositions[0], "frame 0");
      AssertFloat3(new float3(-0.01f, 0.91f, 0.02f), clip.HipsPositions[1], "frame 1");
    }

    // BVH has no root bone, so the character faces where the hips do. In frame 1 the hips lean too, and the lean is not a part of it.
    [Test]
    public void ToSkeletonClip_Headings_OneForEveryFrame_FromTheHips()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton).ToUnityInPlace();
      SkeletonClip clip = data.ToSkeletonClip("Hips");

      Assert.AreEqual(2, clip.Headings.Length);
      AssertRotation(quaternion.identity, clip.Headings[0], "frame 0");
      AssertRotation(CharacterSpace.GetHeading(ForwardKinematics.GetLocalRotation(data, 1, clip.HipsIndex)), clip.Headings[1], "frame 1");
    }

    // The place of the hips is their offset plus their channels.
    [Test]
    public void ToSkeletonClip_HipsAreNotTheFirstJoint_AreFoundByName()
    {
      const string rootAboveHips = @"HIERARCHY
ROOT Root
{
  OFFSET 0 0 0
  CHANNELS 3 Yrotation Xrotation Zrotation
  JOINT Pelvis
  {
    OFFSET 0 10 0
    CHANNELS 6 Xposition Yposition Zposition Yrotation Xrotation Zrotation
  }
}
MOTION
Frames: 2
Frame Time: 0.016667
0 0 0 100 200 300 0 0 0
0 0 0 110 220 330 0 0 0";

      SkeletonClip clip = BvhParser.ParseBvh(rootAboveHips).ToUnityInPlace().ToSkeletonClip("Pelvis");

      Assert.AreEqual(1, clip.HipsIndex);
      AssertFloat3(new float3(-1f, 2.1f, 3f), clip.HipsPositions[0], "frame 0");
      AssertFloat3(new float3(-1.1f, 2.3f, 3.3f), clip.HipsPositions[1], "frame 1");
    }

    // The name comes from the config, so a typo there must be easy to find.
    [Test]
    public void ToSkeletonClip_UnknownHips_ThrowsWithTheirName()
    {
      BvhData data = BvhParser.ParseBvh(BvhTestData.TwoBranchSkeleton);

      var exception = Assert.Throws<InvalidDataException>(() => data.ToSkeletonClip("Pelvis"));
      StringAssert.Contains("Pelvis", exception.Message);
    }

    // The game sees only the clip, so every joint must be where the file puts it.
    [Test]
    public void ToSkeletonClip_NeutralWalk_KeepsThePose()
    {
      Assume.That(File.Exists(FilePath), $"Dataset not found: {FilePath}");

      BvhData data = BvhParser.ParseBvh(File.ReadAllText(FilePath)).ToUnityInPlace();
      SkeletonClip clip = data.ToSkeletonClip("Hips");
      var positions = new float3[data.Parents.Length];
      var rotations = new quaternion[data.Parents.Length];

      for (int frame = 0; frame < data.FrameCount; frame += 15)
      {
        var expected = Compute(data, frame);
        ForwardKinematics.ComputePose(clip, frame, positions, rotations);

        for (int joint = 0; joint < positions.Length; joint++)
        {
          AssertFloat3(expected.positions[joint], positions[joint], $"frame {frame}, {data.Names[joint]}");
          AssertRotation(expected.rotations[joint], rotations[joint], $"frame {frame}, {data.Names[joint]}");
        }
      }
    }

    // ---------- Helpers ----------

    private static (float3[] positions, quaternion[] rotations) Compute(in BvhData data, int frame)
    {
      var positions = new float3[data.Parents.Length];
      var rotations = new quaternion[data.Parents.Length];
      ForwardKinematics.ComputePose(data, frame, positions, rotations);
      return (positions, rotations);
    }

    private static void AssertMotion(float[] expected, float[] actual)
    {
      Assert.AreEqual(expected.Length, actual.Length);
      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"Motion[{i}]");
    }

    private static void AssertFloat3(float3 expected, float3 actual, string joint)
    {
      Assert.AreEqual(expected.x, actual.x, Tolerance, $"{joint}.x");
      Assert.AreEqual(expected.y, actual.y, Tolerance, $"{joint}.y");
      Assert.AreEqual(expected.z, actual.z, Tolerance, $"{joint}.z");
    }

    // q and -q describe the same rotation, so the sign is aligned before comparing.
    private static void AssertRotation(quaternion expected, quaternion actual, string joint)
    {
      float4 e = expected.value;
      float4 a = math.dot(expected.value, actual.value) < 0f ? -actual.value : actual.value;
      Assert.AreEqual(e.x, a.x, Tolerance, $"{joint}.x");
      Assert.AreEqual(e.y, a.y, Tolerance, $"{joint}.y");
      Assert.AreEqual(e.z, a.z, Tolerance, $"{joint}.z");
      Assert.AreEqual(e.w, a.w, Tolerance, $"{joint}.w");
    }
  }
}
