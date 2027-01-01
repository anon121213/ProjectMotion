using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal sealed class StepSmoother
  {
    private const float HalfLife = 0.05f;
    
    private float3 _last;
    private float _difference;
    private float _speed;
    private bool _hasLast;

    public float GetHeight(float3 ground, bool isGrounded, float deltaTime)
    {
      if (_hasLast && isGrounded)
      {
        var step = ground.y - _last.y;
        var distance = math.length((ground - _last).xz);

        if (math.abs(step) > distance + 0.01f)
          _difference -= step;
      }

      _last = ground;
      _hasLast = true;

      Damper.Damp(ref _difference, ref _speed, HalfLife, deltaTime);
      return ground.y + _difference;
    }
  }
}