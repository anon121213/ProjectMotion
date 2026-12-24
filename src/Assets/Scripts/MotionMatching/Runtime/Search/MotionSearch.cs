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

    public static int FindBest(FeatureDatabase database, ReadOnlySpan<float> query)
    {
      var bestCost = float.MaxValue;
      var bestRaw = -1;
      
      for (int i = 0; i < database.RowCount; i++)
      {
        var row = database.GetRow(i);
        var cost = GetCost(query, row);

        if (bestCost < cost)
          continue;
        
        bestRaw = i;
        bestCost = cost;
      }
      
      return bestRaw;
    }
  }
}