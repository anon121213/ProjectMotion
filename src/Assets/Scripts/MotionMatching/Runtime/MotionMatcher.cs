using System;
using MotionMatching.Animation;
using MotionMatching.Bvh;
using MotionMatching.Features;
using MotionMatching.Search;
using Unity.Mathematics;

namespace MotionMatching
{
  public sealed class MotionMatcher
  {
    private const float SearchInterval = 0.1f;
    private const float OffsetHalfLife = 0.1f;
    
    private readonly int _firstFrame;
    private readonly int _lastFrame;
    private readonly float[] _trajectoryTimes;

    private readonly BvhData _bvhData;
    private readonly float3[] _localPositions;
    
    private readonly float3[] _positions;
    private readonly float3[] _previousPositions;
    private readonly float3[] _differences;
    private readonly quaternion[] _rotations;
    private readonly quaternion[] _previousRotations;
    private readonly float[] _trajectory;
    private readonly float[] _features;
    private readonly float[] _query;
    
    private readonly FeatureExtractor _extractor;
    private readonly FeatureDatabase _featureDatabase;
    
    private readonly int _hipsIndex;
    private float _currentBuildTime;
    private float _time;
    private int _currentFrame;

    private bool _clipRewound;
    
    public float3 DeltaPosition { get; private set; }
    public quaternion DeltaRotation { get; private set; }
    
    public ReadOnlySpan<float3> Positions => _localPositions;
    public ReadOnlySpan<float> FoundTrajectory => _features.AsSpan(_extractor.TrajectoryStart);
    public ReadOnlySpan<float> StickTrajectory => _trajectory;

    public MotionMatcher(BvhData bvhData, int firstFrame, int lastFrame, float[] trajectoryTimes, string[] jointNames, string hipsName)
    {
      _bvhData = bvhData;
      _firstFrame = firstFrame;
      _lastFrame = lastFrame;
      _trajectoryTimes = trajectoryTimes;

      _positions = new float3[_bvhData.Parents.Length];
      _previousPositions = new float3[_bvhData.Parents.Length];
      _rotations = new quaternion[_bvhData.Parents.Length];
      _previousRotations = new quaternion[_bvhData.Parents.Length];
      _localPositions = new float3[_bvhData.Parents.Length];
      _differences = new float3[_bvhData.Parents.Length];
      _trajectory = new float[_trajectoryTimes.Length * FeatureExtractor.FeaturesPerTrajectory];
      
      _extractor = new FeatureExtractor(_bvhData, jointNames, hipsName, _trajectoryTimes);
      _featureDatabase = new FeatureDatabase(_extractor, _firstFrame, _lastFrame);
      
      _features = new float[_extractor.FeaturesCount];
      _query = new float[_extractor.FeaturesCount];
      
      _hipsIndex = Array.IndexOf(_bvhData.Names, hipsName);
    }

    public void Update(float deltaTime, float2 velocity, quaternion heading)
    {
      _time += deltaTime;

      var passedFrames = (int)(_time / _bvhData.FrameTime);
      _currentFrame = _firstFrame + passedFrames;

      if (_currentFrame >= _bvhData.FrameCount || _currentFrame > _lastFrame)
      {
        _currentFrame = _firstFrame;
        _time = 0;
        _clipRewound = true;
      }

      ForwardKinematics.ComputePose(_bvhData, _currentFrame, _positions, _rotations);
      ForwardKinematics.ComputePose(_bvhData, _currentFrame - 1, _previousPositions, _previousRotations);
      _extractor.Extract(_currentFrame, _features);

      var hips = _positions[_hipsIndex];
      hips.y = 0;
      var clipHeading = CharacterSpace.GetHeading(_rotations[_hipsIndex]);

      var keep = math.pow(0.5f, deltaTime / OffsetHalfLife);
      
      for (var i = 0; i < _positions.Length; i++)
      {
        var clip = CharacterSpace.GetLocalPosition(_positions[i], hips, clipHeading);

        if (_clipRewound)
          _differences[i] = _localPositions[i] - clip;
        else
          _differences[i] *= keep;
        
        _localPositions[i] = clip + _differences[i];
      }
      
      _clipRewound = false;
      
      var start = _extractor.HipsVelocityStart;
      var localVelocity = new float3(_features[start], 0, _features[start + 2]);
      DeltaPosition = math.mul(heading, localVelocity) * deltaTime;
      
      var previousHeading = CharacterSpace.GetHeading(_previousRotations[_hipsIndex]);
      var forward = math.mul(clipHeading, new float3(0, 0, 1));
      var turned = CharacterSpace.GetLocalDirection(forward, previousHeading);
      var angle = math.atan2(turned.x, turned.z);
      var turnSpeed = angle / _bvhData.FrameTime;
      DeltaRotation = quaternion.RotateY(turnSpeed * deltaTime);
      
      var stick = new float3(velocity.x, 0, velocity.y);
      var localStick = CharacterSpace.GetLocalDirection(stick, heading).xz;
      var look = math.normalizesafe(localStick, new float2(0, 1));
      DesiredTrajectory.Write(localStick, look, _trajectoryTimes, _trajectory);
      
      _currentBuildTime += deltaTime;

      if (_currentBuildTime >= SearchInterval)
      {
        MotionSearch.BuildQuery(_featureDatabase, _currentFrame - _firstFrame, _extractor.TrajectoryStart, _trajectory, _query);
        var best = MotionSearch.FindBest(_featureDatabase, _query);
        _time = best * _bvhData.FrameTime;
        _clipRewound = true;
        _currentBuildTime = 0;
      }
    }
  }
}