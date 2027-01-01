using Gameplay.Player;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Gameplay
{
  public sealed class GameScope : LifetimeScope
  {
    [SerializeField] private GameSceneView _view;
    [SerializeField] private PlayerScope _playerPrefab;

    protected override void Configure(IContainerBuilder builder)
    {
      builder.RegisterInstance(_view);
      builder.Register<PlayerFactory>(Lifetime.Singleton).WithParameter(_playerPrefab);
      builder.RegisterEntryPoint<GameEntryPoint>();
    }
  }
}
