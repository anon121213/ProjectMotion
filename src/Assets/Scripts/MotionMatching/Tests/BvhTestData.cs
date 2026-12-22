namespace MotionMatching.Tests
{
  internal static class BvhTestData
  {
    // 7 joints: Hips, Spine, Head, Head_End, LeftUpLeg, LeftLeg, LeftLeg_End.
    // 18 channels per frame: Hips 6, Spine/Head/LeftUpLeg/LeftLeg 3 each, End Sites 0.
    public const string TwoBranchSkeleton = @"HIERARCHY
ROOT Hips
{
  OFFSET 0.000000 0.000000 0.000000
  CHANNELS 6 Xposition Yposition Zposition Yrotation Xrotation Zrotation
  JOINT Spine
  {
    OFFSET 0.000000 12.953391 -0.028419
    CHANNELS 3 Yrotation Xrotation Zrotation
    JOINT Head
    {
      OFFSET 0.000000 10.280254 0.051622
      CHANNELS 3 Yrotation Xrotation Zrotation
      End Site
      {
        OFFSET 0.000000 17.121337 0.039303
      }
    }
  }
  JOINT LeftUpLeg
  {
    OFFSET 9.000000 -2.000000 0.000000
    CHANNELS 3 Yrotation Xrotation Zrotation
    JOINT LeftLeg
    {
      OFFSET 0.000000 -42.000000 0.000000
      CHANNELS 3 Yrotation Xrotation Zrotation
      End Site
      {
        OFFSET 0.000000 -40.000000 0.000000
      }
    }
  }
}
MOTION
Frames: 2
Frame Time: 0.016667
0 90 0 0 0 0  0 0 0  0 0 0  0 0 0  0 0 0
1 91 2 10 20 30  1 2 3  4 5 6  7 8 9  11 12 13";
  }
}
