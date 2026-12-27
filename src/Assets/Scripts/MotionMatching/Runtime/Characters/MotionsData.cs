using System;
using UnityEngine;

namespace MotionMatching.Characters
{
  [Serializable]
  internal struct MotionsData
  {
    [field: SerializeField] public string Path { get; private set; }
    [field: SerializeField] public int FirstFrame { get; private set; }
    [field: SerializeField] public int LastFrame { get; private set; }
  }
}