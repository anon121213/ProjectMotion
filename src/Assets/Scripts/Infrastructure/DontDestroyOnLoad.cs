using UnityEngine;

namespace Infrastructure
{
  public sealed class DontDestroyOnLoad : MonoBehaviour
  {
    private void Awake() => 
      DontDestroyOnLoad(gameObject);
  }
}