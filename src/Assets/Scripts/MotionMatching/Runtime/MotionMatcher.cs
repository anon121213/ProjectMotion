using System;
using MotionMatching.Animation;
using MotionMatching.Databases;
using MotionMatching.Features;
using MotionMatching.Search;
using Unity.Mathematics;

namespace MotionMatching
{
  internal sealed class MotionMatcher
  {
    private const float SearchInterval = 0.1f;
    private const float OffsetHalfLife = 0.1f;
    private const float SkipFrameTimeDifference = 0.2f;
    private const float RecentlyPlayedTime = 0.5f;
    private const float SwitchThreshold = 2f;
    private const float MinSteeringSpeed = 1f;
    
    private SkeletonClip _clip;
    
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
    private readonly bool[] _allowedRows;
    
    private readonly MotionDatabase _database;
    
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

    public float3 DeltaPosition { get; private set; }
    public quaternion DeltaRotation { get; private set; }
    
    public ReadOnlySpan<float3> Positions => _screenPositions;
    public ReadOnlySpan<quaternion> Rotations => _screenWorldRotations;
    public ReadOnlySpan<float> FoundTrajectory => _features.AsSpan(_database.Extractors[0].TrajectoryStart);
    public ReadOnlySpan<float> StickTrajectory => _trajectory;

    public MotionMatcher(MotionDatabase database)
    {
      _database = database;
      _clip = database.Clips[0].Data;
      _firstFrame = database.Clips[0].FirstFrame;
      _lastFrame = database.Clips[0].LastFrame;

      _positions = new float3[_clip.Parents.Length];
      _previousPositions = new float3[_clip.Parents.Length];
      _nextPositions = new float3[_clip.Parents.Length];
      _screenPositions = new float3[_clip.Parents.Length];
      _differences = new float3[_clip.Parents.Length];
      _differenceSpeeds = new float3[_clip.Parents.Length];
      _screenSpeeds = new float3[_clip.Parents.Length];
      _rotations = new quaternion[_clip.Parents.Length];
      _previousRotations = new quaternion[_clip.Parents.Length];
      _nextRotations = new quaternion[_clip.Parents.Length];
      _screenRotations = new quaternion[_clip.Parents.Length];
      _screenWorldRotations = new quaternion[_clip.Parents.Length];
      _trajectory = new float[_database.TrajectoryTimes.Length * FeatureExtractor.FeaturesPerTrajectory];
      
      _features = new float[_database.Extractors[0].FeaturesCount];
      _query = new float[_database.Extractors[0].FeaturesCount];
      _playedAt = new float[_database.FeatureDatabase.RowCount];
      _allowedRows = new bool[_database.FeatureDatabase.RowCount];

      for (var i = 0; i < _screenRotations.Length; i++)
        _screenRotations[i] = quaternion.identity;

      for (var i = 0; i < _playedAt.Length; i++) 
        _playedAt[i] = float.MinValue;
      
      for (var i = 0; i < _allowedRows.Length; i++) 
        _allowedRows[i] = true;
    }

    public void Update(float deltaTime, ReadOnlySpan<TrajectoryPoint> points, quaternion heading)
    {
      AdvanceClip(deltaTime);
      RememberPlayed(deltaTime);
      
      var clipHeading = ReadClipPose(_currentFrame, _positions, _rotations);
      ReadClipPose(math.min(_currentFrame + 1, _clip.FrameCount - 1), _nextPositions, _nextRotations);
        
      SmoothPose(deltaTime);
      
      _database.Extractors[_clipIndex].Extract(_currentFrame, _features);

      CalculateDeltaPosition(deltaTime, heading);
      CalculateDeltaRotation(deltaTime, clipHeading);

      DesiredTrajectory.Write(points, heading, _trajectory);
      SteerToStick(deltaTime);

      SearchFrame(deltaTime);
    }

    private void UseClip(int clipIndex)
    {
      _clipIndex = clipIndex;
      _clip = _database.Clips[clipIndex].Data;
      _firstFrame = _database.Clips[clipIndex].FirstFrame;
      _lastFrame = _database.Clips[clipIndex].LastFrame;
    }

    private void AdvanceClip(float deltaTime)
    {
      _time += deltaTime;

      var passedFrames = (int)(_time / _clip.FrameTime);
      _frameFraction = (_time / _clip.FrameTime) - passedFrames;
      _currentFrame = _firstFrame + passedFrames;

      if (_currentFrame >= _clip.FrameCount || _currentFrame > _lastFrame)
      {
        _currentFrame = _lastFrame;
        _time = (_lastFrame - _firstFrame) * _clip.FrameTime;
        _frameFraction = 0;
      }
      
      if (_currentFrame == _lastFrame)
        _timeSinceSearch = SearchInterval;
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
      _positions[_database.HipsIndex].y = math.lerp(_positions[_database.HipsIndex].y, _nextPositions[_database.HipsIndex].y, _frameFraction) + _heightDifference;
      _screenHeight = _positions[_database.HipsIndex].y;

      ForwardKinematics.LocalToWorld(_clip.Parents, _positions, _rotations);
      
      for (var i = 0; i < _positions.Length; i++) 
        _screenPositions[i] = _positions[i];
      
      for (var i = 0; i < _rotations.Length; i++) 
        _screenWorldRotations[i] = _rotations[i];
    }

    private void CalculateDeltaPosition(float deltaTime, quaternion heading)
    {
      var start = _database.Extractors[0].HipsVelocityStart;
      var localVelocity = new float3(_features[start], 0, _features[start + 2]);
      DeltaPosition = math.mul(heading, localVelocity) * deltaTime;
    }

