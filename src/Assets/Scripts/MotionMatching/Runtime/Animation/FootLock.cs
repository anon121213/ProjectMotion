using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal sealed class FootLock
  {
    private const float HalfLife = 0.1f;
    private const float MaxOffset = 0.2f;
    private const float LongTime = 0.8f;
    private const float LongOffset = 0.05f;
    private const float MeltedOffset = 0.01f;
    
    private bool _isLocked;
    private bool _isReleased;
    private float _lockedTime;
    
    private float3 _place;
    private float3 _offset;
    private float3 _offsetSpeed;

    public float3 GetOffset(float3 toes, bool isStanding, float deltaTime)
    {
      var distance = math.length(_offset);

      if (_isLocked)
      {
        _lockedTime += deltaTime;

        if (distance > MaxOffset || (_lockedTime > LongTime && distance > LongOffset))
          _isReleased = true;
      }
      else if (distance < MeltedOffset)
        _isReleased = false;
      
      if (!isStanding || _isReleased)
      {
        _isLocked = false;
        Damper.Damp(ref _offset, ref _offsetSpeed, HalfLife, deltaTime);
        return _offset;
      }

      if (!_isLocked)
      {
        _place = toes + _offset;
        _isLocked = true;
        _lockedTime = 0;
      }

      _offset = _place - toes;
      _offset.y = 0;
      _offsetSpeed = 0;
      return _offset;
    }
  }
}