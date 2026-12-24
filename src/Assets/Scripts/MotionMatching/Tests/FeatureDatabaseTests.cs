using System;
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

    private static void AssertRow(float[] expected, ReadOnlySpan<float> actual)
    {
      Assert.AreEqual(expected.Length, actual.Length, "feature count");
      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"feature {i}");
    }
  }
}
