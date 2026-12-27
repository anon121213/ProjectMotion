using System;
using MotionMatching.Bvh;
using MotionMatching.Databases;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;
using static MotionMatching.Tests.FeatureTestData;

namespace MotionMatching.Tests
{
  public class MotionDatabaseTests
  {
    private const float Tolerance = 0.0001f;

    // ---------- One skeleton for all clips ----------

    // Every file has its own arrays, so the skeletons are equal by value, not by reference.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(5)]
    public void Constructor_SameSkeletons_BuildsRowsOfEveryClip(int clipCount)
    {
      var clips = new MotionClip[clipCount];
      for (int i = 0; i < clips.Length; i++)
        clips[i] = Clip(Body());

      using MotionDatabase database = Build(clips);

      Assert.AreEqual(clipCount * 3, database.FeatureDatabase.RowCount);
    }

    // The clip with another skeleton is in the middle or at the end, and the message says which one it is.
    [TestCase(1)]
    [TestCase(2)]
    public void Constructor_AnotherName_Throws(int badClip)
    {
      AssertThrows(badClip, "names", Skeleton(new[] { "Hips", "LeftFoot", "RightLeg" }, new[] { -1, 0, 0 }));
    }

    // The most dangerous case: the names are the same, but the left foot would play the motion of the right one.
    [TestCase(1)]
    [TestCase(2)]
    public void Constructor_SameNamesInAnotherOrder_Throws(int badClip)
    {
      AssertThrows(badClip, "names", Skeleton(new[] { "Hips", "RightFoot", "LeftFoot" }, new[] { -1, 0, 0 }));
    }

    [TestCase(1)]
    [TestCase(2)]
    public void Constructor_SameNamesButAnotherParent_Throws(int badClip)
    {
      AssertThrows(badClip, "parents", Skeleton(new[] { "Hips", "LeftFoot", "RightFoot" }, new[] { -1, 0, 1 }));
    }

    [TestCase(1)]
    [TestCase(2)]
    public void Constructor_OneJointMore_Throws(int badClip)
    {
      AssertThrows(badClip, "names", Skeleton(new[] { "Hips", "LeftFoot", "RightFoot", "Tail" }, new[] { -1, 0, 0, 0 }));
    }

    [TestCase(1)]
    [TestCase(2)]
    public void Constructor_OneJointLess_Throws(int badClip)
    {
      AssertThrows(badClip, "names", Skeleton(new[] { "Hips", "LeftFoot" }, new[] { -1, 0 }));
    }

    // ---------- What the matcher takes from the database ----------

    // The hips are not always the first joint.
    [Test]
    public void HipsIndex_IsTheNumberOfTheJoint()
    {
      using MotionDatabase database = Build(Clip(Skeleton(new[] { "Root", "Hips", "Foot" }, new[] { -1, 0, 1 })));

      Assert.AreEqual(1, database.HipsIndex);
    }

    // The hips of the first clip move 1 m in a frame, the hips of the second one move 5 m.
    [Test]
    public void Extractors_EveryClipHasItsOwn()
    {
      MotionClip[] clips = { Clip(HipsClip(Step(1f), Step(1f), Step(1f))), Clip(HipsClip(Step(5f), Step(5f), Step(5f))) };
      using MotionDatabase database = Build(clips);

      Assert.AreEqual(1f, HipsSpeed(database.Extractors[0]), Tolerance, "slow clip");
      Assert.AreEqual(5f, HipsSpeed(database.Extractors[1]), Tolerance, "fast clip");
    }

    // ---------- Real files ----------

    // The files of one dataset have one skeleton. The rows are the same as without MotionDatabase,
    // and the trajectory has weight 2, so the stick is more important than the feet.
    [Test]
    public void NeutralClips_RowsAreFromTheirFilesWithTheTrajectoryWeight()
    {
      string[] joints = { "LeftAnkle", "RightAnkle" };
      MotionClip[] clips = NeutralClips();
      using var expected = new FeatureDatabase(Array.ConvertAll(clips, clip => FeetExtractor(clip.Data)), new MotionClips(clips), 2f);
      using var database = new MotionDatabase(clips, joints, "Hips", new[] { 0.2f, 0.4f, 0.6f });

      Assert.AreEqual(7119 + 3871 + 901, database.FeatureDatabase.RowCount);
      for (int row = 0; row < expected.RowCount; row++)
        Assert.IsTrue(expected.GetRow(row).SequenceEqual(database.FeatureDatabase.GetRow(row)), $"row {row}");
    }

    // ---------- Helpers ----------

    // Three clips, one of them has another skeleton. Clip 0 is always right, the others are compared with it.
    private static void AssertThrows(int badClip, string whatDiffers, BvhData badSkeleton)
    {
      MotionClip[] clips = { Clip(Body()), Clip(Body()), Clip(Body()) };
      clips[badClip] = Clip(badSkeleton);

      Assert.That(() => Build(clips), Throws.Exception
        .With.Message.Contains($"Clip {badClip} ")
        .And.Message.Contains(whatDiffers));
    }

    // Only the hips are used for the search, so a missing foot is found by the skeleton check and by nothing else.
    private static MotionDatabase Build(params MotionClip[] clips) =>
      new MotionDatabase(clips, Array.Empty<string>(), "Hips", Array.Empty<float>());

    private static MotionClip Clip(BvhData data) => new MotionClip(data, 1, 3);

    private static BvhData Body() => Skeleton(new[] { "Hips", "LeftFoot", "RightFoot" }, new[] { -1, 0, 0 });

    // Nobody moves: the joints have no channels, and four frames last one second each.
    private static BvhData Skeleton(string[] names, int[] parents) =>
      new BvhData(names, parents, new float3[names.Length], new int[names.Length], new int[names.Length],
        Array.Empty<BvhChannel>(), 4, 1f, Array.Empty<float>());

    private static float HipsSpeed(FeatureExtractor extractor)
    {
      var features = new float[extractor.FeaturesCount];
      extractor.Extract(2, features);
      return features[extractor.HipsVelocityStart + 2];
    }
  }
}
