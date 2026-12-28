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
    private readonly IInputService _inputService;
    private readonly MotionMatchingCharacter _mmCharacter;
    private readonly MotionLibrary _library;
    private readonly PlayerConfig _playerConfig;
    
    private Vector2 _velocity;

    public Player(IInputService inputService, PlayerConfig playerConfig, MotionMatchingCharacter mmCharacter, MotionLibrary library)
    {
      _playerConfig = playerConfig;
      _inputService = inputService;
      _mmCharacter = mmCharacter;
      _library = library;
    }

    public void Initialize()
    {
      _mmCharacter.Initialize(_library);
      _mmCharacter.AllowSets(_playerConfig.WalkMotionSets);
      _inputService.Enable();
      _inputService.OnSprint += OnSprint;
    }

    public void Tick()
    {
      var normalizedVelocity = _inputService.MoveVector.normalized;
      var speed = _inputService.IsSprinting ? _playerConfig.RunSpeed : _playerConfig.WalkSpeed;
      var target = normalizedVelocity * speed;
      var difference = _velocity - normalizedVelocity * speed;
      difference *= Mathf.Pow(0.5f, Time.deltaTime / _playerConfig.VelocityHalfLife);
      _velocity = target + difference;
      _mmCharacter.SetVelocity(_velocity);
      _mmCharacter.Tick();
    }

    private void OnSprint(bool isSprinting)
    {
      var set = isSprinting ? _playerConfig.RunMotionSets : _playerConfig.WalkMotionSets;
      _mmCharacter.AllowSets(set);
    }

    public void Dispose()
    {
      _inputService.OnSprint -= OnSprint;
    }
  }
}