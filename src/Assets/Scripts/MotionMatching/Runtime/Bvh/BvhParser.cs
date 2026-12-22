using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
      string previousLine = null;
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
      
      using var reader = new StringReader(bvh);
      while (reader.ReadLine() is { } rawLine)
      {
        var line = rawLine.Trim();
        var lowerInvariant = line.ToLowerInvariant();
        if (lowerInvariant.Length == 0)
          continue;

        if (lowerInvariant.Contains("frames:"))
        {
          var parts = lowerInvariant.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
          frameCount = int.Parse(parts[1]);
        }
        else if (lowerInvariant.Contains("frame time:"))
        {
          var parts = lowerInvariant.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
          frameTime = float.Parse(parts[2], CultureInfo.InvariantCulture);
          reedFrames = true;
        }
        else if (reedFrames)
        {
          frame++;
          var parts = lowerInvariant.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
          
          if (channelsPerFrame == -1)
            channelsPerFrame = channelCount.Sum();

          if (parts.Length != channelsPerFrame)
            throw new FormatException($"Frame {frame} expected {channelsPerFrame} channels but found {parts.Length} channels");

          if (frame > frameCount)
            throw new FormatException($"Was expected {frameCount}, was {frame}");
          
          motion ??= new float[frameCount * channelsPerFrame];

          foreach (var part in parts)
          {
            motion[writeIndex] = float.Parse(part, CultureInfo.InvariantCulture);
            writeIndex++;
          } 
        }
        else if (lowerInvariant == "{" || lowerInvariant.EndsWith('{'))
        {
          if (previousLine != null && previousLine.StartsWith("ROOT ", StringComparison.OrdinalIgnoreCase))
            names.Add(previousLine["ROOT ".Length..].TrimStart());
          else if (previousLine != null && previousLine.StartsWith("JOINT ", StringComparison.OrdinalIgnoreCase))
            names.Add(previousLine["JOINT ".Length..].TrimStart());
          else if (previousLine != null && previousLine.StartsWith("END ", StringComparison.OrdinalIgnoreCase))
            names.Add(names[^1] + "_End");
          else if (previousLine != null)
            names.Add(previousLine);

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
        else if (lowerInvariant.Contains("offset"))
        {
          var parts = lowerInvariant.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
          offsets.Add(new float3(float.Parse(parts[1], CultureInfo.InvariantCulture), float.Parse(parts[2], CultureInfo.InvariantCulture), float.Parse(parts[3], CultureInfo.InvariantCulture)));
        }
        else if (lowerInvariant.Contains("channels"))
        {
          var parts = lowerInvariant.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
          channelCount[^1] = int.Parse(parts[1]);

          foreach (var part in parts)
          {
            if (part.Contains("xpos")) channelTypes.Add(BvhChannel.XPosition);
            if (part.Contains("ypos")) channelTypes.Add(BvhChannel.YPosition);
            if (part.Contains("zpos")) channelTypes.Add(BvhChannel.ZPosition);
            if (part.Contains("xrot")) channelTypes.Add(BvhChannel.XRotation);
            if (part.Contains("yrot")) channelTypes.Add(BvhChannel.YRotation);
            if (part.Contains("zrot")) channelTypes.Add(BvhChannel.ZRotation);
          }
        }
        else if (lowerInvariant == "}" || lowerInvariant.EndsWith('}'))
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
  }
}