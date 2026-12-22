using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Mathematics;

namespace MotionMatching.Bvh
{
  public readonly struct BvhData
  {
    public string[] Names { get; }
    public int[] Parents { get; }
    public float3[] Offsets { get; }
    public int[] ChannelStart { get; }
    public int[] ChannelCount { get; }
    public BvhChannel[] ChannelTypes { get; }
    public int FrameCount { get; }
    public float FrameTime { get; }
    public float[] Motion { get; }

    public BvhData(string[] names, int[] parents, float3[] offsets, int[] channelStart, int[] channelCount,
      BvhChannel[] channelTypes, int frameCount, float franeTime, float[] motion)
    {
      Names = names;
      Parents = parents;
      Offsets = offsets;
      ChannelStart = channelStart;
      ChannelCount = channelCount;
      ChannelTypes = channelTypes;
      FrameCount = frameCount;
      FrameTime = franeTime;
      Motion = motion;
    }
  }

  public enum BvhChannel
  {
    None,
    XPosition,
    YPosition,
    ZPosition,
    XRotation,
    YRotation,
    ZRotation
  }

  public static class BvhParser
  {
    public static BvhData ParseBvh(string bvh)
    {
      Stack<int> parentIndexes = new();
      float[] motion = null;
      ReadOnlySpan<char> previousLine = null;
      int index = 0;
      int writeIndex = 0;
      int frame = 0;
      int frameCount = 0;
      int channelsPerFrame = -1;
      float frameTime = 0;
      bool reedFrames = false;

      List<string> names = new List<string>();
      List<int> parents = new List<int>();
      List<float3> offsets = new List<float3>();
      List<int> channelStart = new List<int>();
      List<int> channelCount = new List<int>();
      List<BvhChannel> channelTypes = new List<BvhChannel>();

      ReadOnlySpan<char> text = bvh;
      while (text.Length > 0)
      {
        int lineEndIndex = text.IndexOf('\n');
        
        ReadOnlySpan<char> line;
        if (lineEndIndex == -1)
        {
          line = text.Trim();
          text = default;
        }
        else
        {
          line = text[..lineEndIndex].Trim();
          text = text[(lineEndIndex + 1)..];
        }

        if (line.Length == 0)
          continue;

        ReadOnlySpan<char> rest = line;
        var token = NextToken(ref rest);

        if (token.Equals("frames:", StringComparison.OrdinalIgnoreCase))
          frameCount = int.Parse(NextToken(ref rest));
        else if (line.Contains("frame time:", StringComparison.OrdinalIgnoreCase))
        {
          NextToken(ref rest);
          frameTime = float.Parse(NextToken(ref rest), NumberStyles.Float, CultureInfo.InvariantCulture);
          reedFrames = true;
        }
        else if (reedFrames)
        {
          frame++;

          if (channelsPerFrame == -1)
            channelsPerFrame = channelCount.Sum();

          if (frame > frameCount)
            throw new FormatException($"Was expected {frameCount}, was {frame}");

          motion ??= new float[frameCount * channelsPerFrame];

          motion[writeIndex] = float.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
          writeIndex++;
          int count = 1;

          while (true)
          {
            var newToken = NextToken(ref rest);

            if (newToken.IsEmpty)
              break;

            if (motion.Length - 1 < writeIndex)
              throw new FormatException($"In frame {frame} more than {motion.Length - 1} motions");

            motion[writeIndex] = float.Parse(newToken, NumberStyles.Float, CultureInfo.InvariantCulture);
            writeIndex++;
            count++;
          }

          if (count != channelsPerFrame)
            throw new FormatException(
              $"Frame {frame} expected {channelsPerFrame} channels but found {count} channels");
        }
        else if (line.SequenceEqual("{") || line.EndsWith("{", StringComparison.Ordinal))
        {
          if (previousLine != null && previousLine.StartsWith("ROOT ", StringComparison.OrdinalIgnoreCase))
            names.Add(previousLine["ROOT ".Length..].TrimStart().ToString());
          else if (previousLine != null && previousLine.StartsWith("JOINT ", StringComparison.OrdinalIgnoreCase))
            names.Add(previousLine["JOINT ".Length..].TrimStart().ToString());
          else if (previousLine != null && previousLine.StartsWith("END ", StringComparison.OrdinalIgnoreCase))
            names.Add(names[^1] + "_End");
          else if (previousLine != null)
            names.Add(previousLine.ToString());

          if (parents.Count == 0)
          {
            parents.Add(-1);
            parentIndexes.Push(0);
          }
          else
          {
            parents.Add(parentIndexes.Peek());
            parentIndexes.Push(index);
          }

          if (channelStart.Count == 0)
          {
            channelStart.Add(0);
            channelCount.Add(0);
          }
          else
          {
            channelStart.Add(channelCount[^1] + channelStart[^1]);
            channelCount.Add(0);
          }

          index++;
        }
        else if (token.Equals("offset", StringComparison.OrdinalIgnoreCase))
        {
          offsets.Add(new float3(float.Parse(NextToken(ref rest), NumberStyles.Float, CultureInfo.InvariantCulture),
            float.Parse(NextToken(ref rest), NumberStyles.Float, CultureInfo.InvariantCulture),
            float.Parse(NextToken(ref rest), NumberStyles.Float, CultureInfo.InvariantCulture)));
        }
        else if (token.Equals("channels", StringComparison.OrdinalIgnoreCase))
        {
          channelCount[^1] = int.Parse(NextToken(ref rest));

          for (int i = 0; i < channelCount[^1]; i++)
          {
            var nexToken = NextToken(ref rest);
            if (nexToken.Contains("xpos", StringComparison.OrdinalIgnoreCase)) channelTypes.Add(BvhChannel.XPosition);
            if (nexToken.Contains("ypos", StringComparison.OrdinalIgnoreCase)) channelTypes.Add(BvhChannel.YPosition);
            if (nexToken.Contains("zpos", StringComparison.OrdinalIgnoreCase)) channelTypes.Add(BvhChannel.ZPosition);
            if (nexToken.Contains("xrot", StringComparison.OrdinalIgnoreCase)) channelTypes.Add(BvhChannel.XRotation);
            if (nexToken.Contains("yrot", StringComparison.OrdinalIgnoreCase)) channelTypes.Add(BvhChannel.YRotation);
            if (nexToken.Contains("zrot", StringComparison.OrdinalIgnoreCase)) channelTypes.Add(BvhChannel.ZRotation);
          }
        }
        else if (line.SequenceEqual("}") || line.EndsWith("}", StringComparison.Ordinal))
        {
          parentIndexes.Pop();
        }

        previousLine = line;
      }

      if (frame != frameCount)
        throw new FormatException($"Was expected {frameCount}, was {frame}");

      return new BvhData(
        names.ToArray(),
        parents.ToArray(),
        offsets.ToArray(),
        channelStart.ToArray(),
        channelCount.ToArray(),
        channelTypes.ToArray(),
        frame, frameTime, motion
      );
    }

    private static ReadOnlySpan<char> NextToken(ref ReadOnlySpan<char> rest)
    {
      rest = rest.TrimStart();
      var indexOfSpace = rest.IndexOfAny(' ', '\t');

      if (indexOfSpace == -1)
      {
        var last = rest;
        rest = default;
        return last;
      }

      var word = rest[..indexOfSpace];
      rest = rest[indexOfSpace..];
      return word;
    }
  }
}