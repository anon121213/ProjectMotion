using System;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  // A point is four numbers: position right, position forward, look right, look forward.
  public class DesiredTrajectoryTests
  {
    private const float Tolerance = 1e-5f;

    [Test]
    public void Write_WalkForward()
    {
      AssertTrajectory(new float2(0f, 0.7f), new float2(0f, 1f), new[] { 0.2f, 0.4f, 0.6f },
        0f, 0.14f, 0f, 1f,
        0f, 0.28f, 0f, 1f,
        0f, 0.42f, 0f, 1f);
    }

    // All numbers are different, so none of them can be mixed up.
    // The position grows with time, the look direction does not: its length is always 1.
    [Test]
    public void Write_EveryNumberHasItsOwnCell()
    {
      AssertTrajectory(new float2(1f, 2f), new float2(0.6f, 0.8f), new[] { 0.5f, 2f },
        0.5f, 1f, 0.6f, 0.8f,
        2f, 4f, 0.6f, 0.8f);
    }

    // Aiming: the character steps to the left and still looks forward.
    [Test]
    public void Write_LookDoesNotFollowVelocity()
    {
      AssertTrajectory(new float2(-0.7f, 0f), new float2(0f, 1f), new[] { 0.2f },
        -0.14f, 0f, 0f, 1f);
    }

    [Test]
    public void Write_Standing_StaysInPlaceAndKeepsLook()
    {
      AssertTrajectory(float2.zero, new float2(1f, 0f), new[] { 0.2f, 0.4f },
        0f, 0f, 1f, 0f,
        0f, 0f, 1f, 0f);
    }

    [Test]
    public void Write_TooShortTrajectory_Throws()
    {
      Assert.Throws<IndexOutOfRangeException>(() =>
        DesiredTrajectory.Write(new float2(0f, 1f), new float2(0f, 1f), new[] { 0.2f, 0.4f }, new float[7]));
    }

    // ---------- Helpers ----------

    private static void AssertTrajectory(float2 velocity, float2 look, float[] times, params float[] expected)
    {
      // Filled with NaN first, so a cell that was not written fails the test.
      var actual = new float[expected.Length];
      Array.Fill(actual, float.NaN);

      DesiredTrajectory.Write(velocity, look, times, actual);

      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"point {i / 4}, number {i % 4}");
    }
  }
}
