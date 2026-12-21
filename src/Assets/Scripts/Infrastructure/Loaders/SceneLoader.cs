using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace Infrastructure
{
  public interface ISceneLoader
  {
    UniTask<SceneInstance> LoadSceneAsync(
      AssetReference sceneReference,
      LoadSceneMode loadMode = LoadSceneMode.Single,
      bool activateOnLoad = true,
      CancellationToken cancellationToken = default);

    UniTask UnloadSceneAsync(
      AssetReference sceneReference,
      CancellationToken cancellationToken = default);
  }

  public sealed class SceneLoader : ISceneLoader
  {
    private readonly Dictionary<string, AsyncOperationHandle<SceneInstance>> _loadedScenes = new();

    public async UniTask<SceneInstance> LoadSceneAsync(
      AssetReference sceneReference,
      LoadSceneMode loadMode = LoadSceneMode.Single,
      bool activateOnLoad = true,
      CancellationToken cancellationToken = default)
    {
      if (sceneReference == null || !sceneReference.RuntimeKeyIsValid())
        throw new ArgumentException("Invalid scene reference.", nameof(sceneReference));

      var key = sceneReference.RuntimeKey.ToString();

      if (_loadedScenes.TryGetValue(key, out var existing) && existing.IsValid())
        return existing.Result;

      var handle = Addressables.LoadSceneAsync(sceneReference, loadMode, activateOnLoad);

      try
      {
        await handle.ToUniTask(cancellationToken: cancellationToken);
      }
      catch (OperationCanceledException)
      {
        if (handle.IsValid())
          await Addressables.UnloadSceneAsync(handle).ToUniTask(cancellationToken: cancellationToken);
        throw;
      }

      if (handle.Status != AsyncOperationStatus.Succeeded)
      {
        if (handle.IsValid())
          Addressables.Release(handle);
        throw new InvalidOperationException($"Failed to load scene: {key}");
      }

      _loadedScenes[key] = handle;
      return handle.Result;
    }

    public async UniTask UnloadSceneAsync(
      AssetReference sceneReference,
      CancellationToken cancellationToken = default)
    {
      if (sceneReference == null || !sceneReference.RuntimeKeyIsValid())
        return;

      var key = sceneReference.RuntimeKey.ToString();
      if (!_loadedScenes.Remove(key, out var handle))
        return;

      if (handle.IsValid())
        await Addressables.UnloadSceneAsync(handle).ToUniTask(cancellationToken: cancellationToken);
    }
  }
}