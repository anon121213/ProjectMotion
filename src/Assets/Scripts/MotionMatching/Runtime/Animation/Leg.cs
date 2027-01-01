using System;
using MotionMatching.Features;
using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal sealed class Leg
  {
    private const float SoftStart = 0.9f;
    
    private readonly FootLock _footLock = new();
    
    private readonly int _hipIndex;
    private readonly int _kneeIndex;
    private readonly int _ankleIndex;
    private readonly int _toesIndex;
    
    private quaternion _tilt;
    private float3 _foot;
    private float3 _target;
    private float3 _offset;
    private float3 _lastToes;
    
    public float3 Velocity { get; private set; }

    public Leg(ReadOnlySpan<int> parents, int toesIndex)
    {
      _toesIndex = toesIndex;
      _ankleIndex = parents[_toesIndex];
      _kneeIndex = parents[_ankleIndex];
      _hipIndex = parents[_kneeIndex];
    }
    
    public float3 GetToes(float3[] positions, float3 rootPosition, quaternion heading, bool isStanding, float deltaTime)
    {
      var toes = CharacterSpace.GetWorldPosition(positions[_toesIndex], rootPosition, heading);
      _offset = _footLock.GetOffset(toes, isStanding, deltaTime);
      Velocity = (toes - _lastToes) / deltaTime;
      _lastToes = toes + _offset;
      return toes + _offset;
    }

    public void Place(float3[] positions, quaternion[] rotations)
    {
      var fullLength = math.length(positions[_hipIndex] - positions[_kneeIndex])
                       + math.length(positions[_kneeIndex] - positions[_ankleIndex]);
      
      var clipDistance = math.length(positions[_hipIndex] - positions[_ankleIndex]);
      var start = math.clamp(clipDistance, fullLength * SoftStart, fullLength);

      var toTarget = _target - positions[_hipIndex];
      var distance = TwoBoneIK.SoftenReach(math.length(toTarget), start, fullLength);
      _target = positions[_hipIndex] + math.normalize(toTarget) * distance;
      
      var kneeAxis = math.mul(rotations[_kneeIndex], new float3(1, 0, 0));
      TwoBoneIK.Solve(positions[_hipIndex], positions[_kneeIndex], positions[_ankleIndex], _target, kneeAxis,
        out var thighTurn, out var shinTurn);

      var thigh = math.mul(thighTurn, positions[_kneeIndex] - positions[_hipIndex]);
      var shin = math.mul(shinTurn, positions[_ankleIndex] - positions[_kneeIndex]);

      positions[_kneeIndex] = positions[_hipIndex] + thigh;
      positions[_ankleIndex] = positions[_kneeIndex] + shin;
      positions[_toesIndex] = positions[_ankleIndex] + _foot;

      rotations[_hipIndex] = math.mul(thighTurn, rotations[_hipIndex]);
      rotations[_ankleIndex] = math.mul(_tilt, rotations[_ankleIndex]);
      rotations[_kneeIndex] = math.mul(shinTurn, rotations[_kneeIndex]);
      rotations[_toesIndex] = math.mul(_tilt, rotations[_toesIndex]);
    }

    public float AimAnkle(float3[] positions, quaternion heading, float lift, float3 normal)
    {
      var localNormal = CharacterSpace.GetLocalDirection(normal, heading);
      _tilt = TwoBoneIK.GetSwing(new float3(0, 1, 0), localNormal);
      _foot = math.mul(_tilt, positions[_toesIndex] - positions[_ankleIndex]);
      _target = positions[_toesIndex] + CharacterSpace.GetLocalDirection(_offset, heading) + new float3(0, lift, 0) - _foot;
      return _target.y - positions[_ankleIndex].y;
    }
  }
}