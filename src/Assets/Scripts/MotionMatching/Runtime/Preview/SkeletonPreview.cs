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
    [SerializeField] private string _filePath = "../Data/100STYLE/Neutral/Neutral_FW.bvh";

    [SerializeField] private string[] _jointNames = { "LeftAnkle", "RightAnkle" };
    [SerializeField] private string _hipsName = "Hips";
    [SerializeField] private float[] _trajectoryTimes = {0.2f, 0.4f, 0.6f};
    
    [SerializeField] private int _firstFrame = 327;
    [SerializeField] private int _lastFrame = 7445;
    
    private BvhData _bvhData;
    private float2 _stickVelocity;
    private float3 _rootPosition;
    private quaternion _rootHeading = quaternion.identity;
    
    private MotionMatcher _motionMatcher;

    private void Awake()
    {
      var text = File.ReadAllText(_filePath);
      _bvhData = BvhParser.ParseBvh(text).ToUnityInPlace();

      _motionMatcher = new MotionMatcher(_bvhData, _firstFrame, _lastFrame, _trajectoryTimes, _jointNames, _hipsName);
      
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
  }
}