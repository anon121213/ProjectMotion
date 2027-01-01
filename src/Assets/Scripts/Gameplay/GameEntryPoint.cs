using Gameplay.Player;
using VContainer.Unity;

namespace Gameplay
{
  public sealed class GameEntryPoint : IStartable
  {
    private readonly GameSceneView _view;
    private readonly PlayerFactory _playerFactory;

    public GameEntryPoint(GameSceneView view, PlayerFactory playerFactory)
    {
      _view = view;
      _playerFactory = playerFactory;
    }

    public void Start()
    {
      var spawnPoint = _view.PlayerSpawnPoint;
      _playerFactory.Create(spawnPoint.position, spawnPoint.rotation);
    }
  }
}
