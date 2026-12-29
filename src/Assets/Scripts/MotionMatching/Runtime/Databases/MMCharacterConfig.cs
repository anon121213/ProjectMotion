using System;
using UnityEngine;

namespace MotionMatching.Databases
{
  [CreateAssetMenu(fileName = "CharacterConfig", menuName = "MotionMatching/CharacterConfig")]
  internal sealed class MMCharacterConfig : ScriptableObject
  {
    [field: SerializeField] public Animator Model { get; private set; }
    [field: SerializeField] public MotionSet[] MotionSets { get; private set; }
    [field: SerializeField] public JointWeightData[] JointData { get; private set; }
    [field: SerializeField] public float[] TrajectoryTimes { get; private set; }
    [field: SerializeField] public string HipsName { get; private set; }
    [field: SerializeField] public string LeftToesName { get; private set; }
    [field: SerializeField] public string RightToesName { get; private set; }
    [field: SerializeField] public float HipsVelocityWeight { get; private set; } = 1f;
    [field: SerializeField] public float TrajectoryPositionWeight { get; private set; } = 2f;
    [field: SerializeField] public float TrajectoryFacingWeight { get; private set; } = 2f;
  }
  
  [Serializable]
  internal struct JointWeightData
  {
    [field: SerializeField] public string JointName { get; private set; }
    [field: SerializeField] public float PositionWeight { get; private set; }
    [field: SerializeField] public float VelocityWeight { get; private set; }

    public JointWeightData(string jointName, float positionWeight, float velocityWeight)
    {
      JointName = jointName;
      PositionWeight = positionWeight;
      VelocityWeight = velocityWeight;
    }
  }
}