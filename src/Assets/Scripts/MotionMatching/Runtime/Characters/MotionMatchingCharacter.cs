using System;
using System.IO;
using MotionMatching.Bvh;
using MotionMatching.Features;
using MotionMatching.Preview;
using Unity.Mathematics;
using UnityEngine;

namespace MotionMatching.Characters
{
  public sealed class MotionMatchingCharacter : MonoBehaviour
  {
    [SerializeField] private MotionsData[] _motionsData;
    [SerializeField] private string[] _jointNames = { "LeftAnkle", "RightAnkle" };
    [SerializeField] private string _hipsName = "Hips";
    [SerializeField] private float[] _trajectoryTimes = {0.2f, 0.4f, 0.6f};
    [SerializeField] private CharacterModel _model;

    private MotionMatcher _motionMatcher;
    internal BvhData BvhData { get; private set; }
    internal quaternion RootHeading { get; private set; } = quaternion.identity;
    internal float3 RootPosition { get; private set; }
    internal ReadOnlySpan<float> TrajectoryTimes => _trajectoryTimes;
    internal ReadOnlySpan<float3> Positions => _motionMatcher.Positions;
    internal ReadOnlySpan<float> FoundTrajectory => _motionMatcher.FoundTrajectory;
    internal ReadOnlySpan<float> StickTrajectory => _motionMatcher.StickTrajectory;
    
    private float2 _moveVelocity;
    
    public void Initialize()
    {
      var clips = new MotionClip[_motionsData.Length];

      for (var i = 0; i < _motionsData.Length; i++)
      {
        var text = File.ReadAllText(_motionsData[i].Path);
        BvhData = BvhParser.ParseBvh(text).ToUnityInPlace();
        clips[i] = new MotionClip(BvhData, _motionsData[i].FirstFrame, _motionsData[i].LastFrame);
      }

      _motionMatcher = new MotionMatcher(clips, _trajectoryTimes, _jointNames, _hipsName);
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
      _motionMatcher.Dispose();
  }
}