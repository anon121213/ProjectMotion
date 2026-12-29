using System;
using MotionMatching.Features;
using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal sealed class Leg
  {
    private const float SoftStart = 0.9f;
    
    private readonly int _hip;
    private readonly int _knee;
    private readonly int _ankle;
    private readonly int _toes;
    private readonly FootLock _footLock = new();

    public Leg(ReadOnlySpan<int> parents, int toes)
    {
      _toes = toes;
      _ankle = parents[_toes];
      _knee = parents[_ankle];
      _hip = parents[_knee];
    }
    
    public void Place(float3[] positions, quaternion[] rotations,
      float3 rootPosition, quaternion heading, bool isStanding, float deltaTime)
    {
      var toes = CharacterSpace.GetWorldPosition(positions[_toes], rootPosition, heading);
      var offset = _footLock.GetOffset(toes, isStanding, deltaTime);

      var target = positions[_ankle] + CharacterSpace.GetLocalDirection(offset, heading);

      var fullLength = math.length(positions[_hip] - positions[_knee])
                       + math.length(positions[_knee] - positions[_ankle]);
      
      var clipDistance = math.length(positions[_hip] - positions[_ankle]);
      var start = math.clamp(clipDistance, fullLength * SoftStart, fullLength);

      var toTarget = target - positions[_hip];
      var distance = TwoBoneIK.SoftenReach(math.length(toTarget), start, fullLength);
      target = positions[_hip] + math.normalize(toTarget) * distance;
      
      var kneeAxis = math.mul(rotations[_knee], new float3(1, 0, 0));
      TwoBoneIK.Solve(positions[_hip], positions[_knee], positions[_ankle], target, kneeAxis,
        out var thighTurn, out var shinTurn);

      var thigh = math.mul(thighTurn, positions[_knee] - positions[_hip]);
      var shin = math.mul(shinTurn, positions[_ankle] - positions[_knee]);
      var foot = positions[_toes] - positions[_ankle];

      positions[_knee] = positions[_hip] + thigh;
      positions[_ankle] = positions[_knee] + shin;
      positions[_toes] = positions[_ankle] + foot;

      rotations[_hip] = math.mul(thighTurn, rotations[_hip]);
      rotations[_knee] = math.mul(shinTurn, rotations[_knee]);
    }
    
  }
}