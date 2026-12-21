using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Infrastructure
{
  [CreateAssetMenu(menuName = "Configs/Scenes", fileName = "ScenesConfig")]
  public sealed class ScenesConfigs : ScriptableObject
  {
    [field: SerializeField] public AssetReference GameScene { get; private set; }
  }
}