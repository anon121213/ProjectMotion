using System;
using System.IO;
using MotionMatching.Animation;
using MotionMatching.Bvh;
using MotionMatching.Features;
using MotionMatching.Search;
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
    private float3[] _positions;
    private float3[] _previousPositions;
    private quaternion[] _rotations;
    private quaternion[] _previousRotations;
    private float[] _trajectory;
    private float[] _features;
    private float[] _query;

    private float _time;
    private int _currentFrame;

    private FeatureExtractor _extractor;
    private FeatureDatabase _featureDatabase;

    private int _hipsIndex;
    private float _currentBuildTime;
    
    private float3 _rootPosition;
    private quaternion _rootHeading = quaternion.identity;

    private float2 _stickVelocity;

    private void Awake()
    {
      var text = File.ReadAllText(_filePath);
      _bvhData = BvhParser.ParseBvh(text).ToUnityInPlace();
      
      _positions = new float3[_bvhData.Parents.Length];
      _previousPositions = new float3[_bvhData.Parents.Length];
      _rotations = new quaternion[_bvhData.Parents.Length];
      _previousRotations = new quaternion[_bvhData.Parents.Length];
      _trajectory = new float[_trajectoryTimes.Length * FeatureExtractor.FeaturesPerTrajectory];

      _extractor = new FeatureExtractor(_bvhData, _jointNames, _hipsName, _trajectoryTimes);
      _featureDatabase = new FeatureDatabase(_extractor, _firstFrame, _lastFrame);
      
      _features = new float[_extractor.FeaturesCount];
      _query = new float[_extractor.FeaturesCount];
      
      _hipsIndex = Array.IndexOf(_bvhData.Names, _hipsName);
    }

    public void OnTrajectoryChange(float2 velocity)
    {
      _stickVelocity = velocity;
    }
    
    private void Update()
    {
      _time += Time.deltaTime;

      var passedFrames = (int)(_time / _bvhData.FrameTime);
      _currentFrame = _firstFrame + passedFrames;

      if (_currentFrame >= _bvhData.FrameCount || _currentFrame > _lastFrame)
      {
        _currentFrame = _firstFrame;
        _time = 0;
      }

      ForwardKinematics.ComputePose(_bvhData, _currentFrame, _positions, _rotations);
      ForwardKinematics.ComputePose(_bvhData, _currentFrame - 1, _previousPositions, _previousRotations);
      _extractor.Extract(_currentFrame, _features);
      
      var start = _extractor.HipsVelocityStart;
      var velocity = new float3(_features[start], 0, _features[start + 2]);
      _rootPosition += math.mul(_rootHeading, velocity) * Time.deltaTime;
      
      var forward = math.mul(CharacterSpace.GetHeading(_rotations[_hipsIndex]), new float3(0, 0, 1));
      var previousForward = math.mul(CharacterSpace.GetHeading(_previousRotations[_hipsIndex]), new float3(0, 0, 1));
      var angle = Vector3.SignedAngle(previousForward, forward, Vector3.up);
      var turnSpeed = angle / _bvhData.FrameTime;
      _rootHeading = math.mul(_rootHeading, quaternion.RotateY(math.radians(turnSpeed * Time.deltaTime)));
      
      var stick = new float3(_stickVelocity.x, 0, _stickVelocity.y);
      var localStick = CharacterSpace.GetLocalDirection(stick, _rootHeading).xz;
      var look = math.normalizesafe(localStick, new float2(0, 1));
      DesiredTrajectory.Write(localStick, look, _trajectoryTimes, _trajectory);
      
      _currentBuildTime += Time.deltaTime;

      if (_currentBuildTime >= 0.1f)
      {
        MotionSearch.BuildQuery(_featureDatabase, _currentFrame - _firstFrame, _extractor.TrajectoryStart, _trajectory, _query);
        var best = MotionSearch.FindBest(_featureDatabase, _query);
        _time = best * _bvhData.FrameTime;
        _currentBuildTime = 0;
      }

      DrawTrajectory(_features.AsSpan(_extractor.TrajectoryStart), Color.yellow);
      DrawTrajectory(_trajectory, Color.deepPink);

      DrawActor();
    }

    private void DrawActor()
    {
      var hips = _positions[_hipsIndex];
      hips.y = 0;
      var heading = CharacterSpace.GetHeading(_rotations[_hipsIndex]);
      
      for (var i = 0; i < _positions.Length; i++)
      {
        if (_bvhData.Parents[i] == -1)
          continue;
        
        var color = Color.green;

        if (_bvhData.Names[i].Contains("right", StringComparison.OrdinalIgnoreCase))
          color = Color.red;
        else if (_bvhData.Names[i].Contains("left", StringComparison.OrdinalIgnoreCase))
          color = Color.blue;

        var local = CharacterSpace.GetLocalPosition(_positions[i], hips, heading);
        var world = CharacterSpace.GetWorldPosition(local, _rootPosition, _rootHeading);
        
        var nextLocal = CharacterSpace.GetLocalPosition(_positions[_bvhData.Parents[i]], hips, heading);
        var nextWorld = CharacterSpace.GetWorldPosition(nextLocal, _rootPosition, _rootHeading);
        
        Debug.DrawLine(world, nextWorld, color);
      }
    }
    
    private void DrawTrajectory(Span<float> trajectory, Color color)
    {
      float3 lastPosition = _positions[_hipsIndex];
      lastPosition.y = 0;
      for (int i = 0; i < _trajectoryTimes.Length; i++)
      {
        var start = i * FeatureExtractor.FeaturesPerTrajectory;
        var heading = CharacterSpace.GetHeading(_rotations[_hipsIndex]);
        var point = new float3(trajectory[start], 0, trajectory[start + 1]);
        var worldPoint = CharacterSpace.GetWorldPosition(point, _positions[_hipsIndex], heading);
        worldPoint.y = 0;
        Debug.DrawLine(lastPosition, worldPoint, color);
        lastPosition = worldPoint;
      }
    }
  }
}