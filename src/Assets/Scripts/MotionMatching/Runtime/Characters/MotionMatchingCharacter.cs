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

    public void ApplyPose()
    {
      _motionMatcher.Positions.CopyTo(_positions);
      _motionMatcher.Rotations.CopyTo(_rotations);
      _rightLeg.Place(_positions, _rotations, RootPosition, RootHeading, _motionMatcher.IsRightFootStanding, Time.deltaTime);
      _leftLeg.Place(_positions, _rotations, RootPosition, RootHeading, _motionMatcher.IsLeftFootStanding, Time.deltaTime);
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
  }
}