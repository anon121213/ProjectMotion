using System;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  // The points are in the axes of the screen: x is right, y is up. In the trajectory they are in the axes of the character,
  // four numbers for a point: position right, position forward, look right, look forward.
  public class DesiredTrajectoryTests
  {
    private const float Tolerance = 1e-5f;

    // All numbers are different, so none of them can be mixed up. The character looks up the screen, so the axes are the same.
    [Test]
    public void Write_EveryNumberHasItsOwnCell()
    {
      AssertTrajectory(0f, new[] { Point(0.5f, 1f, 0.6f, 0.8f), Point(2f, 4f, -0.8f, 0.6f) },
        0.5f, 1f, 0.6f, 0.8f,
        2f, 4f, -0.8f, 0.6f);
    }

    // The same point, 3 m up and 1 m to the right of the screen, and the look is up.
    // A character that looks to the right has it on its left.
    [TestCase(0f, 1f, 3f, 0f, 1f)]
    [TestCase(90f, -3f, 1f, -1f, 0f)]
    [TestCase(180f, -1f, -3f, 0f, -1f)]
    [TestCase(-90f, 3f, -1f, 1f, 0f)]
    public void Write_IsRelativeToTheCharacter(float characterDegrees, float right, float forward, float lookRight, float lookForward)
    {
      AssertTrajectory(characterDegrees, new[] { Point(1f, 3f, 0f, 1f) }, right, forward, lookRight, lookForward);
    }

    // Aiming: the character steps to the left and still looks forward.
    [Test]
    public void Write_LookDoesNotFollowTheWay()
    {
      AssertTrajectory(0f, new[] { Point(-0.14f, 0f, 0f, 1f) }, -0.14f, 0f, 0f, 1f);
    }

    [Test]
    public void Write_TooShortTrajectory_Throws()
    {
      Assert.Throws<IndexOutOfRangeException>(() =>
        DesiredTrajectory.Write(new[] { Point(0f, 1f, 0f, 1f), Point(0f, 2f, 0f, 1f) }, quaternion.identity, new float[7]));
    }

    // ---------- Helpers ----------

    private static TrajectoryPoint Point(float x, float y, float lookX, float lookY) =>
      new TrajectoryPoint { Position = new float2(x, y), Look = new float2(lookX, lookY) };

    private static void AssertTrajectory(float characterDegrees, TrajectoryPoint[] points, params float[] expected)
    {
      // Filled with NaN first, so a cell that was not written fails the test.
      var actual = new float[expected.Length];
      Array.Fill(actual, float.NaN);

      DesiredTrajectory.Write(points, quaternion.RotateY(math.radians(characterDegrees)), actual);

      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"point {i / 4}, number {i % 4}");
    }
  }
}
