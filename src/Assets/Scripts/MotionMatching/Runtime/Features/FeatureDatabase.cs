using System;
using Unity.Collections;
using Unity.Mathematics;

namespace MotionMatching.Features
{
  internal sealed class FeatureDatabase : IDisposable
  {
    private const float MinDeviation = 0.001f;

    private NativeArray<float> _features;
    
    private readonly float[] _means;
    private readonly float[] _deviations;
    private readonly float[] _weights;

    public readonly int FeaturesCount;
    public NativeArray<float>.ReadOnly Features => _features.AsReadOnly();
    
    public int RowCount { get; }

    public FeatureDatabase(FeatureExtractor[] extractors, MotionClips clips, float[] weights)
    {
      _features = new NativeArray<float>(extractors[0].FeaturesCount * clips.RowCount, Allocator.Persistent);
      _means = new float[extractors[0].FeaturesCount];
      _deviations = new float[extractors[0].FeaturesCount];
      FeaturesCount = extractors[0].FeaturesCount;
      RowCount = _features.Length / FeaturesCount;
      _weights = weights;
      
      for (var row = 0; row < clips.RowCount; row++)
      {
        var clipData = clips.GetClipData(row);
        var extractor = extractors[clipData.Clip];
        extractor.Extract(clipData.Frame, _features.AsSpan().Slice(row * extractor.FeaturesCount, extractor.FeaturesCount));
      }

      Normalize();
    }
    
    private void Normalize()
    {
      for (var feature = 0; feature < FeaturesCount; feature++)
      {
        float means = 0;
        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * FeaturesCount + feature;
          means += _features[featureIndex];
        }

        means /= RowCount;
        _means[feature] = means;

        float deviation = 0;

        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * FeaturesCount + feature;
          var difference = _features[featureIndex] - _means[feature];
          deviation += difference * difference;
        }

        _deviations[feature] = math.sqrt(deviation / RowCount);

        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * FeaturesCount + feature;
          _features[featureIndex] = NormalizeValue(feature, _features[featureIndex]);
        }
      }
    }

    public float NormalizeValue(int feature, float value)
    {
      if (_deviations[feature] < MinDeviation)
        return 0;

      return (value - _means[feature]) / _deviations[feature] * _weights[feature];
    }

    public ReadOnlySpan<float> GetRow(int row) =>
      _features.AsReadOnlySpan().Slice(FeaturesCount * row, FeaturesCount);

    public void Dispose() => 
      _features.Dispose();
  }
}