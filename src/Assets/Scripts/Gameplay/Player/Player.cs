using System;
using Infrastructure.Input;
using MotionMatching.Characters;
using MotionMatching.Databases;
using MotionMatching.Features;
using UnityEngine;
using VContainer.Unity;

namespace Gameplay.Player
{
  public sealed class Player : IInitializable, ITickable, IDisposable
  {
    private readonly IInputService _inputService;
    private readonly PlayerView _view;
    private readonly MotionLibrary _library;
    private readonly PlayerConfig _playerConfig;
    private readonly PlayerCamera _playerCamera;
    
    private MotionSet[] _sets;
    private TrajectoryPoint[] _trajectory;
    
    private Vector2 _velocity;
    private Vector2 _look;
    private bool _isSprinting;
    
    private CharacterController _characterController => _view.CharacterController;
    private MotionMatchingCharacter _mmCharacter => _view.MMCharacter;

    public Player(IInputService inputService, PlayerConfig playerConfig, PlayerView view, MotionLibrary library,
      PlayerCamera playerCamera)
    {
      _playerConfig = playerConfig;
      _inputService = inputService;
      _view = view;
      _library = library;
      _playerCamera = playerCamera;
    }

    public void Initialize()
    {
      _mmCharacter.Initialize(_library);
      _trajectory = new TrajectoryPoint[_mmCharacter.TrajectoryTimes.Length];
      
      var forward = _mmCharacter.transform.forward;
      _look = new Vector2(forward.x, forward.z);
      
      UseSets(_playerConfig.StandMotionSets);
      
      Cursor.lockState = CursorLockMode.Locked;
      
      _inputService.Enable();
      _inputService.OnSprint += OnSprint;
      _inputService.OnMove += OnMove;
    }

    public void Tick()
    {
      RotateCamera();
      
      var speed = _isSprinting ? _playerConfig.RunSpeed : _playerConfig.WalkSpeed;
      var stick = _inputService.MoveVector.normalized;
      var worldStick = Quaternion.Euler(0, _playerCamera.Yaw, 0f) * new Vector3(stick.x, 0, stick.y);
      var normalizedVelocity = new Vector2(worldStick.x, worldStick.z);
      
      if (normalizedVelocity != Vector2.zero)
        UseSets(GetMovingSets());
      else if (_velocity.magnitude < 0.3f) 
        UseSets(_playerConfig.StandMotionSets);

      var target = normalizedVelocity * speed;
      var difference = _velocity - normalizedVelocity * speed;
      difference *= Mathf.Pow(0.5f, Time.deltaTime / _playerConfig.VelocityHalfLife);
      _velocity = target + difference;

      if (_velocity.magnitude > 0.3f && !_inputService.IsAiming)
        _look = _velocity.normalized;
      else if (_inputService.IsAiming)
      {
        var cameraForward = Quaternion.Euler(0, _playerCamera.Yaw, 0f) * Vector3.forward;
        var cameraLook = new Vector2(cameraForward.x, cameraForward.z);       
        _look = cameraLook;
      } 
      
      PredictTrajectory(target);
      _mmCharacter.Tick(_trajectory);
      _characterController.Move(_mmCharacter.DeltaPosition);
      _mmCharacter.transform.rotation *= _mmCharacter.DeltaRotation;
      _mmCharacter.ApplyPose();
      _playerCamera.Follow(_characterController.transform.position);
    }

    private void RotateCamera()
    {
      var sensitivity = _inputService.IsLookFromGamepad
        ? _playerConfig.StickLookSpeed * Time.deltaTime
        : _playerConfig.MouseSensitivity;
      
      _playerCamera.Rotate(_inputService.Look * sensitivity);
    }

    private void OnMove(Vector2 move)
    {
      if (move == Vector2.zero)
        _isSprinting = false;
    }

    private void OnSprint() =>
      _isSprinting = !_isSprinting;

    private void UseSets(MotionSet[] sets)
    {
      if (_sets == sets)
        return;

      _sets = sets;
      _mmCharacter.AllowSets(sets);
    }
    
    private void PredictTrajectory(Vector2 target)
    {
      var times = _mmCharacter.TrajectoryTimes;
      var velocity = _velocity;
      var position = Vector2.zero;
      var time = 0f;
      var look = _look;

      for (var i = 0; i < times.Length; i++)
      {
        var step = times[i] - time;
        var before = velocity;

        var difference = before - target;
        difference *= Mathf.Pow(0.5f, step / _playerConfig.VelocityHalfLife);
        velocity = target + difference;

        position += (velocity + before) / 2 * step;
        time = times[i];
        
        if (velocity.magnitude > 0.3f && !_inputService.IsAiming)
          look = velocity.normalized;

        _trajectory[i].Position = position;
        _trajectory[i].Look = look;
      }
    }
    
    private MotionSet[] GetMovingSets()
    {
      if (_inputService.IsAiming)
        return _isSprinting ? _playerConfig.RunAimMotionSets : _playerConfig.WalkAimMotionSets;

      return _isSprinting ? _playerConfig.RunMotionSets : _playerConfig.WalkMotionSets;
    }

    public void Dispose()
    {
      _inputService.OnSprint -= OnSprint;
      _inputService.OnMove -= OnMove;
    }
  }
}