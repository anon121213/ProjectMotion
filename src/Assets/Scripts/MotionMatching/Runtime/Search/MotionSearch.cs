using System;
using MotionMatching.Features;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;

namespace MotionMatching.Search
{
  internal static class MotionSearch
  {
    private static readonly ProfilerMarker FindBestMarker = new("MotionMatching.FindBest");
    
    public static float GetCost(ReadOnlySpan<float> query, ReadOnlySpan<float> row)
    {
      if (query.Length != row.Length)
        throw new ArgumentException("query and row must have the same length.");

      float cost = 0;

      for (var i = 0; i < query.Length; i++)
      {
        var difference = query[i] - row[i];
        cost += difference * difference;
      }
      
      return cost;
    }

    public static int FindBest(FeatureDatabase database, ReadOnlySpan<float> query,
      ReadOnlySpan<float> playedAt = default, float playedBefore = 0f, ReadOnlySpan<bool> allowedRows = default)
    {
      using var marker = FindBestMarker.Auto();

      if (query.Length != database.FeaturesCount)
        throw new  ArgumentException("query must have one value per feature.");
      
      var queryTemp = new NativeArray<float>(query.Length, Allocator.TempJob);
      var playedAtTemp = new NativeArray<float>(playedAt.Length, Allocator.TempJob);
      var allowedRowsTemp = new NativeArray<bool>(allowedRows.Length, Allocator.TempJob);
      var resultTemp = new NativeArray<int>(1, Allocator.TempJob);

      query.CopyTo(queryTemp.AsSpan());
      playedAt.CopyTo(playedAtTemp.AsSpan());
      allowedRows.CopyTo(allowedRowsTemp.AsSpan());
      
      new FindBestJob()
      {
        Features = database.Features,
        Query = queryTemp,
        PlayedAt = playedAtTemp,
        PlayedBefore = playedBefore,
        AllowedRows = allowedRowsTemp,
        Result = resultTemp
      }.Run();
      
      var result = resultTemp[0];
      queryTemp.Dispose();
      playedAtTemp.Dispose();
      resultTemp.Dispose();
      allowedRowsTemp.Dispose();
      return result;
    }

    public static void BuildQuery(FeatureDatabase database, int currentRow, int trajectoryStart,
      ReadOnlySpan<float> trajectory, Span<float> query)
    {
      var row = database.GetRow(currentRow);
      row.CopyTo(query);
      
      for (var i = 0; i < query.Length; i++)
      {
        if (i < trajectoryStart)
          continue;
        
        query[i] = database.NormalizeValue(i, trajectory[i - trajectoryStart]);
      }
    }
  }
}