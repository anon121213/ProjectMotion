using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Infrastructure.Configs
{
  public interface IConfigProvider
  {
    UniTask Initialize(CancellationToken ct);
    TData GetConfig<TData>();
  }

  public class ConfigProvider : IConfigProvider
  {
    private const string Config = "Config";
    
    private readonly IAssetLoader _assetsLoader;
    private IReadOnlyList<ScriptableObject> _staticData;

    public ConfigProvider(IAssetLoader assetsLoader)
    {
      _assetsLoader = assetsLoader;
    }

    public async UniTask Initialize(CancellationToken ct) => 
      _staticData = await _assetsLoader.TryLoadByLabelAsync<ScriptableObject>(Config, cancellationToken: ct);

    public TData GetConfig<TData>() => 
      GetFirstDataOfType<TData>();

    private TData GetFirstDataOfType<TData>()
    {
      TData firstData = default(TData);

      foreach (ScriptableObject data in _staticData)
      {
        if (data is not TData dataOfType)
          continue;
        
        firstData = dataOfType;
        break;
      }

      return firstData;
    }
  }
}