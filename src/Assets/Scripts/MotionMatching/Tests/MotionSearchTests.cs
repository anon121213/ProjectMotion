using System;
using MotionMatching.Features;
using MotionMatching.Search;
using NUnit.Framework;
using static MotionMatching.Tests.FeatureTestData;

namespace MotionMatching.Tests
{
  public class MotionSearchTests
  {
    private const float Tolerance = 1e-4f;

    // ---------- Cost ----------

    [Test]
    public void GetCost_SumsSquaredDifferences()
    {
      // 0 * 0 + 3 * 3 + 1 * 1
      Assert.AreEqual(10f, MotionSearch.GetCost(new[] { 1f, 2f, 4f }, new[] { 1f, 5f, 3f }), Tolerance);
    }

    [Test]
    public void GetCost_SameNumbers_IsZero()
    {
      Assert.AreEqual(0f, MotionSearch.GetCost(new[] { 1f, -2f, 4f }, new[] { 1f, -2f, 4f }));
    }

    // -5 and +5 must not cancel each other: these rows are very different.
    [Test]
    public void GetCost_OppositeDifferences_DoNotCancel()
    {
      Assert.AreEqual(50f, MotionSearch.GetCost(new[] { 0f, 0f }, new[] { 5f, -5f }), Tolerance);
    }

    [TestCase(2, 3)]
    [TestCase(3, 2)]
    public void GetCost_DifferentLengths_Throws(int queryLength, int rowLength)
    {
      Assert.Throws<ArgumentException>(() => MotionSearch.GetCost(new float[queryLength], new float[rowLength]));
    }

    // ---------- Search ----------

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void FindBest_RowOfTheDatabase_FindsItself(int row)
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));

      Assert.AreEqual(row, MotionSearch.FindBest(database, database.GetRow(row)));
    }

    // The rows are -0.93, -0.46 and 1.39 after normalization. No query is in the database, the nearest row wins,
    // even when it is far away.
    [TestCase(-100f, 0)]
    [TestCase(-0.8f, 0)]
    [TestCase(0.3f, 1)]
    [TestCase(1f, 2)]
    [TestCase(100f, 2)]
    public void FindBest_NewQuery_ReturnsNearestRow(float speed, int expected)
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));

      Assert.AreEqual(expected, MotionSearch.FindBest(database, new[] { 0f, 0f, speed }));
    }

    // The best row is in the middle, so neither the first nor the last row can be returned by accident.
    [Test]
    public void FindBest_BestRowInTheMiddle_IsNotLostLater()
    {
      FeatureDatabase database = Database(1, 5, Step(9f), Step(7f), Step(1f), Step(5f), Step(8f));

      Assert.AreEqual(2, MotionSearch.FindBest(database, database.GetRow(2)));
    }

    [Test]
    public void FindBest_QueryOfOtherLength_Throws()
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));

      Assert.Throws<ArgumentException>(() => MotionSearch.FindBest(database, new float[2]));
    }

    // ---------- Real file ----------

    [Test]
    public void FindBest_NeutralWalk_FramesFindThemselves()
    {
      FeatureDatabase database = NeutralWalk();

      foreach (int row in new[] { 0, 681, 1673, database.RowCount - 1 })
        Assert.AreEqual(row, MotionSearch.FindBest(database, database.GetRow(row)));
    }
  }
}
