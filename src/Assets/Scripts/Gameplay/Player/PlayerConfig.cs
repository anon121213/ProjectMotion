using MotionMatching.Databases;
using UnityEngine;

namespace Gameplay.Player
{
  [CreateAssetMenu(fileName = "PlayerConfig", menuName = "Configs/Gameplay/Player/PlayerConfig")]
  public sealed class PlayerConfig : ScriptableObject
  {
    [field: SerializeField] public MotionSet[] RunMotionSets { get; private set; }
    [field: SerializeField] public MotionSet[] WalkMotionSets { get; private set; }
    [field: SerializeField] public MotionSet[] WalkAimMotionSets { get; private set; }
    [field: SerializeField] public MotionSet[] RunAimMotionSets { get; private set; }
    [field: SerializeField] public MotionSet[] StandMotionSets { get; private set; }
    [field: SerializeField] public float WalkSpeed { get; private set; }
    [field: SerializeField] public float RunSpeed { get; private set; }
    [field: SerializeField] public float VelocityHalfLife { get; private set; }
    [field: SerializeField] public float MouseSensitivity { get; private set; } = 0.1f;
    [field: SerializeField] public float StickLookSpeed { get; private set; } = 200f;
    [field: SerializeField] public LayerMask ObstacleMask { get; private set; }
    [field: SerializeField] public float Gravity { get; private set; } = -20f;
    [field: SerializeField] public float WallSlideAngle { get; private set; } = 50f;
  }
}