using System;
using System.Collections.Generic;
using System.IO;
using MotionMatching.Animation;
using MotionMatching.Bvh;
using Unity.Mathematics;

namespace MotionMatching.Features
{
  public sealed class FeatureExtractor
  {
    private readonly BvhData _data;
    private readonly List<int> _jointIndexes = new();

    private readonly float3[] _positions;
    private readonly float3[] _previousPositions;
    private readonly quaternion[] _rotations;

    private readonly int _hipsIndex;
    private int _featuresFound;

    public FeatureExtractor(BvhData data, string[] jointNames, string hipsName)
    {
      _data = data;
      _positions = new float3[data.Parents.Length];
      _rotations = new quaternion[data.Parents.Length];
      _previousPositions = new float3[data.Parents.Length];
      _hipsIndex =FindJoint(hipsName);

      foreach (var name in jointNames) 
        _jointIndexes.Add(FindJoint(name));
    }

    public void Extract(int frame, Span<float> features)
    {
      if (frame < 1 || frame >= _data.FrameCount)
        throw new ArgumentOutOfRangeException(nameof(frame), frame,
          $"Expected a frame from 1 to {_data.FrameCount - 1}. Frame 0 has no previous frame to measure velocity.");
      
      _featuresFound = 0;

      ForwardKinematics.ComputePose(_data, frame - 1, _previousPositions, _rotations);
      ForwardKinematics.ComputePose(_data, frame, _positions, _rotations);
      var heading = CharacterSpace.GetHeading(_rotations[_hipsIndex]);
      
      foreach (var joint in _jointIndexes)
      {
        var localPosition = CharacterSpace.GetLocalPosition(_positions[joint], _positions[_hipsIndex], heading);
        var speed = CharacterSpace.GetLocalDirection((_positions[joint] - _previousPositions[joint]) / _data.FrameTime, heading);

        AddFeature(features, localPosition);
        AddFeature(features, speed);
      }
      
      var hipsSpeed = CharacterSpace.GetLocalDirection((_positions[_hipsIndex] - _previousPositions[_hipsIndex]) / _data.FrameTime, heading);
      AddFeature(features, hipsSpeed);
    }

    private void AddFeature(Span<float> features, float3 feature)
    {
      AddFeature(features, feature.x);
      AddFeature(features, feature.y);
      AddFeature(features, feature.z);
    }
    
    private void AddFeature(Span<float> features, float feature)
    {
      features[_featuresFound] = feature;
      _featuresFound++;
    }

    private int FindJoint(string name)
    {
      var index = Array.IndexOf(_data.Names, name);
      return index == -1 ? throw new InvalidDataException($"Joint name {name} not found.") : index;
    }
  }
}