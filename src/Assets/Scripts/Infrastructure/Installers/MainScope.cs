using Gameplay.Player;
using Infrastructure.Configs;
using Infrastructure.Input;
using MotionMatching.Characters;
using MotionMatching.Databases;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Infrastructure.installers
{
  public sealed class MainScope : LifetimeScope
  {
    [SerializeField] private MotionMatchingCharacter _motionMatchingCharacter;
    [SerializeField] private PlayerConfig _playerConfig;
    [SerializeField] private PlayerCamera _playerCamera;
    
    protected override void Configure(IContainerBuilder builder)
    {
      RegisterServices(builder);
      
      builder.RegisterInstance(_motionMatchingCharacter);
      builder.RegisterInstance(_playerConfig);
      builder.RegisterInstance(_playerCamera);
      builder.RegisterEntryPoint<Bootstrapper>();
      builder.RegisterEntryPoint<Player>();
    }

    private static void RegisterServices(IContainerBuilder builder)
    {
      builder.Register<IAssetLoader, AssetLoader>(Lifetime.Singleton);
      builder.Register<IConfigProvider, ConfigProvider>(Lifetime.Singleton);
      builder.Register<ISceneLoader, SceneLoader>(Lifetime.Singleton);
      builder.Register<IObjectPool, ObjectPool>(Lifetime.Singleton);
      builder.Register<InputService, InputService>(Lifetime.Singleton).AsImplementedInterfaces();
      builder.Register<MotionLibrary>(Lifetime.Singleton);
    }
  }
}