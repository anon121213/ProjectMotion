using MotionMatching.Animation;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  // A rotation vector is an arrow: it points along the axis, and its length is the angle in radians.
  public class RotationVectorTests
  {
    private const float Tolerance = 1e-4f;

    [TestCase(30f, 0f, 0f)]
    [TestCase(0f, 30f, 0f)]
    [TestCase(0f, 0f, 30f)]
    [TestCase(-30f, 0f, 0f)]
    [TestCase(0f, -90f, 0f)]
    [TestCase(0f, 0f, 179f)]
    public void FromQuaternion_ArrowPointsAlongTheAxis(float x, float y, float z)
    {
      float3 expected = math.radians(new float3(x, y, z));
      quaternion rotation = quaternion.AxisAngle(math.normalize(expected), math.length(expected));

      AssertEqual(expected, RotationVector.FromQuaternion(rotation));
    }

    // The axis does not have to be X, Y or Z: here it is (0.6, 0, 0.8), and the angle is 50 degrees.
    [Test]
    public void FromQuaternion_TiltedAxis()
    {
      quaternion rotation = quaternion.AxisAngle(new float3(0.6f, 0f, 0.8f), math.radians(50f));

      AssertEqual(math.radians(new float3(30f, 0f, 40f)), RotationVector.FromQuaternion(rotation));
    }

    [Test]
    public void FromQuaternion_NoRotation_IsZero()
    {
      Assert.AreEqual(float3.zero, RotationVector.FromQuaternion(quaternion.identity));
    }

    // Four numbers with the opposite signs are the same rotation.
    [Test]
    public void FromQuaternion_OppositeSigns_IsTheSameRotation()
    {
      quaternion rotation = quaternion.AxisAngle(new float3(0.6f, 0f, 0.8f), math.radians(50f));

      AssertEqual(RotationVector.FromQuaternion(rotation), RotationVector.FromQuaternion(new quaternion(-rotation.value)));
    }

    // 270 degrees to the right is 90 degrees to the left. A joint must never go the long way around.
    [Test]
    public void FromQuaternion_TakesTheShortWay()
    {
      quaternion rotation = quaternion.AxisAngle(new float3(0f, 1f, 0f), math.radians(270f));

      AssertEqual(math.radians(new float3(0f, -90f, 0f)), RotationVector.FromQuaternion(rotation));
    }

    // Where the arrow "forward" looks after the rotation: 90 degrees around X is down, around Y is to the right.
    [TestCase(90f, 0f, 0f, 0f, -1f, 0f)]
    [TestCase(0f, 90f, 0f, 1f, 0f, 0f)]
    [TestCase(0f, -90f, 0f, -1f, 0f, 0f)]
    [TestCase(0f, 0f, 90f, 0f, 0f, 1f)]
    public void ToQuaternion_Rotates(float x, float y, float z, float lookX, float lookY, float lookZ)
    {
      quaternion rotation = RotationVector.ToQuaternion(math.radians(new float3(x, y, z)));

      AssertEqual(new float3(lookX, lookY, lookZ), math.mul(rotation, new float3(0f, 0f, 1f)));
    }

    [Test]
    public void ToQuaternion_Zero_IsNoRotation()
    {
      Assert.AreEqual(quaternion.identity, RotationVector.ToQuaternion(float3.zero));
    }

    // A melting difference gets smaller and smaller, and on the way to zero nothing may break.
    [TestCase(1f)]
    [TestCase(1e-3f)]
    [TestCase(1e-6f)]
    [TestCase(1e-12f)]
    [TestCase(1e-30f)]
    public void ThereAndBack_GivesTheSameArrow(float length)
    {
      float3 vector = math.normalize(new float3(1f, -2f, 3f)) * length;

      float3 result = RotationVector.FromQuaternion(RotationVector.ToQuaternion(vector));

      Assert.That(math.all(math.isfinite(result)), $"{result}");
      Assert.AreEqual(0f, math.distance(vector, result), math.max(length * 1e-3f, 1e-9f));
    }

    private static void AssertEqual(float3 expected, float3 actual)
    {
      Assert.AreEqual(expected.x, actual.x, Tolerance, "x");
      Assert.AreEqual(expected.y, actual.y, Tolerance, "y");
      Assert.AreEqual(expected.z, actual.z, Tolerance, "z");
    }
  }
}
