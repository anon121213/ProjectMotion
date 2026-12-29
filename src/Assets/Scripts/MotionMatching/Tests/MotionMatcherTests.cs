using System;
using System.Collections.Generic;
using MotionMatching.Animation;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;
using static MotionMatching.Tests.FeatureTestData;

namespace MotionMatching.Tests
{
  public class MotionMatcherTests
  {
    [TearDown]
    public void TearDown() => DisposeDatabases();

    private const float Tolerance = 1e-4f;
    private const float DegreesTolerance = 0.01f;
    private const float SpeedTolerance = 0.01f;

    // Shorter than the search interval, so one update only plays the clip.
    private const float DeltaTime = 0.05f;

    // For clips with 0.01 s per frame: the frame is about to end, and one more moment ends it.
    private const float AlmostFourFrames = 0.03996f;
    private const float AlmostSixFrames = 0.05996f;
    private const float Moment = 0.00005f;

    private static readonly float2 NoStick = float2.zero;

    // Joints of RotatedClip.
    private const int Hips = 0;
    private const int Front = 1;
    private const int Right = 2;

    // Joints of ArmClip.
    private const int Elbow = 1;
    private const int Hand = 2;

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

    // The actor walks sideways: faces to the right of the room, and the hips are turned 40 degrees further.
    // The character faces forward, so the turn of the hips stays in the pose.
    [Test]
    public void Positions_HipsAreTurnedAway_KeepTheirTurn()
    {
      MotionMatcher matcher = Matcher(FacingClip(_ => 90f, _ => 40f), 1, 3);

      matcher.Update(DeltaTime, NoStick, quaternion.identity);

      AssertEqual(math.mul(Heading(40f), new float3(0f, 0f, 0.2f)), matcher.Positions[1], "the bone in front of the hips");
    }

    // The actor leans 30 degrees forward and crosses the room in different directions.
    // Taken off the place, it is always the same lean, it never turns to the side or backward.
    [TestCase(0f)]
    [TestCase(90f)]
    [TestCase(180f)]
    [TestCase(-90f)]
    public void Positions_KeepTheLeanOfTheActor(float actorDegrees)
    {
      MotionMatcher matcher = Matcher(RotatedClip(0.1f, 4, _ => new float3(30f, actorDegrees, 0f)), 1, 3);

      matcher.Update(DeltaTime, NoStick, quaternion.identity);

      AssertEqual(new float3(0f, -0.1f, 0.173205f), matcher.Positions[Front], "front");
      AssertEqual(new float3(0.2f, 0f, 0f), matcher.Positions[Right], "right");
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

    // The clip turns faster and faster: 0, 5, 20 and 45 degrees. Frame 3 is 25 degrees away from frame 2, not from the first ones.
    [Test]
    public void DeltaRotation_IsMeasuredFromThePreviousFrame()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 6, frame => new float4(0f, 1f, 0f, frame * frame * 5f)), 3, 5);

      matcher.Update(DeltaTime, NoStick, quaternion.identity);

