using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal static class Damper
  {
    public static void Damp(ref float3 value, ref float3 speed, float halfLife, float deltaTime)
    {
      var force = 2 * math.LN2 / halfLife;
      var remainder = math.exp(-force * deltaTime);
      var impulse = speed + value * force;

      value = remainder * (value + impulse * deltaTime);
      speed = remainder * (speed - impulse * force * deltaTime);
    }

    public static void Damp(ref float value, ref float speed, float halfLife, float deltaTime)
    {
      var force = 2 * math.LN2 / halfLife;
      var remainder = math.exp(-force * deltaTime);
      var impulse = speed + value * force;

      value = remainder * (value + impulse * deltaTime);
      speed = remainder * (speed - impulse * force * deltaTime);
    }
  }
}