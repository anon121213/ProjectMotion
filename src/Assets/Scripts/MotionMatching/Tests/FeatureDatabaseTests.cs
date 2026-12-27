using System;
using MotionMatching.Animation;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;
using static MotionMatching.Tests.FeatureTestData;

namespace MotionMatching.Tests
{
  public class FeatureDatabaseTests
  {
    private const float Tolerance = 1e-3f;

    // ---------- Rows ----------

    // Both ends belong to the database: frames 1, 2, 3 are three rows, not two.
    [TestCase(1, 3, 3)]
    [TestCase(1, 4, 4)]
    [TestCase(2, 2, 1)]
    public void RowCount_CountsBothEnds(int firstFrame, int lastFrame, int expected)
    {
      FeatureDatabase database = Database(firstFrame, lastFrame, Step(1f), Step(2f), Step(3f), Step(4f));

      Assert.AreEqual(expected, database.RowCount);
    }

    [Test]
    public void GetRow_ReturnsOneNumberPerFeature()
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(3f));

      Assert.AreEqual(3, database.GetRow(0).Length);
      Assert.AreEqual(3, database.GetRow(2).Length);
    }

    // Frames 2, 3, 4 have speeds 1, 2, 6: mean 3, deviation 2.160247. Frames 1 and 5 are out of the database.
    [Test]
    public void GetRow_StartsFromFirstFrameAndEndsWithLast()
    {
      FeatureDatabase database = Database(2, 4, Step(50f), Step(1f), Step(2f), Step(6f), Step(-70f));

      Assert.AreEqual(-0.925820f, database.GetRow(0)[2], Tolerance, "frame 2");
      Assert.AreEqual(-0.462910f, database.GetRow(1)[2], Tolerance, "frame 3");
      Assert.AreEqual(1.388730f, database.GetRow(2)[2], Tolerance, "frame 4");
    }

    [TestCase(-1)]
    [TestCase(3)]
    public void GetRow_OutOfDatabase_Throws(int row)
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(3f));

      Assert.Throws<ArgumentOutOfRangeException>(() => { database.GetRow(row); });
    }

    // ---------- Normalization ----------

    // The features have very different sizes, 100..300 and 1..3, but the same shape, so they become equal.
    [Test]
    public void GetRow_FeaturesOfDifferentSize_GetTheSameScale()
    {
      FeatureDatabase database = Database(1, 3,
        new float3(100f, 0f, 1f),
        new float3(200f, 0f, 2f),
        new float3(300f, 0f, 3f));

      AssertRow(new[] { -1.224745f, 0f, -1.224745f }, database.GetRow(0));
      AssertRow(new[] { 0f, 0f, 0f }, database.GetRow(1));
      AssertRow(new[] { 1.224745f, 0f, 1.224745f }, database.GetRow(2));
    }

    // Every step is the same, so there is nothing to compare. In float the deviation is not exactly zero here.
    [Test]
    public void GetRow_FeatureThatNeverChanges_IsZero()
    {
      var steps = new float3[2000];
      Array.Fill(steps, new float3(-0.82f, 0f, 0.1f));
      FeatureDatabase database = Database(1, steps.Length, steps);

      for (int row = 0; row < database.RowCount; row++)
        for (int feature = 0; feature < 3; feature++)
          Assert.AreEqual(0f, database.GetRow(row)[feature], $"row {row}, feature {feature}");
    }

    // Speeds 1, 2, 6: mean 3, deviation 2.160247. The value does not have to be in the database.
    [TestCase(1f, -0.925820f)]
    [TestCase(3f, 0f)]
    [TestCase(6f, 1.388730f)]
    [TestCase(100f, 44.902270f)]
    public void NormalizeValue_UsesMeanAndDeviationOfDatabase(float value, float expected)
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));

      Assert.AreEqual(expected, database.NormalizeValue(2, value), Tolerance);
    }

    // The same 2 is an ordinary value for feature 2 and a very small one for feature 0.
    [Test]
    public void NormalizeValue_EveryFeatureHasItsOwnScale()
    {
      FeatureDatabase database = Database(1, 3,
        new float3(100f, 0f, 1f),
        new float3(200f, 0f, 2f),
        new float3(300f, 0f, 3f));

      Assert.AreEqual(0f, database.NormalizeValue(2, 2f), Tolerance);
      Assert.AreEqual(-2.424996f, database.NormalizeValue(0, 2f), Tolerance);
    }

    [Test]
    public void NormalizeValue_FeatureThatNeverChanges_IsZero()
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));

      Assert.AreEqual(0f, database.NormalizeValue(0, 5f));
    }

    // ---------- Several clips ----------

    // The walk has speeds 1, 2 in frames 2, 3. The run has speeds 3, 6, 8 in frames 3, 4, 5.
    // The other frames are not useful, they have very different speeds and must not get into the database.
    [Test]
    public void SeveralClips_RowsGoOneClipAfterAnother()
    {
      FeatureDatabase database = SlowThenFast();

      Assert.AreEqual(5, database.RowCount);
      Assert.AreEqual(-1.150447f, database.GetRow(0)[2], Tolerance, "clip 0, frame 2");
      Assert.AreEqual(-0.766965f, database.GetRow(1)[2], Tolerance, "clip 0, frame 3");
      Assert.AreEqual(-0.383482f, database.GetRow(2)[2], Tolerance, "clip 1, frame 3");
      Assert.AreEqual(0.766965f, database.GetRow(3)[2], Tolerance, "clip 1, frame 4");
      Assert.AreEqual(1.533930f, database.GetRow(4)[2], Tolerance, "clip 1, frame 5");
    }

    // Speeds 1, 2, 3, 6, 8 of both clips together: mean 4, deviation 2.607681.
    [TestCase(4f, 0f)]
    [TestCase(1f, -1.150447f)]
    [TestCase(8f, 1.533930f)]
    public void SeveralClips_ShareOneMeanAndDeviation(float value, float expected)
    {
      Assert.AreEqual(expected, SlowThenFast().NormalizeValue(2, value), Tolerance);
    }

    // Every clip has frames 0 to 2, so frame 3 of the second clip does not exist.
    [Test]
    public void SeveralClips_FrameOutOfSecondClip_Throws()
    {
      Assert.Throws<ArgumentOutOfRangeException>(() =>
        Database(new MotionClip(HipsClip(Step(1f), Step(2f)), 1, 2), new MotionClip(HipsClip(Step(1f), Step(2f)), 1, 3)));
    }

    // ---------- Weight of the trajectory ----------

    // Features 0..2 are the velocity, features 3..6 are the trajectory after 1 s: position x, z and look x, z.
    // The person never turns, so the look is always 0. The weight is for the whole trajectory, not for one number of it.
    [Test]
    public void TrajectoryWeight_MakesOnlyTheTrajectoryBigger()
    {
      FeatureDatabase plain = WithTrajectory(1f);
      FeatureDatabase weighted = WithTrajectory(3f);

      for (int row = 0; row < plain.RowCount; row++)
      {
        AssertRow(new[]
        {
          plain.GetRow(row)[0], plain.GetRow(row)[1], plain.GetRow(row)[2],
          3f * plain.GetRow(row)[3], 3f * plain.GetRow(row)[4], 0f, 0f
        }, weighted.GetRow(row));
      }
    }

    // The query goes through NormalizeValue. If only the rows had the weight, the query could not be compared with them.
    [Test]
    public void TrajectoryWeight_IsInTheQueryToo()
    {
      FeatureDatabase plain = WithTrajectory(1f);
      FeatureDatabase weighted = WithTrajectory(3f);

      Assert.AreEqual(plain.NormalizeValue(2, 5f), weighted.NormalizeValue(2, 5f), Tolerance, "velocity z");
      Assert.AreEqual(3f * plain.NormalizeValue(3, 5f), weighted.NormalizeValue(3, 5f), Tolerance, "trajectory x");
      Assert.AreEqual(3f * plain.NormalizeValue(4, 5f), weighted.NormalizeValue(4, 5f), Tolerance, "trajectory z");
    }

    // ---------- Bad input ----------

    // The clip has frames 0 to 3. Frame 0 has no velocity, frame 4 does not exist.
    [TestCase(0, 3)]
    [TestCase(1, 4)]
    public void Constructor_FrameOutOfClip_Throws(int firstFrame, int lastFrame)
    {
      Assert.Throws<ArgumentOutOfRangeException>(() =>
        Database(firstFrame, lastFrame, Step(1f), Step(2f), Step(3f)));
    }

    // ---------- Real file ----------

    [Test]
    public void NeutralWalk_HasEveryUsefulFrame()
    {
      FeatureDatabase database = NeutralWalk();

      Assert.AreEqual(7119, database.RowCount);

      // Frame 1008 is row 681: the right foot flies ahead much faster than usual.
      Assert.AreEqual(-0.98f, database.GetRow(681)[1], 0.01f, "left foot height");
      Assert.AreEqual(1.96f, database.GetRow(681)[11], 0.01f, "right foot velocity z");
    }

    // Features 0..14 are the feet and the hips, features 15..26 are the trajectory.
    // The weight stretches the trajectory, so its deviation becomes the weight.
    [TestCase(1f)]
    [TestCase(2f)]
    public void NeutralWalk_EveryFeatureHasZeroMeanAndItsOwnDeviation(float trajectoryWeight)
    {
      FeatureDatabase database = NeutralWalk(trajectoryWeight);

      for (int feature = 0; feature < 27; feature++)
      {
        double sum = 0, squares = 0;
        for (int row = 0; row < database.RowCount; row++)
        {
          double value = database.GetRow(row)[feature];
          sum += value;
          squares += value * value;
        }

        double mean = sum / database.RowCount;
        Assert.AreEqual(0d, mean, Tolerance, $"mean of feature {feature}");
        double expectedDeviation = feature < 15 ? 1d : trajectoryWeight;
        Assert.AreEqual(expectedDeviation, Math.Sqrt(squares / database.RowCount - mean * mean), Tolerance, $"deviation of feature {feature}");
      }
    }

    // The walk takes rows 0..7118, the run takes rows 7119..10989.
    [Test]
    public void NeutralWalkAndRun_EveryRowIsFromItsOwnFile()
    {
      SkeletonClip walk = NeutralWalkClip();
      SkeletonClip run = NeutralRunClip();
      FeatureExtractor[] extractors = { FeetExtractor(walk), FeetExtractor(run) };
      var database = new FeatureDatabase(extractors, new MotionClips(new[]
      {
        new MotionClip(walk, NeutralFirstFrame, NeutralLastFrame),
        new MotionClip(run, NeutralRunFirstFrame, NeutralRunLastFrame)
      }));

      Assert.AreEqual(10990, database.RowCount);
      AssertRowIsFrame(database, 0, extractors[0], 327);
      AssertRowIsFrame(database, 7118, extractors[0], 7445);
      AssertRowIsFrame(database, 7119, extractors[1], 357);
      AssertRowIsFrame(database, 8000, extractors[1], 1238);
      AssertRowIsFrame(database, 10989, extractors[1], 4227);
    }

    // ---------- Helpers ----------

    private static FeatureDatabase SlowThenFast() => Database(
      new MotionClip(HipsClip(Step(50f), Step(1f), Step(2f), Step(-70f)), 2, 3),
      new MotionClip(HipsClip(Step(90f), Step(-90f), Step(3f), Step(6f), Step(8f), Step(70f)), 3, 5));

    // Two clips, so the weight goes through the constructor for several clips. One frame lasts one second.
    private static FeatureDatabase WithTrajectory(float weight)
    {
      SkeletonClip first = HipsClip(new float3(1f, 0f, 1f), new float3(-2f, 1f, 3f), new float3(4f, 0f, 2f), new float3(0f, 2f, 7f));
      SkeletonClip second = HipsClip(new float3(3f, 0f, -1f), new float3(5f, 1f, 0f), new float3(-1f, 0f, 4f));

      return new FeatureDatabase(
        new[] { TrajectoryExtractor(first), TrajectoryExtractor(second) },
        new MotionClips(new[] { new MotionClip(first, 1, 3), new MotionClip(second, 1, 2) }),
        weight);
    }

    private static FeatureExtractor TrajectoryExtractor(SkeletonClip data) =>
      new FeatureExtractor(data, Array.Empty<string>(), "Hips", new[] { 1f });

    private static void AssertRowIsFrame(FeatureDatabase database, int row, FeatureExtractor extractor, int frame)
    {
      var features = new float[extractor.FeaturesCount];
      extractor.Extract(frame, features);

      for (int i = 0; i < features.Length; i++)
        Assert.AreEqual(database.NormalizeValue(i, features[i]), database.GetRow(row)[i], Tolerance, $"row {row}, feature {i}");
    }

    private static void AssertRow(float[] expected, ReadOnlySpan<float> actual)
    {
      Assert.AreEqual(expected.Length, actual.Length, "feature count");
      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"feature {i}");
    }
  }
}
