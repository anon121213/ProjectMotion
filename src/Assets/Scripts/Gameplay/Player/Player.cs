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
    private const float TouchDistance = 0.05f;
    private const int MaxWalls = 3;
    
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
    private bool _isStopped;
    private float _fallSpeed;
    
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
    }

    public void Tick()
    {
      RotateCamera();
      ResetSprintAfterStop();
      
      var speed = _isSprinting ? _playerConfig.RunSpeed : _playerConfig.WalkSpeed;
      var stick = _inputService.MoveVector.normalized;
      var worldStick = Quaternion.Euler(0, _playerCamera.Yaw, 0f) * new Vector3(stick.x, 0, stick.y);
      var normalizedVelocity = new Vector2(worldStick.x, worldStick.z);
      
      var target = normalizedVelocity * speed;
      var touch = normalizedVelocity * TouchDistance;
      var place = _characterController.transform.position;
      SlideAlongWalls(place, touch, ref _velocity);
      SlideAlongWalls(place, touch, ref target);

      if (target.magnitude > 0.3f)
        UseSets(GetMovingSets());
      else if (_velocity.magnitude < 0.3f)
        UseSets(_playerConfig.StandMotionSets);

      var difference = _velocity - target;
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
      MoveWithGravity(_mmCharacter.DeltaPosition);
      _mmCharacter.transform.rotation *= _mmCharacter.DeltaRotation;
      _mmCharacter.ApplyPose(_characterController.isGrounded);
      _playerCamera.Follow(_characterController.transform.position);
    }

    private void RotateCamera()
    {
      var sensitivity = _inputService.IsLookFromGamepad
        ? _playerConfig.StickLookSpeed * Time.deltaTime
        : _playerConfig.MouseSensitivity;
      
      _playerCamera.Rotate(_inputService.Look * sensitivity);
    }

    private void ResetSprintAfterStop()
    {
      var isStopped = _inputService.MoveVector == Vector2.zero && _velocity.magnitude < 0.3f;

      if (isStopped && !_isStopped)
        _isSprinting = false;

      _isStopped = isStopped;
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
      var start = _characterController.transform.position;
      var position = start;
      var time = 0f;
      var look = _look;

      for (var i = 0; i < times.Length; i++)
      {
        var step = times[i] - time;
        var before = velocity;

        var difference = before - target;
        difference *= Mathf.Pow(0.5f, step / _playerConfig.VelocityHalfLife);
        velocity = target + difference;

        position = WalkOnGround(position, (velocity + before) / 2 * step, ref velocity);
        time = times[i];
        
        if (velocity.magnitude > 0.3f && !_inputService.IsAiming)
          look = velocity.normalized;

        _trajectory[i].Position = new Vector2(position.x - start.x, position.z - start.z);
        _trajectory[i].Look = look;
      }
    }
    
    private Vector3 WalkOnGround(Vector3 position, Vector2 move, ref Vector2 velocity)
    {
      var parts = Mathf.CeilToInt(move.magnitude / _characterController.radius);

      for (var i = 0; i < parts; i++)
      {
        position = SlideAlongWalls(position, move / parts, ref velocity);

        if (FindGround(position, out var height))
          position.y = height;
      }

      return position;
    }

    private Vector3 SlideAlongWalls(Vector3 position, Vector2 move, ref Vector2 velocity)
    {
      var skin = _characterController.skinWidth;
      var radius = _characterController.radius;
      var bottom = Vector3.up * (radius + _characterController.stepOffset);
      var top = Vector3.up * (_characterController.height - radius);

      for (var i = 0; i < MaxWalls; i++)
      {
        var distance = move.magnitude;
        if (distance < 0.0001f)
          return position;

        var direction = new Vector3(move.x, 0, move.y) / distance;

        if (!Physics.CapsuleCast(position + bottom, position + top, radius, direction, out var hit, distance + skin, _playerConfig.ObstacleMask)
            || Vector3.Angle(hit.normal, Vector3.up) <= _characterController.slopeLimit)
          return position + direction * distance;

        var free = move / distance * Mathf.Max(0, hit.distance - skin);
        var normal = new Vector2(hit.normal.x, hit.normal.z).normalized;

        position += new Vector3(free.x, 0, free.y);

        if (Vector2.Angle(move, -normal) < 90 - _playerConfig.WallSlideAngle)
        {
          velocity = Vector2.zero;
          return position;
        }

        move = RemoveWallPart(move - free, normal);
        velocity = RemoveWallPart(velocity, normal);
      }

      return position;
    }

    private static Vector2 RemoveWallPart(Vector2 vector, Vector2 normal) =>
      vector - normal * Mathf.Min(0, Vector2.Dot(vector, normal));

    private void MoveWithGravity(Vector3 delta)
    {
      var reach = _characterController.stepOffset + new Vector2(delta.x, delta.z).magnitude;

      if (_characterController.isGrounded && HasGroundUnderCenter(_characterController.transform.position + delta, reach))
      {
        _fallSpeed = 0;
        _characterController.Move(delta + Vector3.down * reach);
        return;
      }

      var height = _characterController.transform.position.y;
      _fallSpeed += _playerConfig.Gravity * Time.deltaTime;

      var collision = _characterController.Move(delta + Vector3.up * (_fallSpeed * Time.deltaTime));
      if ((collision & CollisionFlags.Below) != 0)
        _fallSpeed = Mathf.Clamp((_characterController.transform.position.y - height) / Time.deltaTime, _fallSpeed, 0);
    }

    private bool HasGroundUnderCenter(Vector3 position, float reach) =>
      Physics.Raycast(position + Vector3.up * reach, Vector3.down, reach * 2, _playerConfig.ObstacleMask);

    private bool FindGround(Vector3 position, out float height)
    {
      var radius = _characterController.radius;
      var stepOffset = _characterController.stepOffset;
      var start = position + Vector3.up * (radius + stepOffset);
      var isFound = Physics.SphereCast(start, radius, Vector3.down, out var hit, stepOffset * 2, _playerConfig.ObstacleMask);

      height = start.y - radius - hit.distance;
      return isFound;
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
    }
  }
}