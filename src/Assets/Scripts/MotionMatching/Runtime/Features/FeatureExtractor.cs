using System;
using System.IO;
using MotionMatching.Animation;
using MotionMatching.Databases;
using Unity.Mathematics;

namespace MotionMatching.Features
{
  internal sealed class FeatureExtractor
  {
    public const int FeaturesPerTrajectory = 4;

    private const int FeaturesPerJoint = 6;
    private const int FeaturesPerSpeed = 3;
    
    private readonly SkeletonClip _data;
    private readonly float3[] _positions;
    private readonly float3[] _previousPositions;
    private readonly float3[] _nextPositions;
    private readonly quaternion[] _rotations;
    
    private readonly int[] _jointIndexes;
    private readonly int[] _trajectoryFramesOffsets;
    
    private readonly int _hipsIndex;
    private readonly int _lastFrame;
    private int _featuresFound;

    public int FeaturesCount =>
      _jointIndexes.Length * FeaturesPerJoint +
      FeaturesPerSpeed +
      _trajectoryFramesOffsets.Length * FeaturesPerTrajectory;

    public int HipsVelocityStart => 
      _jointIndexes.Length * FeaturesPerJoint;

    public int TrajectoryStart => 
      HipsVelocityStart + FeaturesPerSpeed;

    public FeatureExtractor(SkeletonClip data, string[] jointNames, string hipsName, float[] trajectoryTimes)
    {
      _data = data;
      _positions = new float3[data.Parents.Length];
      _rotations = new quaternion[data.Parents.Length];
      _previousPositions = new float3[data.Parents.Length];
      _nextPositions = new float3[data.Parents.Length];
      _trajectoryFramesOffsets = new int[trajectoryTimes.Length];
      _jointIndexes = new int[jointNames.Length];
      _hipsIndex = FindJoint(hipsName);

      for (var i = 0; i < jointNames.Length; i++) 
        _jointIndexes[i] = FindJoint(jointNames[i]);

      var biggestOffset = 0;
      for (var i = 0; i < trajectoryTimes.Length; i++)
      {
        var offset = (int)math.round(trajectoryTimes[i] / _data.FrameTime);
        _trajectoryFramesOffsets[i] = offset;
        
        if (biggestOffset < offset) 
          biggestOffset = offset;
      } 
      
      _lastFrame = data.FrameCount - 1 - biggestOffset;
    }

    public void Extract(int frame, Span<float> features)
    {
      if (frame < 1 || frame > _lastFrame)
        throw new ArgumentOutOfRangeException(nameof(frame), frame,
          $"Expected a frame from 1 to {_lastFrame}. Frame 0 has no previous frame to measure velocity, " +
          "frames at the end of the clip have no future frames for the trajectory.");
      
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

      foreach (var offset in _trajectoryFramesOffsets)
      {
        ForwardKinematics.ComputePose(_data, frame + offset, _nextPositions, _rotations);
        
        var localPosition = CharacterSpace.GetLocalPosition(_nextPositions[_hipsIndex], _positions[_hipsIndex], heading);
        var futureHeading = CharacterSpace.GetHeading(_rotations[_hipsIndex]);
        var futureDirection = CharacterSpace.GetLocalDirection(math.mul(futureHeading, new float3(0, 0, 1)), heading);
        
        AddFeature(features, localPosition.x); 
        AddFeature(features, localPosition.z);
        AddFeature(features, futureDirection.x);
        AddFeature(features, futureDirection.z);
      }
    }

    public float[] CreateWeights(JointWeightData[] joints, float hipsVelocity, float trajectoryPosition, float trajectoryFacing)
    {
      var weights = new float[FeaturesCount];
      _featuresFound = 0;
      
      foreach (var joint in joints)
      {
        AddFeature(weights, new float3(joint.PositionWeight));
        AddFeature(weights, new float3(joint.VelocityWeight));
      }
      
      AddFeature(weights, new float3(hipsVelocity));
      
      foreach (var _ in _trajectoryFramesOffsets)
      {
        AddFeature(weights, trajectoryPosition);
        AddFeature(weights, trajectoryPosition);
        AddFeature(weights, trajectoryFacing);
        AddFeature(weights, trajectoryFacing);
      }

      return weights;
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