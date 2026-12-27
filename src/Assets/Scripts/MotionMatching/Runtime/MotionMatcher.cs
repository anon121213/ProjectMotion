using System;
using MotionMatching.Animation;
using MotionMatching.Bvh;
using MotionMatching.Features;
using MotionMatching.Search;
using Unity.Mathematics;

namespace MotionMatching
{
  internal sealed class MotionMatcher : IDisposable
  {
    private const float SearchInterval = 0.1f;
    private const float OffsetHalfLife = 0.1f;
    private const float TrajectoryWeight = 2f;
    private const float SkipFrameTimeDifference = 0.2f;
    private const float RecentlyPlayedTime = 0.5f;
    private const float SwitchThreshold = 1.3f;
    
    private readonly float[] _trajectoryTimes;

    private BvhData _bvhData;
    
    private readonly float3[] _positions;
    private readonly float3[] _previousPositions;
    private readonly float3[] _nextPositions;
    private readonly float3[] _screenPositions;
    private readonly float3[] _differences;
    private readonly float3[] _differenceSpeeds;
    private readonly float3[] _screenSpeeds;
    private readonly quaternion[] _rotations;
    private readonly quaternion[] _previousRotations;
    private readonly quaternion[] _nextRotations;
    private readonly quaternion[] _screenRotations;
    private readonly quaternion[] _screenWorldRotations;
    private readonly float[] _trajectory;
    private readonly float[] _features;
    private readonly float[] _query;
    private readonly float[] _playedAt;
    
    private readonly FeatureExtractor[] _extractors;
    private readonly FeatureDatabase _featureDatabase;
    
    private readonly int _hipsIndex;
    private float _timeSinceSearch;
    private float _time;
    private float _screenHeight;
    private float _heightDifference;
    private float _heightDifferenceSpeed;
    private float _screenHeightSpeed;
    private float _frameFraction;
    private float _clock;
    private int _firstFrame;
    private int _lastFrame;
    private int _currentFrame;
    private int _clipIndex;

    private FeatureExtractor _extractor;
    private readonly MotionClips _motionClips;
    private readonly MotionClip[] _clips;

    public float3 DeltaPosition { get; private set; }
    public quaternion DeltaRotation { get; private set; }
    
    public ReadOnlySpan<float3> Positions => _screenPositions;
    public ReadOnlySpan<quaternion> Rotations => _screenWorldRotations;
    public ReadOnlySpan<float> FoundTrajectory => _features.AsSpan(_extractor.TrajectoryStart);
    public ReadOnlySpan<float> StickTrajectory => _trajectory;

    public MotionMatcher(BvhData bvhData, int firstFrame, int lastFrame, float[] trajectoryTimes, string[] jointNames, string hipsName)
      : this(new[] { new MotionClip(bvhData, firstFrame, lastFrame) }, trajectoryTimes, jointNames, hipsName)
    {
    }
    
    public MotionMatcher(MotionClip[] clips, float[] trajectoryTimes, string[] jointNames, string hipsName)
    {
      _clips = clips;
      _bvhData = clips[0].Data;
      _firstFrame = clips[0].FirstFrame;
      _lastFrame = clips[0].LastFrame;
      _trajectoryTimes = trajectoryTimes;
      _motionClips = new MotionClips(clips);

      _positions = new float3[_bvhData.Parents.Length];
      _previousPositions = new float3[_bvhData.Parents.Length];
      _nextPositions = new float3[_bvhData.Parents.Length];
      _screenPositions = new float3[_bvhData.Parents.Length];
      _differences = new float3[_bvhData.Parents.Length];
      _differenceSpeeds = new float3[_bvhData.Parents.Length];
      _screenSpeeds = new float3[_bvhData.Parents.Length];
      _rotations = new quaternion[_bvhData.Parents.Length];
      _previousRotations = new quaternion[_bvhData.Parents.Length];
      _nextRotations = new quaternion[_bvhData.Parents.Length];
      _screenRotations = new quaternion[_bvhData.Parents.Length];
      _screenWorldRotations = new quaternion[_bvhData.Parents.Length];
      _trajectory = new float[_trajectoryTimes.Length * FeatureExtractor.FeaturesPerTrajectory];
      _extractors = new FeatureExtractor[clips.Length];
      
      for (var i = 0; i < clips.Length; i++) 
        _extractors[i] = new FeatureExtractor(clips[i].Data, jointNames, hipsName, _trajectoryTimes);

      _extractor = _extractors[0];
      _featureDatabase = new FeatureDatabase(_extractors, _motionClips, TrajectoryWeight);
      
      _features = new float[_extractors[0].FeaturesCount];
      _query = new float[_extractors[0].FeaturesCount];
      _playedAt = new float[_featureDatabase.RowCount];

      for (var i = 0; i < _screenRotations.Length; i++)
        _screenRotations[i] = quaternion.identity;

      for (var i = 0; i < _playedAt.Length; i++) 
        _playedAt[i] = float.MinValue;
      
      _hipsIndex = Array.IndexOf(_bvhData.Names, hipsName);
    }

