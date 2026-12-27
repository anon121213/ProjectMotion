using MotionMatching.Bvh;

namespace MotionMatching.Features
{
  internal readonly struct MotionClip
  {
    public BvhData Data { get; }
    public int FirstFrame { get; }
    public int LastFrame { get; }

    public int RowCount => LastFrame - FirstFrame + 1;

    public MotionClip(BvhData data, int firstFrame, int lastFrame)
    {
      Data = data;
      FirstFrame = firstFrame;
      LastFrame = lastFrame;
    }
  }
}