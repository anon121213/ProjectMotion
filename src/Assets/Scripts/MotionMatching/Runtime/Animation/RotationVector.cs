using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal static class RotationVector
  {
    public static float3 FromQuaternion(quaternion quaternion)
    {
      if (math.length(quaternion.value.xyz) == 0)
        return float3.zero;
      
      if (quaternion.value.w < 0)
      {
        quaternion.value.x = -quaternion.value.x;
        quaternion.value.y = -quaternion.value.y;
        quaternion.value.z = -quaternion.value.z;
        quaternion.value.w = -quaternion.value.w;
      }

      var angle = math.atan2(math.length(quaternion.value.xyz), quaternion.value.w) * 2;
      var axis = quaternion.value.xyz / math.length(quaternion.value.xyz);
      return axis * angle;
    }

    public static quaternion ToQuaternion(float3 vector)
    {
      var angle = math.length(vector);

      if (angle == 0)
        return quaternion.identity;
      
      var axis = vector / angle;
      return quaternion.AxisAngle(axis, angle);
    }
  }
}