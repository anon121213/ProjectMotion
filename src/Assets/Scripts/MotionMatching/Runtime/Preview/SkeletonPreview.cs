using System;
using System.IO;
using MotionMatching.Animation;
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
    private float3[] _positions;
    private quaternion[] _rotations;

    private float _time;
    private int _currentFrame;
    private float[] _features;

    private FeatureExtractor _extractor;

    private int _hipsIndex;
    
    private void Awake()
    {
      var text = File.ReadAllText(_filePath);
      _bvhData = BvhParser.ParseBvh(text).ToUnityInPlace();
      _positions = new float3[_bvhData.Parents.Length];
      _rotations = new quaternion[_bvhData.Parents.Length];

      _extractor = new FeatureExtractor(_bvhData, _jointNames, _hipsName, _trajectoryTimes);
      _features = new float[_extractor.FeaturesCount];
      
      _hipsIndex = Array.IndexOf(_bvhData.Names, _hipsName);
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
      _extractor.Extract(_currentFrame, _features);

      float3 lastPosition = _positions[_hipsIndex];
      lastPosition.y = 0;
      for (int i = 0; i < _trajectoryTimes.Length; i++)
      {
        var start = _extractor.TrajectoryStart + i * FeatureExtractor.FeaturesPerTrajectory;
        var heading = CharacterSpace.GetHeading(_rotations[_hipsIndex]);
        var point = new float3(_features[start], 0, _features[start + 1]);
        var worldPoint = CharacterSpace.GetWorldPosition(point, _positions[_hipsIndex], heading);
        worldPoint.y = 0;
        Debug.DrawLine(lastPosition, worldPoint, Color.yellow);
        lastPosition = worldPoint;
      }

      for (var i = 0; i < _positions.Length; i++)
      {
        if (_bvhData.Parents[i] == -1)
          continue;
        
        var color = Color.green;

        if (_bvhData.Names[i].Contains("right", StringComparison.OrdinalIgnoreCase))
          color = Color.red;
        else if (_bvhData.Names[i].Contains("left", StringComparison.OrdinalIgnoreCase))
          color = Color.blue;
          
        Debug.DrawLine(_positions[i], _positions[_bvhData.Parents[i]], color);
      }
    }
  }
}