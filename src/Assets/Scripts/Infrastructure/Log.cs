namespace Infrastructure
{
  public static class Log
  {
    public static void LogError<T>(string message) where T : class
    {
      UnityEngine.Debug.LogError(message + $"From: {typeof(T)}");
    }
    
    
  }
}