using System;
using MotionMatching.Bvh;
using MotionMatching.Features;
using NUnit.Framework;

namespace MotionMatching.Tests
{
  public class MotionClipsTests
  {
    // ---------- One clip ----------

    // Both the first and the last frame are useful, so frames 5, 6, 7 are three rows.
    [TestCase(5, 7, 3)]
    [TestCase(4, 4, 1)]
    [TestCase(0, 9, 10)]
    [TestCase(327, 7445, 7119)]
    public void RowCount_CountsBothEnds(int firstFrame, int lastFrame, int expected)
    {
      Assert.AreEqual(expected, Clip(firstFrame, lastFrame).RowCount);
    }

    // ---------- Several clips ----------

    [Test]
    public void RowCount_SeveralClips_IsTheirSum()
    {
      Assert.AreEqual(10990, WalkThenRun().RowCount, "7119 + 3871");
      Assert.AreEqual(8, new MotionClips(ThreeClips()).RowCount, "3 + 1 + 4");
    }

    // ---------- Row of the database to frame of the file ----------

    // The walk takes rows 0..7118, the run takes rows 7119..10989.
    [TestCase(0, 0, 327)]
    [TestCase(1000, 0, 1327)]
    [TestCase(7118, 0, 7445)]
    [TestCase(7119, 1, 357)]
    [TestCase(8000, 1, 1238)]
    [TestCase(10989, 1, 4227)]
    public void GetClipData_WalkThenRun_FindsClipAndFrame(int row, int expectedClip, int expectedFrame)
    {
      ClipData found = WalkThenRun().GetClipData(row);

      Assert.AreEqual(expectedClip, found.Clip, "clip");
      Assert.AreEqual(expectedFrame, found.Frame, "frame");
    }

    // Every row of three clips in a row. The clip in the middle has only one frame.
    [Test]
    public void GetClipData_ThreeClips_EveryRowHasItsOwnFrame()
    {
      MotionClip[] clips = ThreeClips();
      var motionClips = new MotionClips(clips);

      int row = 0;
      for (int clip = 0; clip < clips.Length; clip++)
      {
        for (int frame = clips[clip].FirstFrame; frame <= clips[clip].LastFrame; frame++)
        {
          ClipData found = motionClips.GetClipData(row);
          Assert.AreEqual(clip, found.Clip, $"clip, row {row}");
          Assert.AreEqual(frame, found.Frame, $"frame, row {row}");
          row++;
        }
      }

      Assert.AreEqual(8, row, "3 + 1 + 4 rows");
    }

    // The exception must name the row that was asked for, not what is left of it after the search.
    [TestCase(-1)]
    [TestCase(10990)]
    [TestCase(20000)]
    public void GetClipData_RowOutsideTheDatabase_Throws(int row)
    {
      var exception = Assert.Throws<ArgumentOutOfRangeException>(() => WalkThenRun().GetClipData(row));

      Assert.AreEqual(row, exception.ActualValue);
    }

    // ---------- Frame of the file to row of the database ----------

    // The same pairs as above, but in the other direction.
    [TestCase(0, 327, 0)]
    [TestCase(0, 1327, 1000)]
    [TestCase(0, 7445, 7118)]
    [TestCase(1, 357, 7119)]
    [TestCase(1, 1238, 8000)]
    [TestCase(1, 4227, 10989)]
    public void GetRow_WalkThenRun_CountsTheClipsBefore(int clip, int frame, int expectedRow)
    {
      Assert.AreEqual(expectedRow, WalkThenRun().GetRow(clip, frame));
    }

    [Test]
    public void GetRow_ThreeClips_IsTheReverseOfGetClipData()
    {
      var clips = new MotionClips(ThreeClips());

      for (int row = 0; row < clips.RowCount; row++)
      {
        ClipData found = clips.GetClipData(row);
        Assert.AreEqual(row, clips.GetRow(found.Clip, found.Frame), $"clip {found.Clip}, frame {found.Frame}");
      }
    }

    // ---------- Helpers ----------

    // Useful frames of Neutral_FW and Neutral_FR from Frame_Cuts.csv.
    private static MotionClips WalkThenRun() => new MotionClips(new[] { Clip(327, 7445), Clip(357, 4227) });

    private static MotionClip[] ThreeClips() => new[] { Clip(5, 7), Clip(1, 1), Clip(10, 13) };

    // Only the frame numbers matter here, so the clip has no motion.
    private static MotionClip Clip(int firstFrame, int lastFrame) => new MotionClip(default(BvhData), firstFrame, lastFrame);
  }
}
