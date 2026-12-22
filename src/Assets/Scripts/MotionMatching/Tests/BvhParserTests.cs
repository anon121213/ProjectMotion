using System;
using System.Globalization;
using System.IO;
using MotionMatching.Bvh;
using NUnit.Framework;
using Unity.Mathematics;

namespace MotionMatching.Tests
{
  public class BvhParserTests
  {
    private const float Tolerance = 1e-5f;
    private const string FilePath = "../Data/100STYLE/Neutral/Neutral_FW.bvh";
    
    private const string TwoBranchSkeleton = BvhTestData.TwoBranchSkeleton;

    private static BvhData Parse(string text = null) => 
      BvhParser.ParseBvh(text ?? TwoBranchSkeleton);

    // ---------- HIERARCHY ----------

    [Test]
    public void Parse_TwoBranchSkeleton_FillsParents()
    {
      CollectionAssert.AreEqual(new[] { -1, 0, 1, 2, 0, 4, 5 }, Parse().Parents);
    }

    [Test]
    public void Parse_TwoBranchSkeleton_FillsNames()
    {
      var expected = new[] { "Hips", "Spine", "Head", "Head_End", "LeftUpLeg", "LeftLeg", "LeftLeg_End" };
      CollectionAssert.AreEqual(expected, Parse().Names);
    }

    [Test]
    public void Parse_TwoBranchSkeleton_FillsOffsets()
    {
      BvhData data = Parse();
      Assert.AreEqual(7, data.Offsets.Length);
      AssertFloat3(new float3(0f, 12.953391f, -0.028419f), data.Offsets[1]); // Spine
      AssertFloat3(new float3(0f, 17.121337f, 0.039303f), data.Offsets[3]);  // Head_End
      AssertFloat3(new float3(9f, -2f, 0f), data.Offsets[4]);               // LeftUpLeg
    }

    [Test]
    public void Parse_TwoBranchSkeleton_FillsChannelCount()
    {
      CollectionAssert.AreEqual(new[] { 6, 3, 3, 0, 3, 3, 0 }, Parse().ChannelCount);
    }

    [Test]
    public void Parse_TwoBranchSkeleton_FillsChannelStart()
    {
      CollectionAssert.AreEqual(new[] { 0, 6, 9, 12, 12, 15, 18 }, Parse().ChannelStart);
    }

    [Test]
    public void Parse_TwoBranchSkeleton_KeepsChannelOrderFromFile()
    {
      var expected = new[]
      {
        BvhChannel.XPosition, BvhChannel.YPosition, BvhChannel.ZPosition,
        BvhChannel.YRotation, BvhChannel.XRotation, BvhChannel.ZRotation, // Hips
        BvhChannel.YRotation, BvhChannel.XRotation, BvhChannel.ZRotation, // Spine
        BvhChannel.YRotation, BvhChannel.XRotation, BvhChannel.ZRotation, // Head
        BvhChannel.YRotation, BvhChannel.XRotation, BvhChannel.ZRotation, // LeftUpLeg
        BvhChannel.YRotation, BvhChannel.XRotation, BvhChannel.ZRotation, // LeftLeg
      };
      CollectionAssert.AreEqual(expected, Parse().ChannelTypes);
    }

    [Test]
    public void Parse_CalledTwice_ReturnsSameParents()
    {
      BvhData first = Parse();
      BvhData second = Parse();
      CollectionAssert.AreEqual(first.Parents, second.Parents);
    }

    [Test]
    public void Parse_CommaDecimalCulture_StillReadsDotDecimals()
    {
      CultureInfo previous = CultureInfo.CurrentCulture;
      try
      {
        CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
        BvhData data = Parse();
        AssertFloat3(new float3(0f, 12.953391f, -0.028419f), data.Offsets[1]);
        Assert.AreEqual(0.016667f, data.FrameTime, Tolerance);
      }
      finally
      {
        CultureInfo.CurrentCulture = previous;
      }
    }

    // ---------- MOTION header ----------

    [Test]
    public void Parse_TwoBranchSkeleton_ReadsFrameCountAndTime()
    {
      BvhData data = Parse();
      Assert.AreEqual(2, data.FrameCount);
      Assert.AreEqual(0.016667f, data.FrameTime, Tolerance);
    }

    // ---------- MOTION data: red until MOTION parsing is implemented ----------

    [Test]
    public void Parse_TwoBranchSkeleton_MotionHasFramesTimesChannels()
    {
      Assert.AreEqual(2 * 18, Parse().Motion.Length);
    }

    [Test]
    public void Parse_TwoBranchSkeleton_MotionValueByFrameJointChannel()
    {
      BvhData data = Parse();
      const int channelsPerFrame = 18;

      // Frame 0, Hips (joint 0), channel 1 = Yposition = 90
      Assert.AreEqual(90f, data.Motion[0 * channelsPerFrame + data.ChannelStart[0] + 1], Tolerance);
      // Frame 1, LeftLeg (joint 5), channel 1 = 12
      Assert.AreEqual(12f, data.Motion[1 * channelsPerFrame + data.ChannelStart[5] + 1], Tolerance);
    }

    [Test]
    public void Parse_ShortFrameRow_Throws()
    {
      string broken = TwoBranchSkeleton.Replace("11 12 13", "11 12");
      Assert.Throws<FormatException>(() => BvhParser.ParseBvh(broken));
    }
    
    [Test]
    public void Parse_LongFrameRow_Throws()
    {
      string broken = TwoBranchSkeleton.Replace("11 12 13", "11 12 13 14");
      Assert.Throws<FormatException>(() => BvhParser.ParseBvh(broken));
    }
    
    [Test]
    public void Parse_LessFrames_Throws()
    {
      string broken = TwoBranchSkeleton.Replace("Frames: 2", "Frames: 1");
      Assert.Throws<FormatException>(() => BvhParser.ParseBvh(broken));
    }
    
    [Test]
    public void Parse_MoreFrames_Throws()
    {
      string broken = TwoBranchSkeleton.Replace("Frames: 2", "Frames: 3");
      Assert.Throws<FormatException>(() => BvhParser.ParseBvh(broken));
    }

    [Test]
    public void Parse_NeutralWalk_ReadsWholeFile()
    {
      Assume.That(File.Exists(FilePath), $"Dataset not found: {FilePath}");

      BvhData data = Parse(File.ReadAllText(FilePath));

      Assert.AreEqual(28, data.Names.Length);
      Assert.AreEqual(72, data.ChannelTypes.Length);
      Assert.AreEqual(7896, data.FrameCount);
      Assert.AreEqual(7896 * 72, data.Motion.Length);

      // Hips position in the first and the last frame, copied from the file.
      int last = (data.FrameCount - 1) * 72;
      AssertFloat3(new float3(5.216768f, 98.648898f, 73.927451f),
        new float3(data.Motion[0], data.Motion[1], data.Motion[2]));
      AssertFloat3(new float3(-41.137954f, 98.486380f, 94.807167f),
        new float3(data.Motion[last], data.Motion[last + 1], data.Motion[last + 2]));
    }

    private static void AssertFloat3(float3 expected, float3 actual)
    {
      Assert.AreEqual(expected.x, actual.x, Tolerance, "x");
      Assert.AreEqual(expected.y, actual.y, Tolerance, "y");
      Assert.AreEqual(expected.z, actual.z, Tolerance, "z");
    }
  }
}