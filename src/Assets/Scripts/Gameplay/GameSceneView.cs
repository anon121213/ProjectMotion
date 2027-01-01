using UnityEngine;

namespace Gameplay
{
  public sealed class GameSceneView : MonoBehaviour
  {
    [field: SerializeField] public Transform PlayerSpawnPoint { get; private set; }
  }
}
