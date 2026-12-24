using System;
using Unity.Mathematics;

namespace MotionMatching.Features
{
  public sealed class FeatureDatabase
  {
    private const float MinDeviation = 0.001f;
    
    private readonly float[] _features;
    private readonly float[] _means;
    private readonly float[] _deviations;
    
    private readonly int _featuresCount;

    public int RowCount { get; }

    public FeatureDatabase(FeatureExtractor extractor, int firstFrame, int lastFrame)
    {
      _features = new float[extractor.FeaturesCount * (lastFrame - firstFrame + 1)];
      _means = new float[extractor.FeaturesCount];
      _deviations = new float[extractor.FeaturesCount];
      _featuresCount = extractor.FeaturesCount;
      RowCount = _features.Length / _featuresCount;

      for (var frame = firstFrame; frame < lastFrame + 1; frame++)
        extractor.Extract(frame, _features.AsSpan((frame - firstFrame) * extractor.FeaturesCount, extractor.FeaturesCount));

      Normalize(extractor);
    }

    private void Normalize(FeatureExtractor extractor)
    {
      for (var feature = 0; feature < extractor.FeaturesCount; feature++)
      {
        float means = 0;
        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * extractor.FeaturesCount + feature;
          means += _features[featureIndex];
        }

        means /= RowCount;
        _means[feature] = means;
        
        float deviation = 0;
        
        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * extractor.FeaturesCount + feature;
          var difference = _features[featureIndex] - _means[feature];
          deviation += difference * difference;
        }
        
        _deviations[feature] = math.sqrt(deviation / RowCount);
        
        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * extractor.FeaturesCount + feature;

          if (_deviations[feature] < MinDeviation)
          {
            _features[featureIndex] = 0;
            continue;
          }
          
          _features[featureIndex] = (_features[featureIndex] - _means[feature]) / _deviations[feature];
        }
      }
    }

    public ReadOnlySpan<float> GetRow(int row) => 
      _features.AsSpan(_featuresCount * row, _featuresCount);
  }
}