using System;
using Unity.Mathematics;
using UnityEngine;

namespace MotionMatching.Animation
{
  [Serializable]
  internal sealed class SkeletonClip
  {
    [field: SerializeField] public string[] Names { get; private set; }
    [field: SerializeField] public int[] Parents { get; private set; }
    [field: SerializeField] public float3[] Offsets { get; private set; }

    [field: SerializeField] public float FrameTime { get; private set; }
    [field: SerializeField] public int FrameCount { get; private set; }
    [field: SerializeField] public int HipsIndex { get; private set; }

    [field: SerializeField] public quaternion[] Rotations { get; private set; }
    [field: SerializeField] public quaternion[] Headings { get; private set; }
    [field: SerializeField] public float3[] HipsPositions { get; private set; }

    public SkeletonClip(string[] names, int[] parents, float3[] offsets, float frameTime, 
      int frameCount, int hipsIndex, quaternion[] rotations, float3[] hipsPositions, quaternion[] headings)
    {
      Names = names;
      Parents = parents;
      Offsets = offsets;
      FrameTime = frameTime;
      FrameCount = frameCount;
      HipsIndex = hipsIndex;
      Rotations = rotations;
      HipsPositions = hipsPositions;
      Headings = headings;
    }
  }
}