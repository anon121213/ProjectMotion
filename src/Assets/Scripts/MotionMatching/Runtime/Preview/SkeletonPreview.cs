using System;
using System.IO;
using MotionMatching.Bvh;
using MotionMatching.Features;
using Unity.Mathematics;
using UnityEngine;

namespace MotionMatching.Preview
{
  public sealed class SkeletonPreview : MonoBehaviour
  {
    [SerializeField] private MotionsData[] _motionsData;

    [SerializeField] private string[] _jointNames = { "LeftAnkle", "RightAnkle" };
    [SerializeField] private string _hipsName = "Hips";
    [SerializeField] private float[] _trajectoryTimes = {0.2f, 0.4f, 0.6f};
    [SerializeField] private CharacterModel _model;
    
    private BvhData _bvhData;
    private float2 _stickVelocity;
    private float3 _rootPosition;
    private quaternion _rootHeading = quaternion.identity;
    private MotionClip[] _clips;
    
    private MotionMatcher _motionMatcher;

    private void Awake()
    {
      _clips = new MotionClip[_motionsData.Length];
      
      for (int i = 0; i < _motionsData.Length; i++)
      {
        var text = File.ReadAllText(_motionsData[i].Path);
        _bvhData = BvhParser.ParseBvh(text).ToUnityInPlace();
        _clips[i] = new MotionClip(_bvhData, _motionsData[i].FirstFrame, _motionsData[i].LastFrame);
      }

      _motionMatcher = new MotionMatcher(_clips, _trajectoryTimes, _jointNames, _hipsName);
      _model.Initialize(_bvhData.Names);
    }

    public void OnTrajectoryChange(float2 velocity)
    {
      _stickVelocity = velocity;
    }
    
    private void Update()
    {
      _motionMatcher.Update(Time.deltaTime, _stickVelocity, _rootHeading);
      _rootPosition += _motionMatcher.DeltaPosition;
      _rootHeading = math.mul(_rootHeading, _motionMatcher.DeltaRotation);

      DrawTrajectory(_motionMatcher.FoundTrajectory, Color.yellow);
      DrawTrajectory(_motionMatcher.StickTrajectory, Color.deepPink);

      DrawActor();
      _model.SetPose(_motionMatcher.Rotations, _motionMatcher.Positions, _rootPosition, _rootHeading);
    }

    private void DrawActor()
    {
      var positions = _motionMatcher.Positions;
      
      for (var i = 0; i < positions.Length; i++)
      {
        if (_bvhData.Parents[i] == -1)
          continue;
        
        var color = Color.green;

        if (_bvhData.Names[i].Contains("right", StringComparison.OrdinalIgnoreCase))
          color = Color.red;
        else if (_bvhData.Names[i].Contains("left", StringComparison.OrdinalIgnoreCase))
          color = Color.blue;

        var world = CharacterSpace.GetWorldPosition(positions[i], _rootPosition, _rootHeading);
        var nextWorld = CharacterSpace.GetWorldPosition(positions[_bvhData.Parents[i]], _rootPosition, _rootHeading);
        
        Debug.DrawLine(world, nextWorld, color);
      }
    }
    
    private void DrawTrajectory(ReadOnlySpan<float> trajectory, Color color)
    {
      float3 lastPosition = _rootPosition;
      lastPosition.y = 0;
      for (int i = 0; i < _trajectoryTimes.Length; i++)
      {
        var start = i * FeatureExtractor.FeaturesPerTrajectory;
        var point = new float3(trajectory[start], 0, trajectory[start + 1]);
        var worldPoint = CharacterSpace.GetWorldPosition(point, _rootPosition, _rootHeading);
        worldPoint.y = 0;
        Debug.DrawLine(lastPosition, worldPoint, color);
        lastPosition = worldPoint;
      }
    }

    private void OnDestroy() => 
      _motionMatcher?.Dispose();

    [Serializable]
    private struct MotionsData
    {
      [field: SerializeField] public string Path { get; private set; }
      [field: SerializeField] public int FirstFrame { get; private set; }
      [field: SerializeField] public int LastFrame { get; private set; }
    }
  }
}