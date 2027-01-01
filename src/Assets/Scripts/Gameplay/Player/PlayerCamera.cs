using UnityEngine;

namespace Gameplay.Player
{
  public sealed class PlayerCamera : MonoBehaviour
  {
    [SerializeField] private float _height = 1.5f;
    [SerializeField] private float _minPitch = -30f;
    [SerializeField] private float _maxPitch = 60f;

    private float _pitch;

    public float Yaw { get; private set; }

    private void Awake() =>
      Yaw = transform.eulerAngles.y;

    public void Rotate(Vector2 degrees)
    {
      Yaw += degrees.x;
      _pitch = Mathf.Clamp(_pitch - degrees.y, _minPitch, _maxPitch);
    }

    public void Follow(Vector3 position) =>
      transform.SetPositionAndRotation(position + Vector3.up * _height, Quaternion.Euler(_pitch, Yaw, 0f));
  }
}
