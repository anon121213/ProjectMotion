namespace MotionMatching.Features
{
  internal sealed class MotionClips
  {
    private readonly MotionClip[] _clips;

    public int RowCount { get; }

    public MotionClips(MotionClip[] clips)
    {
      _clips = clips;

      foreach (var clip in clips) 
        RowCount += clip.RowCount;
    }

    public ClipData GetClipData(int row)
    {
      var baseRow = row;
      
      if (row < 0)
        throw new System.ArgumentOutOfRangeException(nameof(row), row, "Row must not be negative.");

      for (var i = 0; i < _clips.Length; i++)
      {
        if (row < _clips[i].RowCount)
          return new ClipData(i, row + _clips[i].FirstFrame);

        row -= _clips[i].RowCount;
      }

      throw new System.ArgumentOutOfRangeException(nameof(row), baseRow, $"No clip found for row {baseRow}.");
    }

    public int GetRow(int clipIndex, int frame)
    {
      var row = frame - _clips[clipIndex].FirstFrame;

      for (var i = 0; i < clipIndex; i++) 
        row += _clips[i].RowCount;

      return row;
    }
  }

  internal readonly struct ClipData
  {
    public int Clip { get; }
    public int Frame { get; }

    public ClipData(int clip, int frame)
    {
      Clip = clip;
      Frame = frame;
    }
  }
}