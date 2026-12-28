using UnityEngine;

namespace MotionMatching.Databases
{
  [CreateAssetMenu(fileName = "MotionSet", menuName = "MotionMatching/MotionSet")]
  public sealed class MotionSet : ScriptableObject
  {
    [field: SerializeField] public string SourceFolder { get; private set; }
    [field: SerializeField] internal MotionsData[] MotionData { get; set; }
  }
}