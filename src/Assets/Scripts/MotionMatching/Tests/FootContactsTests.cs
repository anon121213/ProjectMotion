using System;
using MotionMatching.Animation;
using MotionMatching.Features;
using NUnit.Framework;
using Unity.Mathematics;
using static MotionMatching.Tests.FeatureTestData;

namespace MotionMatching.Tests
{
  // The toes stand when they are slower than 0.5 m/s and not higher than 4 cm above their lowest place in the clip.
  public class FootContactsTests
  {
    private const float FrameTime = 0.1f;

    // ---------- Speed ----------

    [TestCase(0f, 0f, true)]
    [TestCase(0.4f, 0f, true)]
    [TestCase(0.6f, 0f, false)]
    [TestCase(-0.6f, 0f, false)]
    [TestCase(0f, 0.4f, true)]
    [TestCase(0f, 0.6f, false)]
    [TestCase(0.4f, 0.4f, false)]
    public void Detect_SpeedOnTheFloor(float x, float z, bool expected)
    {
      bool[] contacts = Detect(FrameTime, 5, frame => new float3(x, 0f, z) * frame * FrameTime);

      Assert.AreEqual(new[] { expected, expected, expected, expected, expected }, contacts);
    }

    // The same two centimeters are 0.2 m/s in a slow clip and 2 m/s in a fast one.
    [TestCase(0.1f, true)]
    [TestCase(0.01f, false)]
    public void Detect_SpeedIsPerSecondAndNotPerFrame(float frameTime, bool expected)
    {
      bool[] contacts = Detect(frameTime, 3, frame => Step(0.02f * frame));

      Assert.AreEqual(new[] { expected, expected, expected }, contacts);
    }

    // The toes jump between frames 2 and 3, so only frame 3 is fast.
    [Test]
    public void Detect_SpeedIsMeasuredFromThePreviousFrame()
    {
      bool[] contacts = Detect(FrameTime, 6, frame => Step(frame < 3 ? 0f : 1f));

      Assert.AreEqual(new[] { true, true, true, false, true, true }, contacts);
    }

    // The toes go up and down by 3 cm in a hundredth of a second. It is 3 m/s, but not along the floor.
    [Test]
    public void Detect_SpeedUpAndDownDoesNotCount()
    {
      bool[] contacts = Detect(0.01f, 4, frame => Height(frame % 2 * 0.03f));

      Assert.AreEqual(new[] { true, true, true, true }, contacts);
    }

    // ---------- Height ----------

    // The bone is inside the shoe, so it is never at zero, even when the foot is on the floor.
    [TestCase(0f)]
    [TestCase(0.05f)]
    [TestCase(0.3f)]
    [TestCase(-0.1f)]
    public void Detect_HeightIsMeasuredFromTheLowestPlace(float floor)
    {
      float[] heights = { floor + 0.03f, floor + 0.05f, floor, floor + 0.05f, floor + 0.03f };

      Assert.AreEqual(new[] { true, false, true, false, true }, Detect(FrameTime, 5, frame => Height(heights[frame])));
    }

    // The lowest place is known only after the whole clip: it can be in the first frame as well as in the last one.
    [TestCase(0)]
    [TestCase(2)]
    [TestCase(4)]
    public void Detect_LowestPlaceIsInAnyFrame(int lowestFrame)
    {
      bool[] contacts = Detect(FrameTime, 5, frame => Height(frame == lowestFrame ? 0.1f : 0.2f));

      for (int frame = 0; frame < contacts.Length; frame++)
        Assert.AreEqual(frame == lowestFrame, contacts[frame], $"frame {frame}");
    }

    // ---------- Frame 0 ----------

    // There is nothing before frame 0, so it has the speed of frame 1.
    [TestCase(0.4f, true)]
    [TestCase(0.6f, false)]
    public void Detect_FirstFrameHasTheSpeedOfTheNextOne(float speed, bool expected)
    {
      bool[] contacts = Detect(FrameTime, 4, frame => Step(frame == 0 ? 0f : speed * FrameTime));

      Assert.AreEqual(new[] { expected, expected, true, true }, contacts);
    }

    // Only the speed is taken from frame 1. The height is its own.
    [Test]
    public void Detect_FirstFrameHasItsOwnHeight()
    {
      bool[] contacts = Detect(FrameTime, 3, frame => Height(frame == 0 ? 0.2f : 0f));

      Assert.AreEqual(new[] { false, true, true }, contacts);
    }

    // ---------- Which joint ----------

    // The leg swings and the hips do not move. The toes move only because of the rotation of their parent.
    [Test]
    public void Detect_LooksAtTheGivenJoint()
    {
      SkeletonClip clip = PosedClip(new[] { "Hips", "Leg", "Toes" }, new[] { -1, 0, 1 },
        new[] { float3.zero, float3.zero, Step(1f) }, FrameTime, 4, frame => float3.zero,
        (frame, joint) => joint == "Leg" ? Rotation(new float3(0f, 30f * frame, 0f)) : quaternion.identity);

      Assert.AreEqual(new[] { true, true, true, true }, FootContacts.Detect(clip, 0), "hips");
      Assert.AreEqual(new[] { false, false, false, false }, FootContacts.Detect(clip, 2), "toes");
    }

    // ---------- Real files ----------

    // A walking man always has a foot on the floor, and every foot stands a bit longer than it flies.
    [Test]
    public void Detect_NeutralWalk_OneFootIsAlwaysOnTheFloor()
    {
      MotionClip walk = NeutralClips()[0];
      bool[] left = Contacts(walk, "LeftToe");
      bool[] right = Contacts(walk, "RightToe");
      int leftStands = 0, rightStands = 0, bothStand = 0;

      for (int frame = walk.FirstFrame; frame <= walk.LastFrame; frame++)
      {
        if (!left[frame] && !right[frame])
          Assert.Fail($"both feet are in the air in frame {frame}");
        if (left[frame]) leftStands++;
        if (right[frame]) rightStands++;
        if (left[frame] && right[frame]) bothStand++;
      }

      Assert.AreEqual(0.6f, leftStands / (float)walk.RowCount, 0.05f, "left");
      Assert.AreEqual(0.6f, rightStands / (float)walk.RowCount, 0.05f, "right");
      Assert.Less(bothStand / (float)walk.RowCount, 0.25f, "both");
    }

    [Test]
    public void Detect_NeutralIdle_BothFeetStand()
    {
      MotionClip idle = NeutralClips()[2];
      bool[] left = Contacts(idle, "LeftToe");
      bool[] right = Contacts(idle, "RightToe");

      for (int frame = idle.FirstFrame; frame <= idle.LastFrame; frame++)
        Assert.IsTrue(left[frame] && right[frame], $"frame {frame}");
    }

    // ---------- Helpers ----------

    // The hips are the only joint that can be put anywhere, so here they are the toes.
    private static bool[] Detect(float frameTime, int frameCount, Func<int, float3> toes) =>
      FootContacts.Detect(PosedClip(new[] { "Hips" }, new[] { -1 }, new float3[1], frameTime, frameCount,
        toes, (frame, joint) => quaternion.identity), 0);

    private static bool[] Contacts(MotionClip clip, string toes) =>
      FootContacts.Detect(clip.Data, Array.IndexOf(clip.Data.Names, toes));

    private static float3 Height(float y) => new float3(0f, y, 0f);
  }
}
