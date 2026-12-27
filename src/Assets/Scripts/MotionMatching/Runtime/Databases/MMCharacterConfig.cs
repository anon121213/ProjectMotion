using MotionMatching.Characters;
using UnityEngine;

namespace MotionMatching.Databases
{
  [CreateAssetMenu(fileName = "CharacterConfig", menuName = "MotionMatching/CharacterConfig")]
  internal sealed class MMCharacterConfig : ScriptableObject
  {
    [field: SerializeField] public MotionsData[] MotionData { get; private set; }
    [field: SerializeField] public string HipsName { get; private set; }
    [field: SerializeField] public string[] JointNames { get; private set; }
    [field: SerializeField] public float[] TrajectoryTimes { get; private set; }
  }
}