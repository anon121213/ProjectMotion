using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace MotionMatching.Search
{
  [BurstCompile(FloatMode = FloatMode.Fast)]
  internal struct FindBestJob : IJob
  {
    public NativeArray<float>.ReadOnly Features;
    public NativeArray<float> Query;
    public NativeArray<float> PlayedAt;
    public NativeArray<bool> AllowedRows;
    public float PlayedBefore;
    
    public NativeArray<int> Result;

    public void Execute()
    {
      var bestCost = float.MaxValue;
      var bestRow = -1;
      
      for (var i = 0; i < Features.Length / Query.Length; i++)
      {
        if (AllowedRows.Length > 0 && !AllowedRows[i])
          continue;
          
        if(PlayedAt.Length > 0 && PlayedAt[i] > PlayedBefore)
          continue;

        var row = Features.AsReadOnlySpan().Slice(Query.Length * i, Query.Length);
        var cost = MotionSearch.GetCost(Query.AsReadOnlySpan(), row);

        if (bestCost < cost)
          continue;
        
        bestRow = i;
        bestCost = cost;
      }
      
      Result[0] = bestRow;
    }
  }
}