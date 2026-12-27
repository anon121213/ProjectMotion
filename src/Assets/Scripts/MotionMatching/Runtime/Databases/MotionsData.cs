using System;
using UnityEngine;

namespace MotionMatching.Databases
{
  [Serializable]
  internal struct MotionsData
  {
    [field: SerializeField] public SkeletonClipAsset Asset { get; set; }
    [field: SerializeField] public string Path { get; private set; }
    [field: SerializeField] public int FirstFrame { get; private set; }
    [field: SerializeField] public int LastFrame { get; private set; }
  }
}