    public void Update(float deltaTime, float2 velocity, quaternion heading)
    {
      AdvanceClip(deltaTime);
      RememberPlayed(deltaTime);
      
      var clipHeading = ReadClipPose(_currentFrame, _positions, _rotations);
      ReadClipPose(math.min(_currentFrame + 1, _lastFrame), _nextPositions, _nextRotations);
        
      SmoothPose(deltaTime);
      
      _extractor.Extract(_currentFrame, _features);

      CalculateDeltaPosition(deltaTime, heading);
      CalculateDeltaRotation(deltaTime, clipHeading);
      
      WriteStickTrajectory(velocity, heading);

      SearchFrame(deltaTime);
    }

    private void UseClip(int clipIndex)
    {
      _clipIndex = clipIndex;
      _bvhData = _clips[clipIndex].Data;
      _firstFrame = _clips[clipIndex].FirstFrame;
      _lastFrame = _clips[clipIndex].LastFrame;
      _extractor = _extractors[clipIndex];
    }

    private void AdvanceClip(float deltaTime)
    {
      _time += deltaTime;

      var passedFrames = (int)(_time / _bvhData.FrameTime);
      _frameFraction = (_time / _bvhData.FrameTime) - passedFrames;
      _currentFrame = _firstFrame + passedFrames;

      if (_currentFrame >= _bvhData.FrameCount || _currentFrame > _lastFrame)
      {
        _currentFrame = _firstFrame;
        _time = 0;
        _frameFraction = 0;
        StartTransition(_firstFrame);
      }
    }

    private void SmoothPose(float deltaTime)
    {
      for (var i = 0; i < _rotations.Length; i++)
      {
        var clip = math.slerp(_rotations[i], _nextRotations[i], _frameFraction);
        DampJointDifference(i, deltaTime);
        _screenSpeeds[i] = _differenceSpeeds[i] + GetClipJointSpeed(i);
        _screenRotations[i] = math.mul(RotationVector.ToQuaternion(_differences[i]), clip);
        _rotations[i] = _screenRotations[i];
      }

      DampHeightDifference(deltaTime);
      _screenHeightSpeed = _heightDifferenceSpeed + GetClipHeightSpeed();
      _positions[_hipsIndex].y = math.lerp(_positions[_hipsIndex].y, _nextPositions[_hipsIndex].y, _frameFraction) + _heightDifference;
      _screenHeight = _positions[_hipsIndex].y;

      ForwardKinematics.LocalToWorld(_bvhData.Parents, _positions, _rotations);
      
      for (var i = 0; i < _positions.Length; i++) 
        _screenPositions[i] = _positions[i];
      
      for (var i = 0; i < _rotations.Length; i++) 
        _screenWorldRotations[i] = _rotations[i];
    }

    private void CalculateDeltaPosition(float deltaTime, quaternion heading)
    {
      var start = _extractor.HipsVelocityStart;
      var localVelocity = new float3(_features[start], 0, _features[start + 2]);
      DeltaPosition = math.mul(heading, localVelocity) * deltaTime;
    }

    private void CalculateDeltaRotation(float deltaTime, quaternion clipHeading)
    {
      ForwardKinematics.ComputePose(_bvhData, _currentFrame - 1, _previousPositions, _previousRotations);
      var previousHeading = CharacterSpace.GetHeading(_previousRotations[_hipsIndex]);
      var forward = math.mul(clipHeading, new float3(0, 0, 1));
      var turned = CharacterSpace.GetLocalDirection(forward, previousHeading);
      var angle = math.atan2(turned.x, turned.z);
      var turnSpeed = angle / _bvhData.FrameTime;
      DeltaRotation = quaternion.RotateY(turnSpeed * deltaTime);
    }
    
    private void WriteStickTrajectory(float2 velocity, quaternion heading)
    {
      var stick = new float3(velocity.x, 0, velocity.y);
      var localStick = CharacterSpace.GetLocalDirection(stick, heading).xz;
      var look = math.normalizesafe(localStick, new float2(0, 1));
      DesiredTrajectory.Write(localStick, look, _trajectoryTimes, _trajectory);
    }
    
