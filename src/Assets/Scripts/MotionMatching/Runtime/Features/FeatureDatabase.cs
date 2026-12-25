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

      Normalize();
    }

    public FeatureDatabase(FeatureExtractor[] extractors, MotionClips clips)
    {
      _features = new float[extractors[0].FeaturesCount * clips.RowCount];
      _means = new float[extractors[0].FeaturesCount];
      _deviations = new float[extractors[0].FeaturesCount];
      _featuresCount = extractors[0].FeaturesCount;
      RowCount = _features.Length / _featuresCount;

      for (var row = 0; row < clips.RowCount; row++)
      {
        var clipData = clips.GetClipData(row);
        var extractor = extractors[clipData.Clip];
        extractor.Extract(clipData.Frame, _features.AsSpan(row * extractor.FeaturesCount, extractor.FeaturesCount));
      }

      Normalize();
    }
    
    private void Normalize()
    {
      for (var feature = 0; feature < _featuresCount; feature++)
      {
        float means = 0;
        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * _featuresCount + feature;
          means += _features[featureIndex];
        }

        means /= RowCount;
        _means[feature] = means;

        float deviation = 0;

        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * _featuresCount + feature;
          var difference = _features[featureIndex] - _means[feature];
          deviation += difference * difference;
        }

        _deviations[feature] = math.sqrt(deviation / RowCount);

        for (var row = 0; row < RowCount; row++)
        {
          var featureIndex = row * _featuresCount + feature;
          _features[featureIndex] = NormalizeValue(feature, _features[featureIndex]);
        }
      }
    }

    public float NormalizeValue(int feature, float value)
    {
      if (_deviations[feature] < MinDeviation)
        return 0;

      return (value - _means[feature]) / _deviations[feature];
    }

    public ReadOnlySpan<float> GetRow(int row) =>
      _features.AsSpan(_featuresCount * row, _featuresCount);
  }
}