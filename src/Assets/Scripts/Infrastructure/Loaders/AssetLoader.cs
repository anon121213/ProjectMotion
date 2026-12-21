using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Infrastructure
{
  public interface IAssetLoader
  {
    UniTask<T> TryLoadAsync<T>(
      AssetReference assetReference,
      CancellationToken cancellationToken = default)
      where T : UnityEngine.Object;

    UniTask<IReadOnlyList<T>> TryLoadByLabelAsync<T>(
      string label,
      Action<T> onEachLoaded = null,
      CancellationToken cancellationToken = default)
      where T : UnityEngine.Object;

    UniTask<GameObject> InstantiateAsync(
      AssetReferenceGameObject prefabReference,
      Transform parent = null,
      bool instantiateInWorldSpace = false,
      CancellationToken cancellationToken = default);

    void Release(AssetReference assetReference);
    void ReleaseLabel(string label);
    void ReleaseInstance(GameObject instance);
  }

  public sealed class AssetLoader : IDisposable, IAssetLoader
  {
    private sealed class HandleEntry
    {
      public AsyncOperationHandle Handle;
      public int RefCount;
    }

    private readonly Dictionary<string, HandleEntry> _handles = new();
    private readonly Dictionary<string, UniTask<object>> _inFlight = new();

    private readonly Dictionary<string, HandleEntry> _labelHandles = new();
    private readonly Dictionary<string, UniTask<object>> _labelInFlight = new();

    private readonly HashSet<GameObject> _instances = new();
    private bool _disposed;

    public async UniTask<T> TryLoadAsync<T>(
      AssetReference assetReference,
      CancellationToken cancellationToken = default)
      where T : UnityEngine.Object
    {
      if (_disposed || assetReference == null || !assetReference.RuntimeKeyIsValid())
        return null;

      var key = BuildAssetKey<T>(assetReference.RuntimeKey.ToString());

      if (_handles.TryGetValue(key, out var entry) && entry.Handle.IsValid())
      {
        entry.RefCount++;
        return entry.Handle.Result as T;
      }

      if (_inFlight.TryGetValue(key, out var ongoingTask))
      {
        var shared = await ongoingTask;
        if (shared == null)
          return null;

        if (_handles.TryGetValue(key, out var existing) && existing.Handle.IsValid())
          existing.RefCount++;

        return shared as T;
      }

      var loadTask = LoadInternalAsync<T>(assetReference, key, cancellationToken);
      _inFlight[key] = loadTask;

      try
      {
        var result = await loadTask;
        return result as T;
      }
      finally
      {
        _inFlight.Remove(key);
      }
    }

    public async UniTask<IReadOnlyList<T>> TryLoadByLabelAsync<T>(
      string label,
      Action<T> onEachLoaded = null,
      CancellationToken cancellationToken = default)
      where T : UnityEngine.Object
    {
      if (_disposed || string.IsNullOrWhiteSpace(label))
        return Array.Empty<T>();

      var key = BuildLabelKey<T>(label);

      if (_labelHandles.TryGetValue(key, out var entry) && entry.Handle.IsValid())
      {
        entry.RefCount++;
        return (IReadOnlyList<T>)entry.Handle.Result ?? Array.Empty<T>();
      }

      if (_labelInFlight.TryGetValue(key, out var ongoingTask))
      {
        var shared = await ongoingTask;
        if (shared == null)
          return Array.Empty<T>();

        if (_labelHandles.TryGetValue(key, out var existing) && existing.Handle.IsValid())
          existing.RefCount++;

        return shared as IReadOnlyList<T> ?? Array.Empty<T>();
      }

      var loadTask = LoadLabelInternalAsync<T>(label, key, onEachLoaded, cancellationToken);
      _labelInFlight[key] = loadTask;

      try
      {
        var result = await loadTask;
        return result as IReadOnlyList<T> ?? Array.Empty<T>();
      }
      finally
      {
        _labelInFlight.Remove(key);
      }
    }

    public async UniTask<GameObject> InstantiateAsync(
      AssetReferenceGameObject prefabReference,
      Transform parent = null,
      bool instantiateInWorldSpace = false,
      CancellationToken cancellationToken = default)
    {
      if (_disposed || prefabReference == null || !prefabReference.RuntimeKeyIsValid())
        return null;

      var handle = Addressables.InstantiateAsync(prefabReference, parent, instantiateInWorldSpace);

      try
      {
        await handle.ToUniTask(cancellationToken: cancellationToken);
      }
      catch (OperationCanceledException)
      {
        if (handle.IsValid())
          Addressables.Release(handle);
        throw;
      }

      if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
      {
        Log.LogError<AssetLoader>($"Instantiate failed: {prefabReference.RuntimeKey}");
        if (handle.IsValid())
          Addressables.Release(handle);
        return null;
      }

      _instances.Add(handle.Result);
      return handle.Result;
    }

    private async UniTask<object> LoadInternalAsync<T>(
      AssetReference assetReference,
      string key,
      CancellationToken cancellationToken)
      where T : UnityEngine.Object
    {
      var handle = Addressables.LoadAssetAsync<T>(assetReference);

      try
      {
        await handle.ToUniTask(cancellationToken: cancellationToken);
      }
      catch (OperationCanceledException)
      {
        if (handle.IsValid())
          Addressables.Release(handle);
        throw;
      }

      if (handle.Status != AsyncOperationStatus.Succeeded)
      {
        Log.LogError<AssetLoader>($"Asset load failed: {typeof(T)} ({key})");
        if (handle.IsValid())
          Addressables.Release(handle);
        return null;
      }

      _handles[key] = new HandleEntry
      {
        Handle = handle,
        RefCount = 1
      };

      return handle.Result;
    }

    private async UniTask<object> LoadLabelInternalAsync<T>(
      string label,
      string key,
      Action<T> onEachLoaded,
      CancellationToken cancellationToken)
      where T : UnityEngine.Object
    {
      var handle = Addressables.LoadAssetsAsync<T>(label, onEachLoaded);

      try
      {
        await handle.ToUniTask(cancellationToken: cancellationToken);
      }
      catch (OperationCanceledException)
      {
        if (handle.IsValid())
          Addressables.Release(handle);
        throw;
      }

      if (handle.Status != AsyncOperationStatus.Succeeded)
      {
        Log.LogError<AssetLoader>($"Label load failed: {typeof(T)} ({label})");
        if (handle.IsValid())
          Addressables.Release(handle);
        return null;
      }

      var list = handle.Result as IReadOnlyList<T> ?? new List<T>(handle.Result);

      _labelHandles[key] = new HandleEntry
      {
        Handle = handle,
        RefCount = 1
      };

      return list;
    }

    public void Release(AssetReference assetReference)
    {
      if (assetReference == null || !assetReference.RuntimeKeyIsValid())
        return;

      var baseKey = assetReference.RuntimeKey.ToString();
      ReleaseByPrefix(_handles, baseKey + ":");
    }

    public void ReleaseLabel(string label)
    {
      if (string.IsNullOrWhiteSpace(label))
        return;

      ReleaseByPrefix(_labelHandles, label + ":");
    }

    public void ReleaseInstance(GameObject instance)
    {
      if (instance == null)
        return;

      if (_instances.Remove(instance))
        Addressables.ReleaseInstance(instance);
    }

    public void Dispose()
    {
      if (_disposed)
        return;

      _disposed = true;

      foreach (var instance in _instances)
      {
        if (instance != null)
          Addressables.ReleaseInstance(instance);
      }
      _instances.Clear();

      ReleaseAll(_handles);
      ReleaseAll(_labelHandles);

      _inFlight.Clear();
      _labelInFlight.Clear();
    }

    private static string BuildAssetKey<T>(string runtimeKey) => $"{runtimeKey}:{typeof(T).FullName}";
    private static string BuildLabelKey<T>(string label) => $"{label}:{typeof(T).FullName}";

    private static void ReleaseByPrefix(Dictionary<string, HandleEntry> dict, string prefix)
    {
      List<string> toRemove = null;

      foreach (var pair in dict)
      {
        if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal))
          continue;

        var entry = pair.Value;
        entry.RefCount--;
        if (entry.RefCount > 0)
          continue;

        if (entry.Handle.IsValid())
          Addressables.Release(entry.Handle);

        toRemove ??= new List<string>();
        toRemove.Add(pair.Key);
      }

      if (toRemove == null)
        return;

      foreach (var key in toRemove)
        dict.Remove(key);
    }

    private static void ReleaseAll(Dictionary<string, HandleEntry> dict)
    {
      foreach (var entry in dict.Values)
      {
        if (entry.Handle.IsValid())
          Addressables.Release(entry.Handle);
      }

      dict.Clear();
    }
  }
}