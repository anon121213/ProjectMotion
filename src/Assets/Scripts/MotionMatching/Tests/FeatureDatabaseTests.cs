using System;
using System.IO;
using MotionMatching.Bvh;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  // Most tests use the smallest extractor: no joints and no trajectory, so a frame has three features,
  // the hips velocity x, y, z. One frame lasts one second, so the velocity is the step from the previous frame.
  public class FeatureDatabaseTests
  {
    private const float Tolerance = 1e-3f;
    private const string FilePath = "../Data/100STYLE/Neutral/Neutral_FW.bvh";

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

    [Test]
    public void NeutralWalk_EveryFeatureHasZeroMeanAndUnitDeviation()
    {
      FeatureDatabase database = NeutralWalk();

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
        Assert.AreEqual(1d, Math.Sqrt(squares / database.RowCount - mean * mean), Tolerance, $"deviation of feature {feature}");
      }
    }

    // ---------- Helpers ----------

    private static float3 Step(float z) => new float3(0f, 0f, z);

    // Frame 0 is at the origin, frame 1 is one step away, frame 2 is two steps away and so on.
    private static FeatureDatabase Database(int firstFrame, int lastFrame, params float3[] steps)
    {
      var motion = new float[(steps.Length + 1) * 3];
      float3 position = float3.zero;
      for (int i = 0; i < steps.Length; i++)
      {
        position += steps[i];
        motion[(i + 1) * 3] = position.x;
        motion[(i + 1) * 3 + 1] = position.y;
        motion[(i + 1) * 3 + 2] = position.z;
      }

      var data = new BvhData(
        new[] { "Hips" },
        new[] { -1 },
        new float3[1],
        new[] { 0 },
        new[] { 3 },
        new[] { BvhChannel.XPosition, BvhChannel.YPosition, BvhChannel.ZPosition },
        steps.Length + 1, 1f, motion);

      var extractor = new FeatureExtractor(data, Array.Empty<string>(), "Hips", Array.Empty<float>());
      return new FeatureDatabase(extractor, firstFrame, lastFrame);
    }

    // Useful frames from Frame_Cuts.csv, without the T-poses.
    private static FeatureDatabase NeutralWalk()
    {
      Assume.That(File.Exists(FilePath), $"{FilePath} is not on this machine");
      BvhData data = BvhParser.ParseBvh(File.ReadAllText(FilePath)).ToUnityInPlace();
      var extractor = new FeatureExtractor(data, new[] { "LeftAnkle", "RightAnkle" }, "Hips", new[] { 0.2f, 0.4f, 0.6f });
      return new FeatureDatabase(extractor, 327, 7445);
    }

    private static void AssertRow(float[] expected, ReadOnlySpan<float> actual)
    {
      Assert.AreEqual(expected.Length, actual.Length, "feature count");
      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"feature {i}");
    }
  }
}
