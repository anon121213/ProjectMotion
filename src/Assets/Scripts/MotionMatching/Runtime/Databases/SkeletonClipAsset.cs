using MotionMatching.Animation;
using UnityEngine;

namespace MotionMatching.Databases
{
  [PreferBinarySerialization]
  internal sealed class SkeletonClipAsset : ScriptableObject
  {
    [field: SerializeField] public SkeletonClip Clip { get; set; }
  }
}