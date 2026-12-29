using System;
using MotionMatching.Animation;
using MotionMatching.Databases;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;
using static MotionMatching.Tests.FeatureTestData;

namespace MotionMatching.Tests
{
  public class MotionDatabaseTests
  {
    [TearDown]
    public void TearDown() => DisposeDatabases();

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

    // In the first clip the left foot swings and the right one stands, in the second clip it is the other way round.
    [Test]
    public void FootContacts_EveryClipAndEveryFootHasItsOwn()
    {
      MotionClip[] clips = { Clip(SwingingFoot("LeftLeg")), Clip(SwingingFoot("RightLeg")) };
      using MotionDatabase database = Build("LeftToes", "RightToes", clips);

      bool[] swings = { false, false, false, false };
      bool[] stands = { true, true, true, true };
      Assert.AreEqual(swings, database.LeftFootContacts[0], "clip 0, left");
      Assert.AreEqual(stands, database.RightFootContacts[0], "clip 0, right");
      Assert.AreEqual(stands, database.LeftFootContacts[1], "clip 1, left");
      Assert.AreEqual(swings, database.RightFootContacts[1], "clip 1, right");
    }

    // A typo in the config: the message has to say which name is wrong.
    [TestCase("Paw", "RightFoot")]
    [TestCase("LeftFoot", "Paw")]
    public void Constructor_UnknownToes_ThrowsWithTheirName(string leftToes, string rightToes)
    {
      Assert.That(() => Build(leftToes, rightToes, Clip(Body())), Throws.Exception.With.Message.Contains("Paw"));
    }

    // ---------- Real files ----------

    // The files of one dataset have one skeleton. All weights are different, so a weight in a wrong cell is found:
    // every number of a row has to be the plain number multiplied by the weight of its own joint, hips or trajectory.
    [Test]
    public void NeutralClips_RowsAreFromTheirFilesAndEveryNumberHasItsOwnWeight()
    {
      MotionClip[] clips = NeutralClips();
      FeatureDatabase plain = Database(Array.ConvertAll(clips, clip => FeetExtractor(clip.Data)), 1f, clips);
      JointWeightData[] joints = { new JointWeightData("LeftAnkle", 3f, 4f), new JointWeightData("RightAnkle", 5f, 6f) };
      using var database = new MotionDatabase(clips, joints, "Hips", "LeftToe", "RightToe", new[] { 0.2f, 0.4f, 0.6f }, 7f, 8f, 9f);

      float[] weights =
      {
        3f, 3f, 3f, 4f, 4f, 4f,
        5f, 5f, 5f, 6f, 6f, 6f,
        7f, 7f, 7f,
        8f, 8f, 9f, 9f, 8f, 8f, 9f, 9f, 8f, 8f, 9f, 9f
      };

      Assert.AreEqual(7119 + 3871 + 901, database.FeatureDatabase.RowCount);
      for (int row = 0; row < plain.RowCount; row++)
        for (int i = 0; i < weights.Length; i++)
          if (math.abs(plain.GetRow(row)[i] * weights[i] - database.FeatureDatabase.GetRow(row)[i]) > Tolerance)
            Assert.Fail($"row {row}, feature {i}: {plain.GetRow(row)[i]} with weight {weights[i]} became {database.FeatureDatabase.GetRow(row)[i]}");
    }

    // ---------- Helpers ----------

    // Three clips, one of them has another skeleton. Clip 0 is always right, the others are compared with it.
    private static void AssertThrows(int badClip, string whatDiffers, SkeletonClip badSkeleton)
    {
      MotionClip[] clips = { Clip(Body()), Clip(Body()), Clip(Body()) };
      clips[badClip] = Clip(badSkeleton);

      Assert.That(() => Build(clips), Throws.Exception
        .With.Message.Contains($"Clip {badClip} ")
        .And.Message.Contains(whatDiffers));
    }

    // Only the hips are used for the search, so a missing foot is found by the skeleton check and by nothing else.
    // Most of these tests are not about the feet, so any joint can be the toes.
    private static MotionDatabase Build(params MotionClip[] clips) =>
      Build(clips[0].Data.Names[^1], clips[0].Data.Names[^1], clips);

    private static MotionDatabase Build(string leftToes, string rightToes, params MotionClip[] clips) =>
      new MotionDatabase(clips, Array.Empty<JointWeightData>(), "Hips", leftToes, rightToes, Array.Empty<float>(), 1f, 1f, 1f);

    private static MotionClip Clip(SkeletonClip data) => new MotionClip(data, 1, 3);

    private static SkeletonClip Body() => Skeleton(new[] { "Hips", "LeftFoot", "RightFoot" }, new[] { -1, 0, 0 });

    // Nobody moves, and four frames last one second each.
    private static SkeletonClip Skeleton(string[] names, int[] parents) =>
      PosedClip(names, parents, new float3[names.Length], 1f, 4, frame => float3.zero, (frame, joint) => quaternion.identity);

    // The legs hang one meter down. One of them turns around by 90 degrees every second, so its toes go more than a meter per second.
    private static SkeletonClip SwingingFoot(string leg)
    {
      var down = new float3(0f, -1f, 0f);
      return PosedClip(new[] { "Hips", "LeftLeg", "LeftToes", "RightLeg", "RightToes" }, new[] { -1, 0, 1, 0, 3 },
        new[] { float3.zero, float3.zero, down + Step(1f), float3.zero, down + Step(1f) }, 1f, 4, frame => float3.zero,
        (frame, joint) => joint == leg ? Rotation(new float3(0f, 90f * frame, 0f)) : quaternion.identity);
    }

    private static float HipsSpeed(FeatureExtractor extractor)
    {
      var features = new float[extractor.FeaturesCount];
      extractor.Extract(2, features);
      return features[extractor.HipsVelocityStart + 2];
    }
  }
}
