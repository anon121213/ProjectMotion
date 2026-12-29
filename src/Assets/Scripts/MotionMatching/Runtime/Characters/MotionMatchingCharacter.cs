using System;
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
    
    internal quaternion RootHeading { get; private set; } = quaternion.identity;
    internal float3 RootPosition { get; private set; }
    internal ReadOnlySpan<float3> Positions => _motionMatcher.Positions;
    internal ReadOnlySpan<float> FoundTrajectory => _motionMatcher.FoundTrajectory;
    internal ReadOnlySpan<float> StickTrajectory => _motionMatcher.StickTrajectory;
    internal ReadOnlySpan<string> Names => _dataBase.Clips[0].Data.Names;
    internal ReadOnlySpan<int> Parents => _dataBase.Clips[0].Data.Parents;
    
    public ReadOnlySpan<float> TrajectoryTimes => _config.TrajectoryTimes;

    public void Initialize(MotionLibrary library)
    {
      _dataBase = library.Get(_config);
      _motionMatcher = new MotionMatcher(_dataBase);
      _model.Initialize(_dataBase.Clips[0].Data.Names);
    }

    public void Tick(ReadOnlySpan<TrajectoryPoint> trajectory)
    {
      _motionMatcher.Update(Time.deltaTime, trajectory, RootHeading);
      RootPosition += _motionMatcher.DeltaPosition;
      RootHeading = math.mul(RootHeading, _motionMatcher.DeltaRotation);
      transform.SetPositionAndRotation(RootPosition, RootHeading);
      _model.SetPose(_motionMatcher.Rotations, _motionMatcher.Positions, RootPosition, RootHeading);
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