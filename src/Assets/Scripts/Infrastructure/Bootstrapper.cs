using System.Threading;
using Infrastructure.Configs;
using UnityEngine;
using VContainer.Unity;

namespace Infrastructure
{
  public sealed class Bootstrapper : IAsyncStartable
  {
    private readonly ISceneLoader _sceneLoader;
    private readonly IConfigProvider _configProvider;

    public Bootstrapper(ISceneLoader sceneLoader, 
      IConfigProvider configProvider)
    {
      _sceneLoader = sceneLoader;
      _configProvider = configProvider;
    }
    
    public async Awaitable StartAsync(CancellationToken cancellation = new())
    {
      await _configProvider.Initialize(cancellation);
      var sceneConfig = _configProvider.GetConfig<ScenesConfigs>();
      await _sceneLoader.LoadSceneAsync(sceneConfig.GameScene, cancellationToken: cancellation);
      cancellation.ThrowIfCancellationRequested();
    }
  }
}