    private void CalculateDeltaRotation(float deltaTime, quaternion clipHeading)
    {
      ForwardKinematics.ComputePose(_clip, _currentFrame - 1, _previousPositions, _previousRotations);
      var previousHeading = CharacterSpace.GetHeading(_previousRotations[_database.HipsIndex]);
      var forward = math.mul(clipHeading, new float3(0, 0, 1));
      var turned = CharacterSpace.GetLocalDirection(forward, previousHeading);
      var angle = math.atan2(turned.x, turned.z);
      var turnSpeed = angle / _clip.FrameTime;
      DeltaRotation = quaternion.RotateY(turnSpeed * deltaTime);
    }
    
    private void SearchFrame(float deltaTime)
    {
      _timeSinceSearch += deltaTime;
      
      if (_timeSinceSearch < SearchInterval) 
        return;
      
      var clipEnded = _currentFrame == _lastFrame;

      var row = _database.MotionClips.GetRow(_clipIndex, _currentFrame);
      MotionSearch.BuildQuery(_database.FeatureDatabase, row, _database.Extractors[0].TrajectoryStart, _trajectory, _query);
      var best = MotionSearch.FindBest(_database.FeatureDatabase, _query, _playedAt, _clock - RecentlyPlayedTime, _allowedRows);
      
      if (best < 0)
      {
        if (clipEnded)
        {
          _time = 0;
          StartTransition(_firstFrame);
        }
        
        _timeSinceSearch = 0;
        return;
      }
      
      var cost = MotionSearch.GetCost(_query, _database.FeatureDatabase.GetRow(row));
      var bestCost = MotionSearch.GetCost(_query, _database.FeatureDatabase.GetRow(best));
      
      if (cost <= bestCost * SwitchThreshold && !clipEnded && _allowedRows[row])
      {
        _timeSinceSearch = 0; 
        return;
      }
      
      var found = _database.MotionClips.GetClipData(best);
      
      if (found.Clip == _clipIndex && math.abs((found.Frame - _currentFrame) * _clip.FrameTime) < SkipFrameTimeDifference && !clipEnded)
      {
        _timeSinceSearch = 0;
        return;
      }

      UseClip(found.Clip);
      _time = (found.Frame - _firstFrame) * _clip.FrameTime;
      StartTransition(found.Frame);
      _timeSinceSearch = 0;
    }
    
    private void StartTransition(int frame)
    {
      ReadClipPose(frame, _positions, _rotations);
      ReadClipPose(math.min(frame + 1, _clip.FrameCount - 1), _nextPositions, _nextRotations);

      for (var i = 0; i < _rotations.Length; i++)
      {
        _differenceSpeeds[i] = _screenSpeeds[i] - GetClipJointSpeed(i);
        _differences[i] = RotationVector.FromQuaternion(math.mul(_screenRotations[i], math.inverse(_rotations[i])));
      } 
      
      _heightDifference = _screenHeight - _positions[_database.HipsIndex].y;
      _heightDifferenceSpeed = _screenHeightSpeed - GetClipHeightSpeed();
    }
    
    private quaternion ReadClipPose(int frame, float3[] positions, quaternion[] rotations)
    {
      ForwardKinematics.ReadLocalPose(_clip, frame, positions, rotations);
      
      var clipHeading = CharacterSpace.GetHeading(rotations[_database.HipsIndex]);
      rotations[_database.HipsIndex] = math.mul(math.inverse(clipHeading), rotations[_database.HipsIndex]);
      positions[_database.HipsIndex].x = 0;
      positions[_database.HipsIndex].z = 0;

      return clipHeading;
    }

    private void RememberPlayed(float deltaTime)
    {
      _clock += deltaTime;
      var startFrame = math.max(_currentFrame - (int)math.round(SkipFrameTimeDifference / _clip.FrameTime), _firstFrame);

      for (var frame = startFrame; frame <= _currentFrame; frame++) 
        _playedAt[_database.MotionClips.GetRow(_clipIndex, frame)] = _clock;
    }

    public void AllowSets(ReadOnlySpan<int> sets)
    {
      for (var row = 0; row < _allowedRows.Length; row++)
      {
        var clip = _database.MotionClips.GetClipData(row);
        var index = _database.Clips[clip.Clip].SetIndex;
        _allowedRows[row] = sets.IndexOf(index) >= 0;
      }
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
      var hipsHeight = _positions[_database.HipsIndex].y;
      return (_nextPositions[_database.HipsIndex].y - hipsHeight) / _clip.FrameTime;
    }

    private float3 GetClipJointSpeed(int joint)
    {
      var difference = math.mul(_nextRotations[joint], math.inverse(_rotations[joint]));
      var converted = RotationVector.FromQuaternion(difference);
      return converted / _clip.FrameTime;
    }
    
    private void SteerToStick(float deltaTime)
    {
      if (_trajectory.Length == 0 || math.length(DeltaPosition) / deltaTime < MinSteeringSpeed)
        return;

      var stickAngle = math.atan2(_trajectory[2], _trajectory[3]);
      var clipAngle = math.atan2(FoundTrajectory[2], FoundTrajectory[3]);
      var gap = stickAngle - clipAngle;
      gap = math.atan2(math.sin(gap), math.cos(gap));
      var steerSpeed = gap / _database.TrajectoryTimes[0];
      DeltaRotation = math.mul(DeltaRotation, quaternion.RotateY(steerSpeed * deltaTime));
    }
  }
}