using System;
using MotionMatching.Bvh;
using MotionMatching.Characters;
using MotionMatching.Features;
using Unity.Mathematics;
using UnityEngine;

namespace MotionMatching.Preview
{
  internal sealed class SkeletonPreview : MonoBehaviour
  {
    private MotionMatchingCharacter _motionMatchingCharacter;
    
    private BvhData BvhData => _motionMatchingCharacter.BvhData;
    private quaternion RootHeading =>  _motionMatchingCharacter.RootHeading;
    private float3 RootPosition =>  _motionMatchingCharacter.RootPosition;
    private ReadOnlySpan<float> TrajectoryTimes =>  _motionMatchingCharacter.TrajectoryTimes;
    
    private void Awake() => 
      _motionMatchingCharacter = GetComponent<MotionMatchingCharacter>();

    private void LateUpdate()
    {
      if (!_motionMatchingCharacter)
        return;
      
      DrawTrajectory(_motionMatchingCharacter.FoundTrajectory, Color.yellow);
      DrawTrajectory(_motionMatchingCharacter.StickTrajectory, Color.deepPink);

      DrawActor();
    }

    private void DrawActor()
    {
      var positions = _motionMatchingCharacter.Positions;
      
      for (var i = 0; i < positions.Length; i++)
      {
        if (BvhData.Parents[i] == -1)
          continue;
        
        var color = Color.green;

        if (BvhData.Names[i].Contains("right", StringComparison.OrdinalIgnoreCase))
          color = Color.red;
        else if (BvhData.Names[i].Contains("left", StringComparison.OrdinalIgnoreCase))
          color = Color.blue;

        var world = CharacterSpace.GetWorldPosition(positions[i], RootPosition, RootHeading);
        var nextWorld = CharacterSpace.GetWorldPosition(positions[BvhData.Parents[i]], RootPosition, RootHeading);
        
        Debug.DrawLine(world, nextWorld, color);
      }
    }
    
    private void DrawTrajectory(ReadOnlySpan<float> trajectory, Color color)
    {
      var lastPosition = RootPosition;
      lastPosition.y = 0;
      for (int i = 0; i < TrajectoryTimes.Length; i++)
      {
        var start = i * FeatureExtractor.FeaturesPerTrajectory;
        var point = new float3(trajectory[start], 0, trajectory[start + 1]);
        var worldPoint = CharacterSpace.GetWorldPosition(point, RootPosition, RootHeading);
        worldPoint.y = 0;
        Debug.DrawLine(lastPosition, worldPoint, color);
        lastPosition = worldPoint;
      }
    }
  }
}