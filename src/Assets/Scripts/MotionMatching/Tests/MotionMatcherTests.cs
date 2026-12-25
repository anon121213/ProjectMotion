using System;
using MotionMatching.Bvh;
using NUnit.Framework;
using Unity.Mathematics;
using static MotionMatching.Tests.FeatureTestData;

namespace MotionMatching.Tests
{
  public class MotionMatcherTests
  {
    private const float Tolerance = 1e-4f;
    private const float DegreesTolerance = 0.01f;

    // Shorter than the search interval, so one update only plays the clip.
    private const float DeltaTime = 0.05f;

    private static readonly float2 NoStick = float2.zero;

    // ---------- Pose ----------

    // The actor stands somewhere in the room and looks to the right. The pose must not know about it,
    // and it must not depend on where the character looks in the game.
    [TestCase(0f)]
    [TestCase(90f)]
    [TestCase(180f)]
    public void Positions_AreTakenOffTheActorsPlace(float characterDegrees)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 4, _ => new float4(5f, 1f, 7f, 90f)), 1, 3);

      matcher.Update(DeltaTime, NoStick, Heading(characterDegrees));

      AssertEqual(new float3(0f, 1f, 0f), matcher.Positions[0], "hips");
      AssertEqual(new float3(0f, 1f, 0.2f), matcher.Positions[1], "the bone in front of the hips");
    }

    // ---------- Movement ----------

    // The actor walks 1 m/s, so 0.05 s is 5 cm, always where the character looks.
    [TestCase(0f, 0f, 0.05f)]
    [TestCase(90f, 0.05f, 0f)]
    [TestCase(180f, 0f, -0.05f)]
    [TestCase(-90f, -0.05f, 0f)]
    public void DeltaPosition_GoesWhereTheCharacterLooks(float characterDegrees, float x, float z)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 4, WalkForward), 1, 3);

      matcher.Update(DeltaTime, NoStick, Heading(characterDegrees));

      AssertEqual(new float3(x, 0f, z), matcher.DeltaPosition, "step");
    }

    // The same walk, but the actor crosses the room to the right.
    [Test]
    public void DeltaPosition_DoesNotDependOnTheActorsDirection()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 4, frame => new float4(frame * 0.1f, 1f, 0f, 90f)), 1, 3);

      matcher.Update(DeltaTime, NoStick, quaternion.identity);

      AssertEqual(new float3(0f, 0f, 0.05f), matcher.DeltaPosition, "step");
    }

    [TestCase(0.01f)]
    [TestCase(0.02f)]
    [TestCase(0.08f)]
    public void DeltaPosition_DependsOnDeltaTime(float deltaTime)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 4, WalkForward), 1, 3);

      matcher.Update(deltaTime, NoStick, quaternion.identity);

      Assert.AreEqual(deltaTime, matcher.DeltaPosition.z, Tolerance);
    }

    // It is the step of this update only. The sum lives in the game.
    [Test]
    public void DeltaPosition_IsNotAccumulated()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 20, WalkForward), 1, 19);

      for (int i = 0; i < 30; i++)
      {
        matcher.Update(DeltaTime, NoStick, quaternion.identity);
        Assert.AreEqual(0.05f, matcher.DeltaPosition.z, Tolerance, $"update {i}");
      }
    }

    // The hips go up and down with every step, the character stays on the floor.
    [Test]
    public void DeltaPosition_StaysOnTheFloor()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 4, frame => new float4(0f, frame, 0f, 0f)), 1, 3);

      matcher.Update(DeltaTime, NoStick, quaternion.identity);

      Assert.AreEqual(0f, matcher.DeltaPosition.y);
    }

    // ---------- Turn ----------

    // 10 degrees in a frame of 0.1 s is 5 degrees in 0.05 s. The last two cases cross 180 degrees.
    [TestCase(0f, 10f, 5f)]
    [TestCase(0f, -10f, -5f)]
    [TestCase(90f, 10f, 5f)]
    [TestCase(175f, 10f, 5f)]
    [TestCase(-175f, -10f, -5f)]
    [TestCase(40f, 0f, 0f)]
    public void DeltaRotation_IsTheTurnOfTheActor(float startDegrees, float degreesPerFrame, float expected)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 4, frame => new float4(0f, 1f, 0f, startDegrees + frame * degreesPerFrame)), 1, 3);

      matcher.Update(DeltaTime, NoStick, quaternion.identity);

      Assert.AreEqual(expected, Degrees(matcher.DeltaRotation), DegreesTolerance);
    }

    [Test]
    public void DeltaRotation_DoesNotDependOnTheCharacter()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 4, frame => new float4(0f, 1f, 0f, frame * 10f)), 1, 3);

      matcher.Update(DeltaTime, NoStick, Heading(120f));

      Assert.AreEqual(5f, Degrees(matcher.DeltaRotation), DegreesTolerance);
    }

    // ---------- Playback ----------

    // The height of the hips is the number of the frame.
    [TestCase(0.005f, 3)]
    [TestCase(0.025f, 5)]
    [TestCase(0.085f, 11)]
    public void Update_PlaysTheClipAtItsOwnSpeed(float deltaTime, int expectedFrame)
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 20, HeightIsFrame), 3, 19);

      matcher.Update(deltaTime, NoStick, quaternion.identity);

      Assert.AreEqual(expectedFrame, matcher.Positions[0].y, Tolerance);
    }

    [Test]
    public void Update_AfterTheLastFrame_StartsAgain()
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 20, HeightIsFrame), 3, 10);

      matcher.Update(0.085f, NoStick, quaternion.identity);
      Assert.AreEqual(3f, matcher.Positions[0].y, Tolerance, "the first frame again");

      matcher.Update(0.025f, NoStick, quaternion.identity);
      Assert.AreEqual(5f, matcher.Positions[0].y, Tolerance, "and it plays on from there");
    }

    // Frames outside of the range are T-poses in the dataset.
    [Test]
    public void Update_NeverLeavesUsefulFrames()
    {
      MotionMatcher matcher = Matcher(Clip(0.03f, 30, HeightIsFrame), 5, 20);

      for (int i = 0; i < 500; i++)
      {
        matcher.Update(1f / 60f, new float2(0f, 1f), quaternion.identity);
        Assert.That(matcher.Positions[0].y, Is.InRange(5f - Tolerance, 20f + Tolerance), $"update {i}");
      }
    }

    // ---------- Trajectories ----------

    // The stick is in the axes of the screen, the trajectory is in the axes of the character.
    // For a character that looks to the right, "up the screen" is to the left.
    [TestCase(0f, 0f, 1f)]
    [TestCase(90f, -1f, 0f)]
    [TestCase(180f, 0f, -1f)]
    [TestCase(-90f, 1f, 0f)]
    public void StickTrajectory_IsRelativeToTheCharacter(float characterDegrees, float right, float forward)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 10, WalkForward), 1, 5, 0.2f, 0.4f);

      matcher.Update(DeltaTime, new float2(0f, 2f), Heading(characterDegrees));

      // 2 m/s: 0.4 m after 0.2 s and 0.8 m after 0.4 s
      AssertEqual(new[]
      {
        right * 0.4f, forward * 0.4f, right, forward,
        right * 0.8f, forward * 0.8f, right, forward
      }, matcher.StickTrajectory);
    }

    [Test]
    public void StickTrajectory_ReleasedStick_StandsAndLooksForward()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 10, WalkForward), 1, 5, 0.2f);

      matcher.Update(DeltaTime, NoStick, Heading(90f));

      AssertEqual(new[] { 0f, 0f, 0f, 1f }, matcher.StickTrajectory);
    }

    [Test]
    public void FoundTrajectory_IsTheFutureOfTheClip()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 10, WalkForward), 1, 5, 0.2f, 0.4f);

      matcher.Update(DeltaTime, NoStick, Heading(90f));

      AssertEqual(new[] { 0f, 0.2f, 0f, 1f, 0f, 0.4f, 0f, 1f }, matcher.FoundTrajectory);
    }

    // ---------- Search ----------

    // Every frame is faster than the previous one, so every row of the database is different.
    // The search runs on frame 11. From there the clip moves 0.48 m in 0.2 s, and the stick asks for the same 2.4 m/s,
    // so there is no reason to jump.
    [Test]
    public void Update_StickWantsWhatTheClipDoes_KeepsTheFrame()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 30, frame => new float4(0f, frame, 0.01f * frame * frame, 0f)), 10, 25, 0.2f);

      for (int i = 0; i < 4; i++)
        matcher.Update(0.04f, new float2(0f, 2.4f), quaternion.identity);

      Assert.AreEqual(11f, matcher.Positions[0].y, Tolerance);
    }

    // The first half of the clip is a walk, 1 m/s, the second half is a run, 3 m/s.
    // Nobody tells the matcher to run, it only gets the speed of the stick.
    [TestCase(1f, 1f)]
    [TestCase(3f, 3f)]
    public void Update_StickSpeed_ChoosesWalkOrRun(float stickSpeed, float expectedSpeed)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 60, WalkThenRun), 1, 55, 0.2f, 0.4f);

      for (int i = 0; i < 20; i++)
        matcher.Update(DeltaTime, new float2(0f, stickSpeed), quaternion.identity);

      Assert.AreEqual(expectedSpeed, matcher.DeltaPosition.z / DeltaTime, 0.01f);
    }

    // ---------- Real file ----------

    // Ten seconds in the game. The stick is held in the axes of the screen, so the character turns to it
    // and then walks straight, it does not spin.
    [TestCase(0f, 0.7f, 0f)]
    [TestCase(0.7f, 0f, 90f)]
    [TestCase(0f, -0.7f, 180f)]
    public void Update_NeutralWalk_CharacterFollowsTheStick(float stickRight, float stickForward, float expectedDegrees)
    {
      var matcher = new MotionMatcher(NeutralWalkClip(), NeutralFirstFrame, NeutralLastFrame,
        new[] { 0.2f, 0.4f, 0.6f }, new[] { "LeftAnkle", "RightAnkle" }, "Hips");
      var stick = new float2(stickRight, stickForward);
      float3 position = float3.zero;
      quaternion heading = quaternion.identity;

      for (int i = 0; i < 600; i++)
      {
        matcher.Update(1f / 60f, stick, heading);
        position += matcher.DeltaPosition;
        heading = math.mul(heading, matcher.DeltaRotation);
      }

      float walked = math.dot(position.xz, math.normalize(stick));
      float missed = Degrees(math.mul(heading, math.inverse(Heading(expectedDegrees))));
      Assert.That(walked, Is.InRange(5f, 9f), "meters along the stick");
      Assert.That(math.abs(missed), Is.LessThan(30f), "degrees between the look and the stick");
    }

    // ---------- Helpers ----------

    private static float4 WalkForward(int frame) => new float4(0f, 1f, frame * 0.1f, 0f);

    private static float4 HeightIsFrame(int frame) => new float4(0f, frame, 0f, 0f);

    private static float4 WalkThenRun(int frame) =>
      new float4(0f, 1f, frame < 30 ? frame * 0.1f : 3f + (frame - 30) * 0.3f, 0f);

    // Two joints: the hips and a bone 0.2 m in front of them, like the needle of a compass.
    // For every frame the function returns x, y, z of the hips and their turn to the right in degrees.
    private static BvhData Clip(float frameTime, int frameCount, Func<int, float4> hips)
    {
      var motion = new float[frameCount * 4];
      for (int frame = 0; frame < frameCount; frame++)
      {
        float4 values = hips(frame);
        for (int i = 0; i < 4; i++)
          motion[frame * 4 + i] = values[i];
      }

      return new BvhData(
        new[] { "Hips", "Needle" },
        new[] { -1, 0 },
        new[] { float3.zero, new float3(0f, 0f, 0.2f) },
        new[] { 0, 4 },
        new[] { 4, 0 },
        new[] { BvhChannel.XPosition, BvhChannel.YPosition, BvhChannel.ZPosition, BvhChannel.YRotation },
        frameCount, frameTime, motion);
    }

    private static MotionMatcher Matcher(BvhData clip, int firstFrame, int lastFrame, params float[] trajectoryTimes) =>
      new MotionMatcher(clip, firstFrame, lastFrame, trajectoryTimes, Array.Empty<string>(), "Hips");

    private static quaternion Heading(float degrees) => quaternion.RotateY(math.radians(degrees));

    private static float Degrees(quaternion rotation)
    {
      float3 forward = math.mul(rotation, new float3(0f, 0f, 1f));
      return math.degrees(math.atan2(forward.x, forward.z));
    }

    private static void AssertEqual(float3 expected, float3 actual, string message)
    {
      Assert.AreEqual(expected.x, actual.x, Tolerance, $"{message}, x");
      Assert.AreEqual(expected.y, actual.y, Tolerance, $"{message}, y");
      Assert.AreEqual(expected.z, actual.z, Tolerance, $"{message}, z");
    }

    private static void AssertEqual(float[] expected, ReadOnlySpan<float> actual)
    {
      Assert.AreEqual(expected.Length, actual.Length, "length");
      for (int i = 0; i < expected.Length; i++)
        Assert.AreEqual(expected[i], actual[i], Tolerance, $"number {i}");
    }
  }
}
