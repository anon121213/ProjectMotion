using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Pool;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Infrastructure
{
  public interface IObjectPool
  {
    void Warmup(GameObject prefab, int count = ObjectPool.DefaultPrewarmCount);

    GameObject Get(
      GameObject prefab,
      Vector3 position = default,
      Quaternion rotation = default,
      Transform parent = null);

    T Get<T>(
      T prefab,
      Vector3 position = default,
      Quaternion rotation = default,
      Transform parent = null) where T : Component;

    void Return(GameObject instance);
    void Return<T>(T instance) where T : Component;

    void ReturnAfter(
      GameObject instance,
      float seconds,
      Action<GameObject> beforeReturn = null,
      CancellationToken externalToken = default);
  }

  public sealed class ObjectPool : IObjectPool, IDisposable
  {
    public const int DefaultPrewarmCount = 10;

    private readonly IObjectResolver _resolver;
    private readonly Transform _poolRoot;

    private readonly Dictionary<GameObject, ObjectPool<GameObject>> _pools = new();
    private readonly Dictionary<GameObject, GameObject> _instanceToPrefab = new();
    private readonly Dictionary<GameObject, CancellationTokenSource> _returnTokens = new();
    private readonly Dictionary<(GameObject prefab, Type componentType), Component> _componentCache = new();

    private bool _disposed;

    public ObjectPool(IObjectResolver resolver)
    {
      _resolver = resolver;

      var rootGo = new GameObject("[ObjectPool]");
      Object.DontDestroyOnLoad(rootGo);
      _poolRoot = rootGo.transform;
    }

    public void Warmup(GameObject prefab, int count = DefaultPrewarmCount)
    {
      if (_disposed || prefab == null || count <= 0)
        return;

      var pool = GetOrCreatePool(prefab, count);
      var prewarmed = new GameObject[count];

      for (var i = 0; i < count; i++)
        prewarmed[i] = pool.Get();

      for (var i = 0; i < count; i++)
        pool.Release(prewarmed[i]);
    }

    public GameObject Get(
      GameObject prefab,
      Vector3 position = default,
      Quaternion rotation = default,
      Transform parent = null)
    {
      if (_disposed || prefab == null)
        return null;

      var pool = GetOrCreatePool(prefab, DefaultPrewarmCount);
      var instance = pool.Get();

      CancelReturnTimer(instance);
      _instanceToPrefab[instance] = prefab;

      var tr = instance.transform;
      tr.SetParent(parent, worldPositionStays: false);
      tr.SetPositionAndRotation(position, rotation);

      instance.SetActive(true);
      return instance;
    }

    public T Get<T>(
      T prefab,
      Vector3 position = default,
      Quaternion rotation = default,
      Transform parent = null) where T : Component
    {
      if (_disposed || prefab == null)
        return null;

      var instance = Get(prefab.gameObject, position, rotation, parent);
      if (instance == null)
        return null;

      var key = (prefab.gameObject, typeof(T));
      if (!_componentCache.TryGetValue(key, out var cached) || cached == null)
      {
        cached = instance.GetComponent<T>();
        _componentCache[key] = cached;
      }

      return cached as T;
    }

    public void Return(GameObject instance)
    {
      if (_disposed || instance == null)
        return;

      CancelReturnTimer(instance);

      if (!_instanceToPrefab.TryGetValue(instance, out var prefab))
        return;

      _instanceToPrefab.Remove(instance);

      if (_pools.TryGetValue(prefab, out var pool))
        pool.Release(instance);
    }

    public void Return<T>(T instance) where T : Component
    {
      if (instance != null)
        Return(instance.gameObject);
    }

    public void ReturnAfter(
      GameObject instance,
      float seconds,
      Action<GameObject> beforeReturn = null,
      CancellationToken externalToken = default)
    {
      if (_disposed || instance == null)
        return;

      if (!_instanceToPrefab.ContainsKey(instance))
        return;

      CancelReturnTimer(instance);

      var cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
      _returnTokens[instance] = cts;

      ReturnAfterAsync(instance, seconds, beforeReturn, cts).Forget();
    }

    private async UniTaskVoid ReturnAfterAsync(
      GameObject instance,
      float seconds,
      Action<GameObject> beforeReturn,
      CancellationTokenSource cts)
    {
      try
      {
        if (seconds > 0f)
          await UniTask.Delay(TimeSpan.FromSeconds(seconds), cancellationToken: cts.Token);

        if (_disposed || instance == null || cts.IsCancellationRequested)
          return;

        beforeReturn?.Invoke(instance);
        Return(instance);
      }
      catch (OperationCanceledException)
      {
        // Штатная отмена при досрочном возврате или Dispose
      }
      finally
      {
        if (_returnTokens.TryGetValue(instance, out var current) && ReferenceEquals(current, cts))
          _returnTokens.Remove(instance);

        cts.Dispose();
      }
    }

    private ObjectPool<GameObject> GetOrCreatePool(GameObject prefab, int defaultCapacity)
    {
      if (_pools.TryGetValue(prefab, out var existing))
        return existing;

      GameObject CreateFunc()
      {
        var go = _resolver.Instantiate(prefab, _poolRoot);
        go.SetActive(false);
        return go;
      }

      void OnGet(GameObject go)
      {
        // Активацию делаем после выставления transform в Get(...)
      }

      void OnRelease(GameObject go)
      {
        if (go == null)
          return;

        go.SetActive(false);
        go.transform.SetParent(_poolRoot, worldPositionStays: false);
      }

      void OnDestroy(GameObject go)
      {
        if (go != null)
          Object.Destroy(go);
      }

      var pool = new ObjectPool<GameObject>(
        CreateFunc,
        OnGet,
        OnRelease,
        OnDestroy,
        collectionCheck: true,
        defaultCapacity: defaultCapacity);

      _pools.Add(prefab, pool);
      return pool;
    }

    private void CancelReturnTimer(GameObject instance)
    {
      if (!_returnTokens.TryGetValue(instance, out var cts))
        return;

      _returnTokens.Remove(instance);
      if (!cts.IsCancellationRequested)
        cts.Cancel();
    }

    public void Dispose()
    {
      if (_disposed)
        return;

      _disposed = true;

      foreach (var cts in _returnTokens.Values)
      {
        if (!cts.IsCancellationRequested)
          cts.Cancel();
        cts.Dispose();
      }
      _returnTokens.Clear();

      _instanceToPrefab.Clear();
      _componentCache.Clear();

      foreach (var pool in _pools.Values)
        pool.Dispose();
      _pools.Clear();

      if (_poolRoot != null)
        Object.Destroy(_poolRoot.gameObject);
    }
  }
}