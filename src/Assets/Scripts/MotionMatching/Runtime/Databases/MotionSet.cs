using UnityEngine;

namespace MotionMatching.Databases
{
  [CreateAssetMenu(fileName = "MotionSet", menuName = "MotionMatching/MotionSet")]
  internal sealed class MotionSet : ScriptableObject
  {
    [field: SerializeField] public string SourceFolder { get; private set; }
    [field: SerializeField] public MotionsData[] MotionData { get; set; }
  }
}