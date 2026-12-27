using Unity.Mathematics;

namespace MotionMatching.Features
{
  internal static class CharacterSpace
  {
    private static readonly float3 HipsForward = new(0, 0, 1);
    
    public static float3 GetLocalPosition(float3 worldPosition, float3 hipsPosition, quaternion heading) => 
      math.mul(math.inverse(heading), worldPosition - hipsPosition);
    
    public static float3 GetWorldPosition(float3 localPosition, float3 hipsPosition, quaternion heading) => 
      math.mul(heading, localPosition) + hipsPosition;
    
    public static quaternion GetHeading(quaternion hipsRotation)
    {
      float3 forward = math.mul(hipsRotation, HipsForward);
      forward.y = 0;
      forward = math.normalize(forward);
      return quaternion.LookRotation(forward, new float3(0, 1, 0));
    }

    public static float3 GetLocalDirection(float3 worldDirection, quaternion heading) => 
      math.mul(math.inverse(heading), worldDirection);
  }
}