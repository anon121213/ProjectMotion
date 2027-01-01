using Infrastructure.Configs;
using MotionMatching.Characters;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Gameplay.Player
{
  public sealed class PlayerScope : LifetimeScope
  {
    [SerializeField] private MotionMatchingCharacter _character;
    [SerializeField] private PlayerCamera _camera;

    protected override void Configure(IContainerBuilder builder)
    {
      builder.RegisterInstance(_character);
      builder.RegisterInstance(_camera);
      builder.Register(resolver => resolver.Resolve<IConfigProvider>().GetConfig<PlayerConfig>(), Lifetime.Singleton);
      builder.RegisterEntryPoint<Player>();
    }
  }
}