      Assert.AreEqual(12.5f, Degrees(matcher.DeltaRotation), DegreesTolerance);
    }

    // The hips swing 10 degrees in every frame, but the actor faces the same way: the character must not turn with the hips.
    [TestCase(0f, 0f)]
    [TestCase(4f, 2f)]
    public void DeltaRotation_HipsSwing_FollowsTheFacing(float facingPerFrame, float expected)
    {
      MotionMatcher matcher = Matcher(FacingClip(frame => frame * facingPerFrame, frame => frame * 10f), 2, 4);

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

    // ---------- Steering ----------

    // The clip walks straight at 2 m/s. The stick asks to look at it after 0.2 s, so the character turns to it by itself:
    // 60 degrees in 0.2 s is 15 degrees in 0.05 s. In the last two cases the character does not look forward.
    [TestCase(0f, 0f, 0f)]
    [TestCase(0f, 60f, 15f)]
    [TestCase(0f, -60f, -15f)]
    [TestCase(30f, 90f, 15f)]
    [TestCase(-170f, 130f, -15f)]
    public void DeltaRotation_TurnsToTheStick(float characterDegrees, float stickDegrees, float expected)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 10, WalkAndTurn(2f, 0f)), 1, 5, 0.2f);

      matcher.Update(DeltaTime, Stick(stickDegrees, 2f), Heading(characterDegrees));

      Assert.AreEqual(expected, Degrees(matcher.DeltaRotation), DegreesTolerance);
    }

    // The clip turns too, 10 degrees in every frame of 0.1 s: 20 degrees in 0.2 s and 5 in this update.
    // Only what the clip does not do is added to it. In the last case the stick is 190 degrees away, and it is shorter to go 170 back.
    [TestCase(10f, 20f, 5f)]
    [TestCase(10f, 60f, 15f)]
    [TestCase(10f, -20f, -5f)]
    [TestCase(-10f, 170f, -47.5f)]
    public void DeltaRotation_ClipTurnsToo_AddsOnlyWhatIsMissing(float degreesPerFrame, float stickDegrees, float expected)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 10, WalkAndTurn(2f, degreesPerFrame)), 1, 5, 0.2f);

      matcher.Update(DeltaTime, Stick(stickDegrees, 2f), quaternion.identity);

      Assert.AreEqual(expected, Degrees(matcher.DeltaRotation), DegreesTolerance);
    }

    // 60 degrees are missing. A longer update turns more, and if the first point of the trajectory is further, there is more time.
    [TestCase(0.01f, 0.2f, 3f)]
    [TestCase(0.05f, 0.2f, 15f)]
    [TestCase(0.05f, 0.4f, 7.5f)]
    public void DeltaRotation_SteeringTakesTheTimeOfTheFirstPoint(float deltaTime, float firstPoint, float expected)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 20, WalkAndTurn(2f, 0f)), 1, 10, firstPoint, 0.8f);

      matcher.Update(deltaTime, Stick(60f, 2f), quaternion.identity);

      Assert.AreEqual(expected, Degrees(matcher.DeltaRotation), DegreesTolerance);
    }

    // It is about the body in the clip, not about the stick: the stick asks for 2 m/s in both cases.
    // A character that stands or only shifts from foot to foot must not be turned like a statue.
    [TestCase(0.9f, 0f)]
    [TestCase(1.1f, 15f)]
    public void DeltaRotation_BodyIsSlow_IsNotSteered(float clipSpeed, float expected)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 10, WalkAndTurn(clipSpeed, 0f)), 1, 5, 0.2f);

      matcher.Update(DeltaTime, Stick(60f, 2f), quaternion.identity);

      Assert.AreEqual(expected, Degrees(matcher.DeltaRotation), DegreesTolerance);
    }

    // The clip can only walk straight. The character comes to the direction of the stick at any frame rate
    // and never turns further than that.
    [TestCase(30f)]
    [TestCase(60f)]
    [TestCase(144f)]
    public void Update_ClipOnlyWalksStraight_CharacterTurnsToTheStick(float framesPerSecond)
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 60, WalkAndTurn(2f, 0f)), 1, 50, 0.2f);
      quaternion heading = quaternion.identity;

      for (int i = 0; i < 2f * framesPerSecond; i++)
      {
        matcher.Update(1f / framesPerSecond, Stick(120f, 2f), heading);
        heading = math.mul(heading, matcher.DeltaRotation);
        Assert.That(Degrees(heading), Is.InRange(0f, 120f + DegreesTolerance), $"update {i}");
      }

      Assert.AreEqual(120f, Degrees(heading), 0.1f);
    }

    // ---------- Playback ----------

    // The height of the hips is the number of the frame. Between two frames it is between two numbers.
    [TestCase(0.005f, 3.5f)]
    [TestCase(0.025f, 5.5f)]
    [TestCase(0.0825f, 11.25f)]
    public void Update_PlaysTheClipAtItsOwnSpeed(float deltaTime, float expectedFrame)
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 20, HeightIsFrame), 3, 19);

      matcher.Update(deltaTime, NoStick, quaternion.identity);

      Assert.AreEqual(expectedFrame, matcher.Positions[0].y, Tolerance);
    }

    // The game draws four times during one frame of the clip. The pose must move every time by a quarter of the way,
    // not stand for three updates and then jump.
    [Test]
    public void Update_GameIsFasterThanTheClip_PoseMovesInEveryUpdate()
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 20, HeightIsFrame), 3, 19);

      for (int i = 1; i <= 30; i++)
      {
        matcher.Update(0.0025f, NoStick, quaternion.identity);
        Assert.AreEqual(3f + i * 0.25f, matcher.Positions[0].y, 0.001f, $"update {i}");
      }
    }

    // The same for the joints: the hips lean 10 degrees more in every frame.
    [TestCase(0.025f, 12.5f)]
    [TestCase(0.05f, 15f)]
    [TestCase(0.175f, 27.5f)]
    public void Update_BetweenTwoFrames_JointsAreBetweenThem(float deltaTime, float expectedDegrees)
    {
      MotionMatcher matcher = Matcher(RotatedClip(0.1f, 6, frame => new float3(frame * 10f, 0f, 0f)), 1, 5);

      matcher.Update(deltaTime, NoStick, quaternion.identity);

      float lean = math.radians(expectedDegrees);
      AssertEqual(new float3(0f, -0.2f * math.sin(lean), 0.2f * math.cos(lean)), matcher.Positions[Front], "front");
    }

    // Frame 7 is the last useful one. If the file goes on, the pose goes on too, otherwise it would stand still for a moment.
    // If it is also the last one in the file, there is nothing to go to.
    [TestCase(20, 7.2f)]
    [TestCase(8, 7f)]
    public void Update_LastUsefulFrame_PoseGoesOnWhileTheFileDoes(int framesInTheFile, float expectedFrame)
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, framesInTheFile, HeightIsFrame), 3, 7);

      matcher.Update(0.042f, NoStick, quaternion.identity);

      Assert.AreEqual(expectedFrame, matcher.Positions[0].y, Tolerance);
    }

    // One long update jumps over the end of the clip. The pose stops exactly in the last useful frame.
    [Test]
    public void Update_LongerThanTheRestOfTheClip_StopsAtTheLastUsefulFrame()
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 20, HeightIsFrame), 3, 7);

      matcher.Update(0.058f, NoStick, quaternion.identity);

      Assert.AreEqual(7f, matcher.Positions[0].y, Tolerance);
    }

    // The pose is smoothed after a rewind, the speed is not, so here the speed tells the number of the frame.
    // The clip is so short that all of it has just played, so the search has nothing to offer, and the clip starts again.
    [Test]
    public void Update_ClipEndsAndNothingIsFound_StartsAgain()
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 20, SpeedIsFrame), 3, 10);

      matcher.Update(0.085f, NoStick, quaternion.identity);
      Assert.AreEqual(10f, matcher.DeltaPosition.z / 0.085f, SpeedTolerance, "it does not go over the last useful frame");

      matcher.Update(0.025f, NoStick, quaternion.identity);
      Assert.AreEqual(5f, matcher.DeltaPosition.z / 0.025f, SpeedTolerance, "two frames after the first one");
    }

    // The search runs three times and finds nothing, because nothing is allowed. In the middle of a clip it is not a reason
    // to start again: after 0.288 s it is frame 31.
    [Test]
    public void Update_NothingIsFoundInTheMiddle_ClipPlaysOn()
    {
      const float deltaTime = 0.012f;
      MotionMatcher matcher = Matcher(Clip(0.01f, 60, SpeedIsFrame), 3, 50);
      matcher.AllowSets(Array.Empty<int>());

      for (int i = 0; i < 24; i++)
        matcher.Update(deltaTime, NoStick, quaternion.identity);

      Assert.AreEqual(31f, matcher.DeltaPosition.z / deltaTime, SpeedTolerance);
    }

    // The clip is 0.9 s long. At the end only its beginning has not played for half a second, up to about frame 25.
    // The last frame is fast, so the best way to go on is the fastest of them, not frame 5, where the clip starts.
    // The search does not wait for its turn: the last frame is on the screen in one update only.
    [Test]
    public void Update_ClipEnds_GoesToTheBestFrameAtOnce()
    {
      const float deltaTime = 0.007f;
      const float lastFrame = 95f;
      MotionMatcher matcher = Matcher(Clip(0.01f, 110, SpeedIsFrame), 5, (int)lastFrame);
      float frame = 0f;

      for (int i = 0; i < 200 && frame < lastFrame - SpeedTolerance; i++)
      {
        matcher.Update(deltaTime, NoStick, quaternion.identity);
        frame = matcher.DeltaPosition.z / deltaTime;
      }
      Assert.AreEqual(lastFrame, frame, SpeedTolerance, "it has played to the end");

      matcher.Update(deltaTime, NoStick, quaternion.identity);
      Assert.That(matcher.DeltaPosition.z / deltaTime, Is.InRange(20f, 28f));
    }

    // Frames outside of the range are T-poses in the dataset.
    [Test]
    public void Update_NeverLeavesUsefulFrames()
    {
      const float deltaTime = 1f / 60f;
      MotionMatcher matcher = Matcher(Clip(0.01f, 30, SpeedIsFrame), 5, 20);

      for (int i = 0; i < 500; i++)
      {
        matcher.Update(deltaTime, new float2(0f, 1f), quaternion.identity);
        Assert.That(matcher.DeltaPosition.z / deltaTime, Is.InRange(5f - SpeedTolerance, 20f + SpeedTolerance), $"update {i}");
      }
    }

    // ---------- Smooth transitions ----------

    // At a rewind the difference between the screen and the clip is measured, and so is its speed.
    // Then the difference moves like a door with a closer: the speed is slowed down, and the difference is pulled to zero.
    // The expected numbers are (difference + (speed + y * difference) * time) * e ^ (-y * time), y = 2 * ln 2 / 0.1.

    // The clip goes from 2 m back to 1 m in one update, the screen must not.
    // The update is so short that the difference has no time to melt.
    [Test]
    public void Update_ClipRewound_PoseStaysOnTheScreen()
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 10, LastFramesAreHigher), 3, 8);

      matcher.Update(AlmostSixFrames, NoStick, quaternion.identity);
      Assert.AreEqual(2f, matcher.Positions[0].y, Tolerance, "the last frame");

      matcher.Update(Moment, NoStick, quaternion.identity);
      Assert.AreEqual(2f, matcher.Positions[0].y, 0.001f, "the clip is at the start again");
    }

    // The difference is 1 m. The hips stand still on the screen and in the clip, so it has no speed and only melts.
    [TestCase(0.01f, 1.99123f)]
    [TestCase(0.02f, 1.96798f)]
    [TestCase(0.028f, 1.94159f)]
    public void Update_AfterRewind_DifferenceMelts(float deltaTime, float expectedHeight)
    {
      MotionMatcher matcher = AtTheLastFrame(LastFramesAreHigher);

      matcher.Update(deltaTime, NoStick, quaternion.identity);

      Assert.AreEqual(expectedHeight, matcher.Positions[0].y, Tolerance);
    }

    [Test]
    public void Update_AfterRewind_MeltsTheSameAtAnyFrameRate()
    {
      MotionMatcher slow = AtTheLastFrame(LastFramesAreHigher);
      MotionMatcher fast = AtTheLastFrame(LastFramesAreHigher);

      slow.Update(0.036f, NoStick, quaternion.identity);
      for (int i = 0; i < 4; i++)
        fast.Update(0.009f, NoStick, quaternion.identity);

      Assert.AreEqual(slow.Positions[0].y, fast.Positions[0].y, Tolerance);
    }

    // On the screen the hips go up, 1 m/s. In the found frame they stand, go up at the same speed or go down.
    // The more the clip disagrees with the screen, the longer the hips fly on.
    // In 0.02 s the clip itself moves by two frames, it is 2 cm up or down.
    [TestCase(0f, 1.98314f)]
    [TestCase(1f, 1.98798f)]
    [TestCase(-1f, 1.97830f)]
    public void Update_AfterRewind_HipsKeepTheirSpeed(float clipSpeed, float expectedHeight)
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 10, RisesAtTheEnd(clipSpeed)), 3, 8);

      matcher.Update(0.055f, NoStick, quaternion.identity);
      Assert.AreEqual(2f, matcher.Positions[0].y, Tolerance, "in the middle of the last frame");

      matcher.Update(0.02f, NoStick, quaternion.identity);

      Assert.AreEqual(expectedHeight, matcher.Positions[0].y, Tolerance);
    }

    // The same as the first case, but the game has come to the last frame in short updates.
    // The first one is shorter, so that no update lands exactly between two frames. The hips are at 1.99625 m there.
    [Test]
    public void Update_AfterRewind_SpeedDoesNotDependOnTheFrameRate()
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 10, RisesAtTheEnd(0f)), 3, 8);

      matcher.Update(0.00125f, NoStick, quaternion.identity);
      for (int i = 0; i < 20; i++)
        matcher.Update(0.0025f, NoStick, quaternion.identity);
      Assert.AreEqual(1.99625f, matcher.Positions[0].y, Tolerance, "the last frame");

      matcher.Update(0.02f, NoStick, quaternion.identity);

      Assert.AreEqual(1.97951f, matcher.Positions[0].y, Tolerance);
    }

    // The hips lean 30 degrees forward in the last frames and stand straight in the others.
    // 0.02 s after the rewind 29.04 degrees are left. The other two joints have nothing to smooth.
    [Test]
    public void Update_AfterRewind_EveryJointHasItsOwnDifference()
    {
      MotionMatcher matcher = Matcher(RotatedClip(0.01f, 10, frame => new float3(frame < 7 ? 0f : 30f, 0f, 0f)), 3, 8);

      matcher.Update(0.055f, NoStick, quaternion.identity);
      AssertEqual(new float3(0f, -0.1f, 0.173205f), matcher.Positions[Front], "front in the last frame");

      matcher.Update(0.02f, NoStick, quaternion.identity);

      AssertEqual(float3.zero, matcher.Positions[Hips], "hips");
      AssertEqual(new float3(0f, -0.097082f, 0.174857f), matcher.Positions[Front], "front");
      AssertEqual(new float3(0.2f, 0f, 0f), matcher.Positions[Right], "right");
    }

    // The same three cases as for the height, but now the hips lean forward, 100 degrees per second.
    // After 0.02 s it is 30.56, 31.04 and 30.07 degrees, with the 2 degrees that the clip itself has moved.
    [TestCase(0f, -0.101674f, 0.172228f)]
    [TestCase(100f, -0.103126f, 0.171363f)]
    [TestCase(-100f, -0.100214f, 0.173081f)]
    public void Update_AfterRewind_JointKeepsItsSpeed(float clipSpeed, float expectedY, float expectedZ)
    {
      MotionMatcher matcher = Matcher(RotatedClip(0.01f, 10, frame => new float3(LeansAtTheEnd(frame, clipSpeed), 0f, 0f)), 3, 8);

      matcher.Update(0.055f, NoStick, quaternion.identity);
      matcher.Update(0.02f, NoStick, quaternion.identity);

      AssertEqual(new float3(0f, expectedY, expectedZ), matcher.Positions[Front], "front");
    }

    // The hips stand still, and only the elbow turns: 100 degrees per second to the right, while the arm points down.
    // The found frame turns to the left at the same speed. The arm must fly on around the same vertical axis:
    // 30.07 degrees to the right, and it still points down.
    [Test]
    public void Update_AfterRewind_ElbowKeepsItsOwnSpeed()
    {
      MotionMatcher matcher = Matcher(ArmClip(0.01f, 10, frame => new float2(60f, LeansAtTheEnd(frame, -100f))), 3, 8);

      matcher.Update(0.055f, NoStick, quaternion.identity);
      matcher.Update(0.02f, NoStick, quaternion.identity);

      AssertEqual(new float3(0f, 0f, 0.2f), matcher.Positions[Elbow], "elbow");
      AssertEqual(new float3(0.050107f, -0.173205f, 0.286541f), matcher.Positions[Hand], "hand");
    }

    // The screen leans to the side, the clip leans forward. Around different axes the order of the rotations matters.
    [Test]
    public void Update_ClipRewoundToAnotherLean_PoseStaysOnTheScreen()
    {
      MotionMatcher matcher = Matcher(RotatedClip(0.01f, 10, frame => frame < 7 ? new float3(40f, 0f, 0f) : new float3(0f, 0f, 30f)), 3, 8);

      matcher.Update(AlmostSixFrames, NoStick, quaternion.identity);
      float3[] lastFrame = matcher.Positions.ToArray();
      AssertEqual(new float3(0.173205f, 0.1f, 0f), lastFrame[Right], "right in the last frame");

      matcher.Update(Moment, NoStick, quaternion.identity);

      AssertEqual(lastFrame[Front], matcher.Positions[Front], "front");
      AssertEqual(lastFrame[Right], matcher.Positions[Right], "right");
    }

    // The joints go around the hips, they do not cut the corner, so the bones never get shorter.
    [Test]
    public void Update_AfterRewind_BonesKeepTheirLength()
    {
      MotionMatcher matcher = Matcher(RotatedClip(0.01f, 10, frame => new float3(frame < 7 ? -60f : 60f, 0f, 0f)), 3, 7);

      for (int i = 0; i < 60; i++)
      {
        matcher.Update(0.012f, NoStick, quaternion.identity);
        Assert.AreEqual(0.2f, math.distance(matcher.Positions[Hips], matcher.Positions[Front]), Tolerance, $"update {i}");
      }
    }

    // The actor walks away from the camera in the last frame and to the camera in the others.
    // It is the same pose, so there is nothing to smooth and the character must not spin.
    [Test]
    public void Update_ClipRewoundToAnotherDirection_CharacterDoesNotSpin()
    {
      MotionMatcher matcher = Matcher(RotatedClip(0.01f, 10, frame => new float3(0f, frame < 7 ? 180f : 0f, 0f)), 3, 7);

      matcher.Update(0.045f, NoStick, quaternion.identity);
      for (int i = 0; i < 4; i++)
      {
        matcher.Update(0.01f, NoStick, quaternion.identity);
        AssertEqual(new float3(0f, 0f, 0.2f), matcher.Positions[Front], $"front, update {i}");
      }
    }

    // The clip is rewound for the second time while the first difference has not melted yet.
    // The new one is measured from the screen, not from the clip: the screen says 2.85 m, the clip only 2 m.
    // The hips are already on their way down, and the second rewind must not stop them.
    [Test]
    public void Update_RewoundTwice_PoseStaysOnTheScreen()
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 10, frame => new float4(0f, frame < 5 ? 1f : 2f, 0f, 0f)), 3, 6);

      matcher.Update(0.035f, NoStick, quaternion.identity);
      matcher.Update(0.01f, NoStick, quaternion.identity);
      matcher.Update(AlmostFourFrames, NoStick, quaternion.identity);
      Assert.AreEqual(2.84677f, matcher.Positions[0].y, Tolerance, "2 m of the clip and what is left of 1 m");

      matcher.Update(Moment, NoStick, quaternion.identity);
      Assert.AreEqual(2.84677f, matcher.Positions[0].y, 0.001f, "the clip is at the start for the second time");

      matcher.Update(0.006f, NoStick, quaternion.identity);
      Assert.AreEqual(2.81390f, matcher.Positions[0].y, Tolerance, "the hips still go down at the same speed");
    }

    // The same for a joint: the hips lean 30 degrees in the last frames, and on the screen it is 55.4 degrees.
    [Test]
    public void Update_RewoundTwice_JointGoesOnAtTheSameSpeed()
    {
      MotionMatcher matcher = Matcher(RotatedClip(0.01f, 10, frame => new float3(frame < 5 ? 0f : 30f, 0f, 0f)), 3, 6);

      matcher.Update(0.035f, NoStick, quaternion.identity);
      matcher.Update(0.01f, NoStick, quaternion.identity);
      matcher.Update(AlmostFourFrames, NoStick, quaternion.identity);
      AssertEqual(new float3(0f, -0.164633f, 0.113560f), matcher.Positions[Front], "30 degrees of the clip and what is left of 30");

      matcher.Update(Moment, NoStick, quaternion.identity);
      matcher.Update(0.006f, NoStick, quaternion.identity);
      AssertEqual(new float3(0f, -0.162655f, 0.116376f), matcher.Positions[Front], "it still goes down at the same speed");
    }

    // The same, but now it is the search that rewinds the clip: from the walk at 1 m to the run at 2 m.
    // The useful frames start at 10, so the row of the database and the frame of the file are different numbers.
    [Test]
    public void Update_SearchFindsAnotherPose_GoesToItSmoothly()
    {
      const float deltaTime = 0.012f;
      MotionMatcher matcher = Matcher(Clip(0.1f, 60, LowWalkThenHighRun), 10, 55, 0.2f, 0.4f);
      matcher.Update(deltaTime, new float2(0f, 3f), quaternion.identity);
      float previous = matcher.Positions[0].y;
      Assert.AreEqual(1f, previous, Tolerance, "it starts with the walk");

      for (int i = 0; i < 200; i++)
      {
        matcher.Update(deltaTime, new float2(0f, 3f), quaternion.identity);
        float height = matcher.Positions[0].y;
        Assert.That(math.abs(height - previous), Is.LessThan(0.1f), $"update {i}");
        previous = height;
      }

      Assert.AreEqual(2f, previous, 0.01f, "it ends with the run");
    }

    // The fastest frame is the last useful one, and the stick asks for a little more, so the search finds it.
    // The pose looks one frame ahead, and behind that one the hips are at 9 m.
    // Nothing of that may get to the screen, neither the pose nor the speed on the way to it.
    [Test]
    public void Update_SearchFindsTheLastFrame_DoesNotLookBehindIt()
    {
      const float deltaTime = 0.03f;
      MotionMatcher matcher = Matcher(Clip(0.1f, 40, frame => SpeedIsFrame(frame) + new float4(0f, frame > 31 ? 8f : 0f, 0f, 0f)), 5, 30, 0.2f);
      float fastest = 0f;

      for (int i = 0; i < 20; i++)
      {
        matcher.Update(deltaTime, new float2(0f, 3.3f), quaternion.identity);
        Assert.AreEqual(1f, matcher.Positions[0].y, Tolerance, $"update {i}");
        fastest = math.max(fastest, matcher.DeltaPosition.z / deltaTime);
      }

      Assert.AreEqual(3f, fastest, SpeedTolerance, "the last useful frame has played");
    }

    // Everywhere the hips rise at 1 m/s. The search goes from the walk to the run, and only one frame of the run is useful.
    // It is the last one, but the file goes on, so the speed there is the same 1 m/s and only the height has to be smoothed:
    // the screen is at 1.104 m, the run is at 1 m.
    [Test]
    public void Update_SearchFindsTheLastFrame_ItsSpeedIsNotLost()
    {
      var walk = new MotionClip(Clip(0.01f, 60, frame => new float4(0f, 1f + (frame - 1) * 0.01f, frame * 0.01f, 0f)), 1, 30);
      var run = new MotionClip(Clip(0.01f, 60, frame => new float4(0f, 1f + (frame - 5) * 0.01f, frame * 0.03f, 0f)), 5, 5);
      MotionMatcher matcher = Matcher(new[] { walk, run }, 0.2f);

      matcher.Update(0.052f, new float2(0f, 3f), quaternion.identity);
      matcher.Update(0.052f, new float2(0f, 3f), quaternion.identity);
      Assert.AreEqual(1.104f, matcher.Positions[0].y, Tolerance, "the walk");

      matcher.Update(0.004f, new float2(0f, 3f), quaternion.identity);
      Assert.AreEqual(3f, matcher.DeltaPosition.z / 0.004f, SpeedTolerance, "the run");
      Assert.AreEqual(1.10785f, matcher.Positions[0].y, Tolerance, "the hips go on at the same speed");
    }

    // The hips rise in every frame, and every frame has its own speed, so the search finds the frame that already plays.
    // The search must not cost a frame: while the character moves, the pose never stands still.
    [Test]
    public void Update_SearchFindsTheSameFrame_PoseKeepsMoving()
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 60, frame => SpeedIsFrame(frame) + new float4(0f, 0.01f * frame, 0f, 0f)), 1, 55);
      matcher.Update(0.012f, NoStick, quaternion.identity);
      float previous = matcher.Positions[0].y;

      for (int i = 0; i < 35; i++)
      {
        matcher.Update(0.012f, NoStick, quaternion.identity);
        float height = matcher.Positions[0].y;
        Assert.That(height - previous, Is.GreaterThan(0.009f), $"update {i}");
        previous = height;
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

    // The game asks for a curve: other steps between the points, and at every point the character looks somewhere else.
    // The character looks to the right, so "up the screen" is to its left.
    [Test]
    public void StickTrajectory_EveryPointIsItsOwn()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 10, WalkForward), 1, 5, 0.2f, 0.4f);
      TrajectoryPoint[] curve =
      {
        new TrajectoryPoint { Position = new float2(0.1f, 0.3f), Look = new float2(0f, 1f) },
        new TrajectoryPoint { Position = new float2(0.7f, 0.5f), Look = new float2(1f, 0f) }
      };

      matcher.Update(DeltaTime, curve, Heading(90f));

      AssertEqual(new[] { -0.3f, 0.1f, -1f, 0f, -0.5f, 0.7f, 0f, 1f }, matcher.StickTrajectory);
    }

    // Aiming: the character goes forward and has to look 60 degrees to the right. It turns to the look, not to the way.
    [Test]
    public void DeltaRotation_LookIsNotTheWay_TurnsToTheLook()
    {
      MotionMatcher matcher = Matcher(Clip(0.1f, 10, WalkAndTurn(2f, 0f)), 1, 5, 0.2f);
      TrajectoryPoint[] aiming = { new TrajectoryPoint { Position = new float2(0f, 0.4f), Look = Stick(60f, 1f) } };

      matcher.Update(DeltaTime, aiming, quaternion.identity);

      Assert.AreEqual(15f, Degrees(matcher.DeltaRotation), DegreesTolerance);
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

      // From frame 10 to frame 11 the clip moves 0.21 m in 0.1 s.
      Assert.AreEqual(2.1f, matcher.DeltaPosition.z / 0.04f, SpeedTolerance);
    }

    // The first half of the clip is a walk, 1 m/s, the second half is a run, 3 m/s.
    // Nobody tells the matcher to run, it only gets the speed of the stick.
    // The updates never land exactly between two frames, there the rounding decides which one is played.
    [TestCase(1f, 1f)]
    [TestCase(3f, 3f)]
    public void Update_StickSpeed_ChoosesWalkOrRun(float stickSpeed, float expectedSpeed)
    {
      const float deltaTime = 0.03f;
      MotionMatcher matcher = Matcher(Clip(0.1f, 60, WalkThenRun), 1, 55, 0.2f, 0.4f);

      for (int i = 0; i < 20; i++)
        matcher.Update(deltaTime, new float2(0f, stickSpeed), quaternion.identity);

      Assert.AreEqual(expectedSpeed, matcher.DeltaPosition.z / deltaTime, SpeedTolerance);
    }

    // ---------- Several clips ----------

    // The walk is 1 m/s with the hips at 1 m, the run is 3 m/s with the hips at 2 m. They are different files:
    // other useful frames, another frame time. The stick asks to run and then to walk again.
    // Frames out of the useful ones are at 9 m, on the screen they must never be seen.
    [Test]
    public void Update_WalkAndRunInDifferentFiles_SwitchesThereAndBack()
    {
      MotionMatcher matcher = Matcher(new[] { WalkFile(), RunFile() }, 0.2f, 0.4f);
      float previous = 1f;

      foreach (float speed in new[] { 1f, 3f, 1f })
      {
        for (int i = 0; i < 100; i++)
        {
          matcher.Update(0.012f, new float2(0f, speed), quaternion.identity);
          float height = matcher.Positions[0].y;
          Assert.That(math.abs(height - previous), Is.LessThan(0.1f), $"stick {speed}, update {i}");
          Assert.That(height, Is.InRange(0.99f, 2.01f), $"stick {speed}, update {i}");
          previous = height;
        }

        Assert.AreEqual(speed, matcher.DeltaPosition.z / 0.012f, SpeedTolerance, $"stick {speed}");
        Assert.AreEqual(speed < 2f ? 1f : 2f, previous, 0.01f, $"height, stick {speed}");
      }
    }

    // Frame 12 of the walk plays, and the search finds a frame of the run with almost the same number.
    // The numbers are close, but it is another clip, so it is not "already playing".
    [Test]
    public void Update_CloseFrameNumberInAnotherClip_IsStillAnotherClip()
    {
      var walk = new MotionClip(Clip(0.1f, 40, WalkForward), 11, 35);
      var run = new MotionClip(Clip(0.1f, 40, frame => 3f * WalkForward(frame)), 11, 13);
      MotionMatcher matcher = Matcher(new[] { walk, run }, 0.2f);

      for (int i = 0; i < 5; i++)
        matcher.Update(0.03f, new float2(0f, 3f), quaternion.identity);

      Assert.AreEqual(3f, matcher.DeltaPosition.z / 0.03f, SpeedTolerance);
    }

    // ---------- Allowed sets ----------

    // The stick asks for 5 m/s. There are clips with 1, 3 and 5 m/s in sets 0, 1 and 2, and only some of the sets are allowed.
    // The clips are in another order than their sets.
    [TestCase(new[] { 0 }, 1f)]
    [TestCase(new[] { 0, 1 }, 3f)]
    [TestCase(new[] { 2, 0 }, 5f)]
    [TestCase(new[] { 0, 1, 2 }, 5f)]
    public void AllowSets_SearchTakesTheBestOfTheAllowed(int[] sets, float expectedSpeed)
    {
      MotionMatcher matcher = WalkRunSprint();
      matcher.AllowSets(sets);

      PlayAt(matcher, 1f);
      Assert.AreEqual(1f, matcher.DeltaPosition.z / DeltaTime, SpeedTolerance, "it starts with the walk");

      PlayAt(matcher, 5f);
      Assert.AreEqual(expectedSpeed, matcher.DeltaPosition.z / DeltaTime, SpeedTolerance);
    }

    [Test]
    public void AllowSets_NobodyCalledIt_EverythingIsAllowed()
    {
      MotionMatcher matcher = WalkRunSprint();

      PlayAt(matcher, 5f);

      Assert.AreEqual(5f, matcher.DeltaPosition.z / DeltaTime, SpeedTolerance);
    }

    // Shift is pressed and released: the new list replaces the old one, it is not added to it.
    [Test]
    public void AllowSets_CalledAgain_ReplacesTheList()
    {
      MotionMatcher matcher = WalkRunSprint();

      matcher.AllowSets(new[] { 0, 2 });
      PlayAt(matcher, 5f);
      Assert.AreEqual(5f, matcher.DeltaPosition.z / DeltaTime, SpeedTolerance, "sprint");

      matcher.AllowSets(new[] { 0 });
      PlayAt(matcher, 1f);
      PlayAt(matcher, 5f);
      Assert.AreEqual(1f, matcher.DeltaPosition.z / DeltaTime, SpeedTolerance, "sprint is not allowed any more");
    }

    // ---------- What played recently ----------

    // Every frame has its own speed and the stick always asks for the same one, so the best frame is always the same.
    // Without memory the clip would play the same moment again and again.
    // A frame may play again only when it and the 0.2 s after it have not been on the screen for half a second.
    [TestCase(60f)]
    [TestCase(90f)]
    [TestCase(120f)]
    public void Update_StickAsksForTheSameAllTheTime_ClipDoesNotGetStuck(float stickSpeed)
    {
      const float frameTime = 0.01f;
      const float deltaTime = 0.007f;
      const int neighbours = 20;
      MotionMatcher matcher = Matcher(Clip(frameTime, 300, SpeedIsFrame), 5, 250, 0.2f);
      var playedAt = new float[300];
      Array.Fill(playedAt, float.MinValue);
      int previous = 5;
      int rewinds = 0;

      for (int i = 0; i < 1000; i++)
      {
        matcher.Update(deltaTime, new float2(0f, stickSpeed), quaternion.identity);
        int frame = (int)math.round(matcher.DeltaPosition.z / deltaTime);
        float now = i * deltaTime;

        if (frame < previous || frame > previous + 1)
        {
          rewinds++;
          for (int near = frame; near < frame + neighbours; near++)
            Assert.That(now - playedAt[near], Is.GreaterThan(0.48f), $"update {i}: from {previous} to {frame}, but {near} has just played");
        }

        playedAt[frame] = now;
        previous = frame;
      }

      Assert.That(rewinds, Is.GreaterThan(5), "the search does rewind the clip");
    }

    // ---------- Real files ----------

    // Two seconds of running, and then the stick is moved. The speed is measured when the character is used to it.
    [TestCase(0f, 0f, 0.1f)]
    [TestCase(0.7f, 0.6f, 1.1f)]
    [TestCase(2f, 1.6f, 2.2f)]
    public void Update_NeutralClips_StickChoosesIdleWalkOrRun(float stickSpeed, float slowest, float fastest)
    {
      MotionMatcher matcher = NeutralMatcher(NeutralClips());
      quaternion heading = quaternion.identity;
      float walked = 0f;

      for (int i = 0; i < 360; i++)
      {
        matcher.Update(1f / 60f, new float2(0f, i < 120 ? 2f : stickSpeed), heading);
        heading = math.mul(heading, matcher.DeltaRotation);
        if (i >= 240)
          walked += math.length(matcher.DeltaPosition);
      }

      Assert.That(walked / 2f, Is.InRange(slowest, fastest), "m/s");
    }

    // The stick goes around at a constant speed, so for the character the wish is always the same: keep turning like this.
    // The legs must go on. In 0.4 s the joints always move away from where they were by more than 3 cm on average.
    [Test]
    public void Update_NeutralClips_StickGoesAround_PoseDoesNotHang()
    {
      const int window = 24;
      MotionMatcher matcher = NeutralMatcher(NeutralClips());
      quaternion heading = quaternion.identity;
      var poses = new List<float3[]>();

      for (int i = 0; i < 720; i++)
      {
        float2 stick = math.mul(Heading(i * 3f), new float3(0f, 0f, 0.6f)).xz;
        matcher.Update(1f / 60f, stick, heading);
        heading = math.mul(heading, matcher.DeltaRotation);
        poses.Add(matcher.Positions.ToArray());

        if (i < window)
          continue;

        float farthest = 0f;
        for (int back = 1; back <= window; back++)
          farthest = math.max(farthest, AverageDistance(poses[i - back], poses[i]));
        Assert.That(farthest, Is.GreaterThan(0.03f), $"update {i}");
      }
    }

    // Ten seconds in the game. The stick is held in the axes of the screen, so the character turns to it
    // and then walks straight, it does not spin.
    [TestCase(0f, 0.7f, 0f)]
    [TestCase(0.7f, 0f, 90f)]
    [TestCase(0f, -0.7f, 180f)]
    public void Update_NeutralWalk_CharacterFollowsTheStick(float stickRight, float stickForward, float expectedDegrees)
    {
      MotionMatcher matcher = NeutralMatcher(new MotionClip(NeutralWalkClip(), NeutralFirstFrame, NeutralLastFrame));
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

    // The stick is thrown from side to side. The clips behind the pose are up to 10 cm apart,
    // but on the screen the joints move less than 3 cm on average in one update,
    // and their speed changes by less than 0.5 m/s, so they do not jerk either.
    [Test]
    public void Update_NeutralWalk_SharpStick_PoseDoesNotSnap()
    {
      MotionMatcher matcher = NeutralMatcher(new MotionClip(NeutralWalkClip(), NeutralFirstFrame, NeutralLastFrame));
      float3[] beforePrevious = null;
      float3[] previous = null;
      quaternion heading = quaternion.identity;

      foreach (float degrees in new[] { 0f, 90f, 180f, 270f, 0f, 45f, 0f, 180f, 90f, 0f })
      {
        float2 stick = math.mul(Heading(degrees), new float3(0f, 0f, 0.7f)).xz;
        for (int i = 0; i < 240; i++)
        {
          matcher.Update(1f / 60f, stick, heading);
          heading = math.mul(heading, matcher.DeltaRotation);

          float3[] pose = matcher.Positions.ToArray();
          if (previous != null)
            Assert.That(AverageDistance(previous, pose), Is.LessThan(0.03f), $"stick {degrees}, update {i}");
          if (beforePrevious != null)
            Assert.That(AverageSpeedChange(beforePrevious, previous, pose, 1f / 60f), Is.LessThan(0.5f), $"speed, stick {degrees}, update {i}");
          beforePrevious = previous;
          previous = pose;
        }
      }
    }

    // ---------- Helpers ----------

    // Useful frames are 3..8. The screen shows the last one, and the clip is already rewound to the start for the next update.
    private static MotionMatcher AtTheLastFrame(Func<int, float4> hips)
    {
      MotionMatcher matcher = Matcher(Clip(0.01f, 10, hips), 3, 8);
      matcher.Update(0.055f, NoStick, quaternion.identity);
      return matcher;
    }

    // The clip starts at 1 m and ends at 2 m, and at both ends the hips stand still.
    // Frames 0..2 are not useful and must not be seen.
    private static float4 LastFramesAreHigher(int frame) => new float4(0f, frame < 3 ? 5f : frame < 7 ? 1f : 2f, 0f, 0f);

    // Frame 3 is at 1 m. In the middle of the last useful frame, between 8 and 9, the hips pass 2 m, and there it is 1 m/s.
    private static Func<int, float4> RisesAtTheEnd(float startSpeed) => frame =>
      new float4(0f, frame < 7 ? 1f + (frame - 3) * 0.01f * startSpeed : 2f + (frame - 8.5f) * 0.01f, 0f, 0f);

    // The same in degrees: 0 in frame 3, 30 between frames 8 and 9, and there it is 100 degrees per second.
    private static float LeansAtTheEnd(int frame, float startSpeed) =>
      frame < 7 ? (frame - 3) * 0.01f * startSpeed : 30f + (frame - 8.5f);

    // Three files with 1, 5 and 3 m/s. One frame is 0.1 s.
    private static MotionMatcher WalkRunSprint() => Matcher(new[]
    {
      new MotionClip(Clip(0.1f, 60, WalkAndTurn(1f, 0f)), 1, 50, 0),
      new MotionClip(Clip(0.1f, 60, WalkAndTurn(5f, 0f)), 1, 50, 2),
      new MotionClip(Clip(0.1f, 60, WalkAndTurn(3f, 0f)), 1, 50, 1)
    }, 0.2f, 0.4f);

    // One second with the stick forward.
    private static void PlayAt(MotionMatcher matcher, float stickSpeed)
    {
      for (int i = 0; i < 20; i++)
        matcher.Update(DeltaTime, new float2(0f, stickSpeed), quaternion.identity);
    }

    // The hips go straight and turn at the same time, one frame is 0.1 s.
    private static Func<int, float4> WalkAndTurn(float speed, float degreesPerFrame) => frame =>
      new float4(0f, 1f, frame * 0.1f * speed, frame * degreesPerFrame);

    private static float2 Stick(float degrees, float speed) => math.mul(Heading(degrees), new float3(0f, 0f, speed)).xz;

    private static float4 WalkForward(int frame) => new float4(0f, 1f, frame * 0.1f, 0f);

    private static float4 HeightIsFrame(int frame) => new float4(0f, frame, 0f, 0f);

    // The step to a frame is as many centimeters as its number. With 0.01 s per frame it is as many m/s.
    private static float4 SpeedIsFrame(int frame) => new float4(0f, 1f, 0.01f * frame * (frame + 1) / 2f, 0f);

    private static float4 WalkThenRun(int frame) =>
      new float4(0f, 1f, frame < 30 ? frame * 0.1f : 3f + (frame - 30) * 0.3f, 0f);

    // Useful frames are 5..120. The pose looks one frame ahead, so frame 121 is still good.
    private static MotionClip WalkFile() =>
      new MotionClip(Clip(0.1f, 130, frame => new float4(0f, frame < 5 || frame > 121 ? 9f : 1f, frame * 0.1f, 0f)), 5, 120);

    // Useful frames are 20..100, so with the borders of the walk the clip would leave them on both sides.
    // One frame is two times shorter than in the walk.
    private static MotionClip RunFile() =>
      new MotionClip(Clip(0.05f, 130, frame => new float4(0f, frame < 20 || frame > 101 ? 9f : 2f, frame * 0.15f, 0f)), 20, 100);

    // The clip itself has no jumps: the hips rise 10 cm per frame before the run.
    private static float4 LowWalkThenHighRun(int frame) =>
      WalkThenRun(frame) + new float4(0f, math.saturate((frame - 19) * 0.1f), 0f, 0f);

    // Two joints: the hips and a bone 0.2 m in front of them, like the needle of a compass.
    // For every frame the function returns x, y, z of the hips and their turn to the right in degrees.
    private static SkeletonClip Clip(float frameTime, int frameCount, Func<int, float4> hips) => PosedClip(
      new[] { "Hips", "Needle" },
      new[] { -1, 0 },
      new[] { float3.zero, new float3(0f, 0f, 0.2f) },
      frameTime, frameCount,
      frame => hips(frame).xyz,
      (frame, joint) => joint == "Hips" ? Heading(hips(frame).w) : quaternion.identity);

    // The same two joints at zero. For every frame the functions return where the actor faces in the room
    // and how much further the hips are turned, in degrees.
    private static SkeletonClip FacingClip(Func<int, float> facing, Func<int, float> hips) => PosedClip(
      new[] { "Hips", "Needle" },
      new[] { -1, 0 },
      new[] { float3.zero, new float3(0f, 0f, 0.2f) },
      0.1f, 6,
      frame => float3.zero,
      (frame, joint) => joint == "Hips" ? Heading(facing(frame) + hips(frame)) : quaternion.identity,
      frame => Heading(facing(frame)));

    // Three joints: the hips at zero, a bone 0.2 m in front of them and a bone 0.2 m to the right.
    // For every frame the function returns the rotation of the hips in degrees:
    // x is the lean forward, y is the direction in the room, z lifts the right side.
    private static SkeletonClip RotatedClip(float frameTime, int frameCount, Func<int, float3> hipsDegrees) => PosedClip(
      new[] { "Hips", "Front", "Right" },
      new[] { -1, 0, 0 },
      new[] { float3.zero, new float3(0f, 0f, 0.2f), new float3(0.2f, 0f, 0f) },
      frameTime, frameCount,
      frame => float3.zero,
      (frame, joint) => joint == "Hips" ? Rotation(hipsDegrees(frame)) : quaternion.identity);

    // An arm: the hips stand still, the elbow is 0.2 m in front of them, and the hand is 0.2 m further.
    // For every frame the function returns how much the elbow bends down and how much it turns to the right, in degrees.
    private static SkeletonClip ArmClip(float frameTime, int frameCount, Func<int, float2> elbowDegrees) => PosedClip(
      new[] { "Hips", "Elbow", "Hand" },
      new[] { -1, 0, 1 },
      new[] { float3.zero, new float3(0f, 0f, 0.2f), new float3(0f, 0f, 0.2f) },
      frameTime, frameCount,
      frame => float3.zero,
      (frame, joint) => joint == "Elbow" ? Rotation(new float3(elbowDegrees(frame), 0f)) : quaternion.identity);

    private static MotionMatcher Matcher(SkeletonClip clip, int firstFrame, int lastFrame, params float[] trajectoryTimes) =>
      Matcher(new[] { new MotionClip(clip, firstFrame, lastFrame) }, trajectoryTimes);

    private static MotionMatcher Matcher(MotionClip[] clips, params float[] trajectoryTimes) =>
      GameMatcher(clips, trajectoryTimes);

    private static MotionMatcher NeutralMatcher(params MotionClip[] clips) =>
      GameMatcher(clips, new[] { 0.2f, 0.4f, 0.6f }, "LeftAnkle", "RightAnkle");

    private static quaternion Heading(float degrees) => quaternion.RotateY(math.radians(degrees));

    private static float Degrees(quaternion rotation)
    {
      float3 forward = math.mul(rotation, new float3(0f, 0f, 1f));
      return math.degrees(math.atan2(forward.x, forward.z));
    }

    private static float AverageDistance(float3[] a, ReadOnlySpan<float3> b)
    {
      float sum = 0f;
      for (int i = 0; i < a.Length; i++)
        sum += math.distance(a[i], b[i]);
      return sum / a.Length;
    }

    private static float AverageSpeedChange(float3[] a, float3[] b, float3[] c, float deltaTime)
    {
      float sum = 0f;
      for (int i = 0; i < a.Length; i++)
        sum += math.distance((b[i] - a[i]) / deltaTime, (c[i] - b[i]) / deltaTime);
      return sum / a.Length;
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
