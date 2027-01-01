using System;
using MotionMatching.Animation;
using MotionMatching.Databases;
using MotionMatching.Features;
using Unity.Mathematics;
using UnityEngine;

namespace MotionMatching.Characters
{
  public sealed class MotionMatchingCharacter : MonoBehaviour
  {
    [SerializeField] private CharacterModel _model;
    [SerializeField] private MMCharacterConfig _config;
    [SerializeField] private LayerMask _groundMask;
    [SerializeField] private float _groundReach = 0.6f;

    private readonly StepSmoother _rightStep = new();
    private readonly StepSmoother _leftStep = new();
    
    private MotionMatcher _motionMatcher;
    private MotionDatabase _dataBase;
    private Leg _leftLeg;
    private Leg _rightLeg;
    private float3[] _positions;
    private quaternion[] _rotations;
    
    internal ReadOnlySpan<float3> Positions => _positions;
    internal ReadOnlySpan<float> FoundTrajectory => _motionMatcher.FoundTrajectory;
    internal ReadOnlySpan<float> StickTrajectory => _motionMatcher.StickTrajectory;
    internal ReadOnlySpan<string> Names => _dataBase.Clips[0].Data.Names;
    internal ReadOnlySpan<int> Parents => _dataBase.Clips[0].Data.Parents;
    internal float3 RootPosition => transform.position;
    internal quaternion RootHeading => transform.rotation;
    
    public float3 DeltaPosition => _motionMatcher.DeltaPosition;
    public quaternion DeltaRotation => _motionMatcher.DeltaRotation;
    
    public ReadOnlySpan<float> TrajectoryTimes => _config.TrajectoryTimes;

    public void Initialize(MotionLibrary library)
    {
      transform.rotation = CharacterSpace.GetHeading(transform.rotation);
      
      _dataBase = library.Get(_config);
      _leftLeg = new Leg(Parents, _dataBase.LeftToesIndex);
      _rightLeg = new Leg(Parents, _dataBase.RightToesIndex);
      _positions = new float3[Parents.Length];
      _rotations = new quaternion[Parents.Length];
      _motionMatcher = new MotionMatcher(_dataBase);
      _model.Initialize(_dataBase.Clips[0].Data.Names);
    }

    public void Tick(ReadOnlySpan<TrajectoryPoint> trajectory) => 
      _motionMatcher.Update(Time.deltaTime, trajectory, RootHeading);

    public void ApplyPose(bool isGrounded)
    {
      _motionMatcher.Positions.CopyTo(_positions);
      _motionMatcher.Rotations.CopyTo(_rotations);
      
      var rightToes = _rightLeg.GetToes(_positions, RootPosition, RootHeading, _motionMatcher.IsRightFootStanding, Time.deltaTime);
      var rightHeight = GetLift(rightToes, isGrounded, out var rightNormal);
      var rightLift = LookAhead(_rightLeg, rightToes, rightHeight, rightNormal, isGrounded, _motionMatcher.IsRightFootStanding);
      rightHeight = SmoothLift(_rightStep, rightToes, rightLift, isGrounded);
      
      var leftToes = _leftLeg.GetToes(_positions, RootPosition, RootHeading, _motionMatcher.IsLeftFootStanding, Time.deltaTime);
      var leftHeight = GetLift(leftToes, isGrounded, out var leftNormal);
      var leftLift = LookAhead(_leftLeg, leftToes, leftHeight, leftNormal, isGrounded, _motionMatcher.IsLeftFootStanding);
      leftHeight = SmoothLift(_leftStep, leftToes, leftLift, isGrounded);
      
      var rightDifference = _rightLeg.AimAnkle(_positions, RootHeading, rightHeight, rightNormal);
      var leftDifference = _leftLeg.AimAnkle(_positions, RootHeading, leftHeight, leftNormal);
      
      var lowestLift = math.min(0, math.min(leftDifference, rightDifference));
      lowestLift = math.max(lowestLift, -0.4f);
      
      for (var i = 0; i < _positions.Length; i++)
        _positions[i].y += lowestLift;

      _rightLeg.Place(_positions, _rotations);
      _leftLeg.Place(_positions, _rotations);
      
      _model.SetPose(_positions, _rotations, RootPosition, RootHeading);
    }

    public void AllowSets(MotionSet[] sets)
    {
      Span<int> indexes = stackalloc int[sets.Length];

      for (var i = 0; i < sets.Length; i++)
      {
        var index = Array.IndexOf(_config.MotionSets, sets[i]);
        if (index == -1)
          throw new Exception($"Motion set {sets[i].name} is not found.");
        
        indexes[i] = index;
      }
      
      _motionMatcher.AllowSets(indexes);
    }

    private float GetLift(float3 toes, bool isGrounded, out float3 normal)
    {
      normal = Vector3.up;

      if (!isGrounded)
        return 0;

      var start = new Vector3(toes.x, RootPosition.y + _groundReach, toes.z);
      if (!Physics.Raycast(start, Vector3.down, out var hit, _groundReach * 2, _groundMask))
        return 0;

      normal = hit.normal;
      return hit.point.y - RootPosition.y;
    }
    
    private float SmoothLift(StepSmoother step, float3 toes, float lift, bool isGrounded)
    {
      var ground = new float3(toes.x, RootPosition.y + lift, toes.z);
      return step.GetHeight(ground, isGrounded, Time.deltaTime) - RootPosition.y;
    }
    
    private float LookAhead(Leg leg, float3 toes, float lift, float3 normal, bool isGrounded, bool isStanding)
    {
      if (isStanding || normal.y < 0.99f)
        return lift;

      var ahead = toes + leg.Velocity * 0.1f;
      var aheadLift = GetLift(ahead, isGrounded, out _);

      return math.max(aheadLift, lift);
    }
  }
}