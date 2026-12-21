using Infrastructure.Configs;
using VContainer;
using VContainer.Unity;

namespace Infrastructure.installers
{
  public sealed class MainScope : LifetimeScope
  {
    protected override void Configure(IContainerBuilder builder)
    {
      RegisterServices(builder);
      
      builder.RegisterEntryPoint<Bootstrapper>();
    }

    private void RegisterServices(IContainerBuilder builder)
    {
      builder.Register<IAssetLoader, AssetLoader>(Lifetime.Singleton);
      builder.Register<IConfigProvider, ConfigProvider>(Lifetime.Singleton);
      builder.Register<ISceneLoader, SceneLoader>(Lifetime.Singleton);
      builder.Register<IObjectPool, ObjectPool>(Lifetime.Singleton);
    }
  }
}