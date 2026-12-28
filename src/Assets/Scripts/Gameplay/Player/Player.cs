using System;
using Infrastructure.Input;
using MotionMatching.Characters;
using MotionMatching.Databases;
using UnityEngine;
using VContainer.Unity;

namespace Gameplay.Player
{
  public sealed class Player : IInitializable, ITickable, IDisposable
  {
    private const float MaxSpeed = 5.5f;
    private const float MinSpeed = 2.1f;
    
    private readonly IInputService _inputService;
    private readonly MotionMatchingCharacter _mmCharacter;
    private readonly MotionLibrary _library;

    public Player(IInputService inputService, MotionMatchingCharacter mmCharacter, MotionLibrary library)
    {
      _inputService = inputService;
      _mmCharacter = mmCharacter;
      _library = library;
    }

    public void Initialize()
    {
      _inputService.Enable();
      _inputService.OnMove += OnMove;
      _mmCharacter.Initialize(_library);
    }

    public void Tick()
    {
      _mmCharacter.Tick();
    }

    private void OnMove(Vector2 velocity)
    {
      var normalizedVelocity = velocity.normalized;
      _mmCharacter.SetVelocity(normalizedVelocity * Mathf.Max(velocity.magnitude * MaxSpeed, MinSpeed));
    }

    public void Dispose()
    {
      _inputService.OnMove -= OnMove;
    }
  }
}