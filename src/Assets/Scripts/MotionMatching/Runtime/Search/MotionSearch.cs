using System;
using MotionMatching.Features;

namespace MotionMatching.Search
{
  public static class MotionSearch
  {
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
      ReadOnlySpan<float> playedAt = default, float playedBefore = 0f)
    {
      var bestCost = float.MaxValue;
      var bestRow = -1;
      
      for (int i = 0; i < database.RowCount; i++)
      {
        if(playedAt.Length > 0 && playedAt[i] > playedBefore)
          continue;
        
        var row = database.GetRow(i);
        var cost = GetCost(query, row);

        if (bestCost < cost)
          continue;
        
        bestRow = i;
        bestCost = cost;
      }
      
      return bestRow;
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