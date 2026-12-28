using MotionMatching.Animation;

namespace MotionMatching.Features
{
  internal readonly struct MotionClip
  {
    public SkeletonClip Data { get; }
    public int FirstFrame { get; }
    public int LastFrame { get; }
    public int SetIndex { get; }

    public int RowCount => LastFrame - FirstFrame + 1;

    public MotionClip(SkeletonClip data, int firstFrame, int lastFrame, int setIndex = 0)
    {
      Data = data;
      FirstFrame = firstFrame;
      LastFrame = lastFrame;
      SetIndex = setIndex;
    }
  }
}