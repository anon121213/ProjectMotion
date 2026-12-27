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
    
    protected override void Configure(IContainerBuilder builder)
    {
      RegisterServices(builder);
      
      builder.RegisterInstance(_motionMatchingCharacter);
      builder.RegisterEntryPoint<Player>();
      builder.RegisterEntryPoint<Bootstrapper>();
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