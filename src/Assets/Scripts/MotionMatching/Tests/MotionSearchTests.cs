using System;
using MotionMatching.Features;
using MotionMatching.Search;
using NUnit.Framework;
using Unity.Mathematics;
using static MotionMatching.Tests.FeatureTestData;

namespace MotionMatching.Tests
{
  public class MotionSearchTests
  {
    [TearDown]
    public void TearDown() => DisposeDatabases();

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

    // ---------- What played recently ----------

    // It is 14.4 s now, the last half a second does not count, so the border is 13.9 s.
    // The query is row 1. If row 1 played after the border, the next best is row 0.
    [TestCase(14.1f, 0)]
    [TestCase(12f, 1)]
    [TestCase(float.MinValue, 1)]
    public void FindBest_RowPlayedRecently_TakesTheNextBest(float playedAt, int expected)
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));
      float[] history = { float.MinValue, playedAt, float.MinValue };

      Assert.AreEqual(expected, MotionSearch.FindBest(database, database.GetRow(1), history, 13.9f));
    }

    // Every row has its own time: the neighbours played just now, row 1 did not.
    [Test]
    public void FindBest_OtherRowsPlayedRecently_StillTakesTheBest()
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));
      float[] history = { 14.3f, 12f, 14.4f };

      Assert.AreEqual(1, MotionSearch.FindBest(database, database.GetRow(1), history, 13.9f));
    }

    // A very short clip: everything has just played, there is nothing to choose from.
    [Test]
    public void FindBest_EverythingPlayedRecently_FindsNothing()
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));
      float[] history = { 14.2f, 14.3f, 14.4f };

      Assert.AreEqual(-1, MotionSearch.FindBest(database, database.GetRow(1), history, 13.9f));
    }

    // ---------- Allowed rows ----------

    // The query is row 1. When it is not allowed, the next best is row 0, then row 2.
    [TestCase(true, true, true, 1)]
    [TestCase(true, false, true, 0)]
    [TestCase(false, false, true, 2)]
    [TestCase(false, false, false, -1)]
    public void FindBest_SomeRowsAreNotAllowed_TakesTheBestOfTheRest(bool first, bool second, bool third, int expected)
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));
      bool[] allowed = { first, second, third };

      Assert.AreEqual(expected, MotionSearch.FindBest(database, database.GetRow(1), allowedRows: allowed));
    }

    // Row 0 has just played, row 1 is not allowed. Only row 2 passes both checks.
    [Test]
    public void FindBest_NotAllowedAndPlayedRecently_BothAreSkipped()
    {
      FeatureDatabase database = Database(1, 3, Step(1f), Step(2f), Step(6f));
      float[] history = { 14.3f, float.MinValue, float.MinValue };
      bool[] allowed = { true, false, true };

      Assert.AreEqual(2, MotionSearch.FindBest(database, database.GetRow(1), history, 13.9f, allowed));
    }

    // ---------- Query ----------

    // Feature 0 plays the legs, features 1 and 2 play the trajectory.
    // Feature 1 has mean 20 and deviation 8.164966, features 0 and 2 have mean 3 and deviation 2.160247.
    [TestCase(0, -0.925820f)]
    [TestCase(1, -0.462910f)]
    [TestCase(2, 1.388730f)]
    public void BuildQuery_KeepsLegsAndReplacesTrajectory(int currentRow, float legs)
    {
      var query = new float[3];

      MotionSearch.BuildQuery(LegsAndTrajectory(), currentRow, 1, new[] { 30f, 1f }, query);

      Assert.AreEqual(legs, query[0], Tolerance, "legs of the current row");
      Assert.AreEqual(1.224745f, query[1], Tolerance, "trajectory, normalized");
      Assert.AreEqual(-0.925820f, query[2], Tolerance, "trajectory, normalized");
    }

    [Test]
    public void BuildQuery_DoesNotChangeDatabase()
    {
      FeatureDatabase database = LegsAndTrajectory();
      float[] before = database.GetRow(1).ToArray();

      MotionSearch.BuildQuery(database, 1, 1, new[] { 500f, -500f }, new float[3]);

      CollectionAssert.AreEqual(before, database.GetRow(1).ToArray());
    }

    // The player wants exactly what the animation already does, so there is no reason to jump.
    [TestCase(0, 10f, 1f)]
    [TestCase(1, 30f, 2f)]
    [TestCase(2, 20f, 6f)]
    public void BuildQuery_TrajectoryOfCurrentRow_FindsCurrentRow(int currentRow, float first, float second)
    {
      FeatureDatabase database = LegsAndTrajectory();
      var query = new float[3];

      MotionSearch.BuildQuery(database, currentRow, 1, new[] { first, second }, query);

      Assert.AreEqual(currentRow, MotionSearch.FindBest(database, query));
    }

    // ---------- Real file ----------

    [Test]
    public void FindBest_NeutralWalk_FramesFindThemselves()
    {
      FeatureDatabase database = NeutralWalk();

      foreach (int row in new[] { 0, 681, 1673, database.RowCount - 1 })
        Assert.AreEqual(row, MotionSearch.FindBest(database, database.GetRow(row)));
    }

    // The same legs and three sticks: 30 degrees to the left, forward, 30 degrees to the right.
    // Feature 25 is where the person looks after 0.6 s, more is further to the right.
    [TestCase(681)]
    [TestCase(1673)]
    public void BuildQuery_NeutralWalk_StickTurnsTheCharacter(int currentRow)
    {
      FeatureDatabase database = NeutralWalk();

      float left = database.GetRow(FindForStick(database, currentRow, -30f))[25];
      float forward = database.GetRow(FindForStick(database, currentRow, 0f))[25];
      float right = database.GetRow(FindForStick(database, currentRow, 30f))[25];

      Assert.Less(left, forward - 0.5f);
      Assert.Greater(right, forward + 0.5f);
    }

    // ---------- Helpers ----------

    private static FeatureDatabase LegsAndTrajectory() => Database(1, 3,
      new float3(1f, 10f, 1f),
      new float3(2f, 30f, 2f),
      new float3(6f, 20f, 6f));

    private static int FindForStick(FeatureDatabase database, int currentRow, float degrees)
    {
      const float WalkSpeed = 0.7f;
      const int TrajectoryStart = 15;

      math.sincos(math.radians(degrees), out float right, out float forward);
      var look = new float2(right, forward);
      var trajectory = new float[12];
      DesiredTrajectory.Write(StraightTrajectory(look * WalkSpeed, quaternion.identity, 0.2f, 0.4f, 0.6f), quaternion.identity, trajectory);

      var query = new float[27];
      MotionSearch.BuildQuery(database, currentRow, TrajectoryStart, trajectory, query);
      return MotionSearch.FindBest(database, query);
    }
  }
}