    private void SearchFrame(float deltaTime)
    {
      _timeSinceSearch += deltaTime;
      
      if (_timeSinceSearch < SearchInterval) 
        return;

      var row = _motionClips.GetRow(_clipIndex, _currentFrame);
      MotionSearch.BuildQuery(_featureDatabase, row, _extractor.TrajectoryStart, _trajectory, _query);
      var best = MotionSearch.FindBest(_featureDatabase, _query, _playedAt, _clock - RecentlyPlayedTime);
      
      if (best < 0)
      {
        _timeSinceSearch = 0;
        return;
      }
      
      var cost = MotionSearch.GetCost(_query, _featureDatabase.GetRow(row));
      var bestCost = MotionSearch.GetCost(_query, _featureDatabase.GetRow(best));

      if (cost <= bestCost * SwitchThreshold)
      {
        _timeSinceSearch = 0; 
        return;
      }
      
      var found = _motionClips.GetClipData(best);
      
      if (found.Clip == _clipIndex && math.abs((found.Frame - _currentFrame) * _bvhData.FrameTime) < SkipFrameTimeDifference)
      {
        _timeSinceSearch = 0;
        return;
      }
      
      UseClip(found.Clip);
      _time = (found.Frame - _firstFrame) * _bvhData.FrameTime;
      StartTransition(found.Frame);
      _timeSinceSearch = 0;
    }
    
    private void StartTransition(int frame)
    {
      ReadClipPose(frame, _positions, _rotations);
      ReadClipPose(math.min(frame + 1, _lastFrame), _nextPositions, _nextRotations);

      for (var i = 0; i < _rotations.Length; i++)
      {
        _differenceSpeeds[i] = _screenSpeeds[i] - GetClipJointSpeed(i);
        _differences[i] = RotationVector.FromQuaternion(math.mul(_screenRotations[i], math.inverse(_rotations[i])));
      } 
      
      _heightDifference = _screenHeight - _positions[_hipsIndex].y;
      _heightDifferenceSpeed = _screenHeightSpeed - GetClipHeightSpeed();
    }
    
    private quaternion ReadClipPose(int frame, float3[] positions, quaternion[] rotations)
    {
      ForwardKinematics.ReadLocalPose(_bvhData, frame, positions, rotations);
      
      var clipHeading = CharacterSpace.GetHeading(rotations[_hipsIndex]);
      rotations[_hipsIndex] = math.mul(math.inverse(clipHeading), rotations[_hipsIndex]);
      positions[_hipsIndex].x = 0;
      positions[_hipsIndex].z = 0;

      return clipHeading;
    }

    private void RememberPlayed(float deltaTime)
    {
      _clock += deltaTime;
      var startFrame = math.max(_currentFrame - (int)math.round(SkipFrameTimeDifference / _bvhData.FrameTime), _firstFrame);

      for (var frame = startFrame; frame <= _currentFrame; frame++) 
        _playedAt[_motionClips.GetRow(_clipIndex, frame)] = _clock;
    }

    private void DampHeightDifference(float deltaTime)
    {
      const float force = 2 * math.LN2 / OffsetHalfLife;
      var remainder = math.exp(-force * deltaTime);
      var impulse = _heightDifferenceSpeed + _heightDifference * force;

      _heightDifference = remainder * (_heightDifference + impulse * deltaTime);
      _heightDifferenceSpeed = remainder * (_heightDifferenceSpeed - impulse * force * deltaTime);
    }

    private void DampJointDifference(int joint, float deltaTime)
    {
      const float force = 2 * math.LN2 / OffsetHalfLife;
      var remainder = math.exp(-force * deltaTime);
      var impulse = _differenceSpeeds[joint] + _differences[joint] * force;

      _differences[joint] = remainder * (_differences[joint] + impulse * deltaTime);
      _differenceSpeeds[joint] = remainder * (_differenceSpeeds[joint] - impulse * force * deltaTime);
    }

    private float GetClipHeightSpeed()
    {
      var hipsHeight = _positions[_hipsIndex].y;
      return (_nextPositions[_hipsIndex].y - hipsHeight) / _bvhData.FrameTime;
    }

    private float3 GetClipJointSpeed(int joint)
    {
      var difference = math.mul(_nextRotations[joint], math.inverse(_rotations[joint]));
      var converted = RotationVector.FromQuaternion(difference);
      return converted / _bvhData.FrameTime;
    }

    public void Dispose() => 
      _featureDatabase?.Dispose();
  }
}