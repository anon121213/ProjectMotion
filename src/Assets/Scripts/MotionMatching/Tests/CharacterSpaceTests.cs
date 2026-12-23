using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  public class CharacterSpaceTests
  {
    private const float Tolerance = 1e-4f;

    // The right foot is 10 cm to the right of the hips, 90 cm below and 30 cm ahead.
    private static readonly float3 RightFoot = new float3(0.1f, -0.9f, 0.3f);
    private static readonly float3 Hips = new float3(1f, 0.9f, 2f);

    // ---------- Local position ----------

    [Test]
    public void GetLocalPosition_OtherPlaceInRoom_ReturnsSameFoot()
    {
      AssertFloat3(RightFoot, CharacterSpace.GetLocalPosition(
        new float3(1.1f, 0f, 2.3f), new float3(1f, 0.9f, 2f), quaternion.identity));
      AssertFloat3(RightFoot, CharacterSpace.GetLocalPosition(
        new float3(-2.9f, 0f, 5.3f), new float3(-3f, 0.9f, 5f), quaternion.identity));
    }

    // The same step, but the character faces another direction.
    [TestCase(0f, 1.1f, 2.3f)]
    [TestCase(90f, 1.3f, 1.9f)]
    [TestCase(180f, 0.9f, 1.7f)]
    [TestCase(-90f, 0.7f, 2.1f)]
    public void GetLocalPosition_TurnedCharacter_ReturnsSameFoot(float turn, float footX, float footZ)
    {
      float3 actual = CharacterSpace.GetLocalPosition(new float3(footX, 0f, footZ), Hips, Rotation(turn));
      AssertFloat3(RightFoot, actual);
    }

    [Test]
    public void GetLocalPosition_LeftFoot_IsNegativeOnX()
    {
      float3 actual = CharacterSpace.GetLocalPosition(new float3(0.9f, 0f, 2.3f), Hips, quaternion.identity);
      AssertFloat3(new float3(-0.1f, -0.9f, 0.3f), actual);
    }

    // ---------- Heading ----------

    [TestCase(0f, 0f, 0f)]
    [TestCase(90f, 0f, 0f)]
    [TestCase(90f, 19f, 0f)]
    [TestCase(37f, 19f, 8f)]
    [TestCase(180f, -10f, 5f)]
    [TestCase(-120f, 60f, -15f)]
    public void GetHeading_LeanedHips_KeepsOnlyTurn(float turn, float lean, float roll)
    {
      AssertRotation(Rotation(turn), CharacterSpace.GetHeading(Rotation(turn, lean, roll)));
    }

    // The reason why heading exists: leaning must not look like another step.
    [Test]
    public void GetHeading_CharacterLeans_FootStaysTheSame()
    {
      var foot = new float3(1.3f, 0f, 1.9f);
      quaternion upright = CharacterSpace.GetHeading(Rotation(90f));
      quaternion leaned = CharacterSpace.GetHeading(Rotation(90f, 19f, 8f));

      AssertFloat3(RightFoot, CharacterSpace.GetLocalPosition(foot, Hips, upright));
      AssertFloat3(RightFoot, CharacterSpace.GetLocalPosition(foot, Hips, leaned));
    }

    // ---------- Helpers ----------

    // Degrees: turn around Y, then lean around X, then roll around Z. The order is the same as in 100STYLE.
    private static quaternion Rotation(float turn, float lean = 0f, float roll = 0f) =>
      math.mul(quaternion.RotateY(math.radians(turn)),
        math.mul(quaternion.RotateX(math.radians(lean)), quaternion.RotateZ(math.radians(roll))));

    private static void AssertFloat3(float3 expected, float3 actual)
    {
      Assert.AreEqual(expected.x, actual.x, Tolerance, "x");
      Assert.AreEqual(expected.y, actual.y, Tolerance, "y");
      Assert.AreEqual(expected.z, actual.z, Tolerance, "z");
    }

    // q and -q describe the same rotation, so the sign is aligned before comparing.
    private static void AssertRotation(quaternion expected, quaternion actual)
    {
      float4 e = expected.value;
      float4 a = math.dot(expected.value, actual.value) < 0f ? -actual.value : actual.value;
      Assert.AreEqual(e.x, a.x, Tolerance, "x");
      Assert.AreEqual(e.y, a.y, Tolerance, "y");
      Assert.AreEqual(e.z, a.z, Tolerance, "z");
      Assert.AreEqual(e.w, a.w, Tolerance, "w");
    }
  }
}
