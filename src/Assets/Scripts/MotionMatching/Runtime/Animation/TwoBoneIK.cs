using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal static class TwoBoneIK
  {
    private const float StraightLeg = 0.05f;
    
    public static float GetKneeAngle(float upper, float lower, float distance)
    { 
      var cos = (upper * upper + lower * lower - distance * distance) / (2 * upper * lower);
      return math.acos(math.clamp(cos, -1f, 1f));
    }
    
    public static quaternion GetKneeBend(float3 hip, float3 knee, float3 ankle, float distance, float3 kneeAxis)
    {
      var thigh = knee - hip;
      var shin = ankle - knee;

      var currentAngle = GetKneeAngle(math.length(thigh), math.length(shin), math.length(ankle - hip));
      var distanceAngle = GetKneeAngle(math.length(thigh), math.length(shin), distance);

      var axis = math.cross(math.normalize(thigh), math.normalize(shin));

      if (math.length(axis) < StraightLeg)
        axis = kneeAxis;

      return quaternion.AxisAngle(math.normalize(axis), currentAngle - distanceAngle);
    }
    
    public static void Solve(float3 hip, float3 knee, float3 ankle, float3 target, float3 kneeAxis,
      out quaternion thighTurn, out quaternion shinTurn)
    {
      var bend = GetKneeBend(hip, knee, ankle, math.length(target - hip), kneeAxis);
      var bentAnkle = knee + math.mul(bend, ankle - knee);
      var swing = GetSwing(math.normalize(bentAnkle - hip), math.normalize(target - hip));

      thighTurn = swing;
      shinTurn = math.mul(swing, bend);
    }

    private static quaternion GetSwing(float3 from, float3 to) =>
      math.normalize(new quaternion(new float4(math.cross(from, to), 1f + math.dot(from, to))));
    
    public static float SoftenReach(float distance, float start, float fullLength)
    {
      if (distance <= start)
        return distance;

      var room = fullLength - start;
      return start + room * (1f - math.exp(-(distance - start) / room));
    }
  }
}