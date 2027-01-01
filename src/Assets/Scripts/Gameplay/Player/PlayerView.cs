using MotionMatching.Characters;
using UnityEngine;

namespace Gameplay.Player
{
  public sealed class PlayerView : MonoBehaviour
  {
    [field: SerializeField] public MotionMatchingCharacter MMCharacter { get; private set; }
    [field: SerializeField] public CharacterController CharacterController { get; private set; }
  }
}