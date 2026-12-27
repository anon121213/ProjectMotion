using System;
using System.IO;
using MotionMatching.Bvh;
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
    private MotionDatabase _database;
    
    internal BvhData BvhData { get; private set; }
    internal quaternion RootHeading { get; private set; } = quaternion.identity;
    internal float3 RootPosition { get; private set; }
    internal ReadOnlySpan<float> TrajectoryTimes => _config.TrajectoryTimes;
    internal ReadOnlySpan<float3> Positions => _motionMatcher.Positions;
    internal ReadOnlySpan<float> FoundTrajectory => _motionMatcher.FoundTrajectory;
    internal ReadOnlySpan<float> StickTrajectory => _motionMatcher.StickTrajectory;
    
    private float2 _moveVelocity;
    
    public void Initialize()
    {
      var clips = new MotionClip[_config.MotionData.Length];

      for (var i = 0; i < _config.MotionData.Length; i++)
      {
        var text = File.ReadAllText(_config.MotionData[i].Path);
        BvhData = BvhParser.ParseBvh(text).ToUnityInPlace();
        clips[i] = new MotionClip(BvhData, _config.MotionData[i].FirstFrame, _config.MotionData[i].LastFrame);
      }
      _database = new MotionDatabase(clips, _config.JointNames, _config.HipsName, _config.TrajectoryTimes);
      _motionMatcher = new MotionMatcher(_database);
      _model.Initialize(BvhData.Names);
    }

    public void SetVelocity(Vector2 velocity) =>
      _moveVelocity = velocity;

    public void Tick()
    {
      _motionMatcher.Update(Time.deltaTime, _moveVelocity, RootHeading);
      RootPosition += _motionMatcher.DeltaPosition;
      RootHeading = math.mul(RootHeading, _motionMatcher.DeltaRotation);
      _model.SetPose(_motionMatcher.Rotations, _motionMatcher.Positions, RootPosition, RootHeading);
    }

    private void OnDestroy() => 
      _database?.Dispose();
  }
}