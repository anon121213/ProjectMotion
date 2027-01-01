using UnityEngine;
using VContainer.Unity;

namespace Gameplay.Player
{
  public sealed class PlayerFactory
  {
    private readonly LifetimeScope _scope;
    private readonly PlayerScope _prefab;

    public PlayerFactory(LifetimeScope scope, PlayerScope prefab)
    {
      _scope = scope;
      _prefab = prefab;
    }

    public PlayerScope Create(Vector3 position, Quaternion rotation)
    {
      using (LifetimeScope.EnqueueParent(_scope))
        return Object.Instantiate(_prefab, position, rotation, _scope.transform);
    }
  }
}
