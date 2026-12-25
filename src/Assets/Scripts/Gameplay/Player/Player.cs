using System;
using Infrastructure.Input;
using MotionMatching.Preview;
using UnityEngine;
using VContainer.Unity;

namespace Gameplay.Player
{
  public sealed class Player : IInitializable, IDisposable
  {
    private const float MaxSpeed = 2f;
    
    private readonly IInputService _inputService;
    private readonly SkeletonPreview _preview;

    public Player(IInputService inputService, SkeletonPreview preview)
    {
      _inputService = inputService;
      _preview = preview;
    }

    public void Initialize()
    {
      _inputService.Enable();
      _inputService.OnMove += OnMove;
    }

    private void OnMove(Vector2 velocity)
    {
      _preview.OnTrajectoryChange(velocity * MaxSpeed);
    }

    public void Dispose()
    {
      _inputService.OnMove -= OnMove;
    }
  }
}