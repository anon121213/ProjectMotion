using System;
using System.IO;
using MotionMatching.Animation;
using MotionMatching.Bvh;
using Unity.Mathematics;
using UnityEngine;

namespace MotionMatching.Preview
{
  public sealed class SkeletonPreview : MonoBehaviour
  {
    [SerializeField] private string _filePath = "../Data/100STYLE/Neutral/Neutral_FW.bvh";

    private BvhData _bvhData;
    private float3[] _positions;
    private quaternion[] _rotations;

    private float _time;
    private int _currentFrame;

    private void Awake()
    {
      var text = File.ReadAllText(_filePath);
      _bvhData = BvhParser.ParseBvh(text).ToUnityInPlace();
      _positions = new float3[_bvhData.Parents.Length];
      _rotations = new quaternion[_bvhData.Parents.Length];
    }

    private void Update()
    {
      _time += Time.deltaTime;
      _currentFrame = (int)(_time / _bvhData.FrameTime);

      if (_currentFrame >= _bvhData.FrameCount)
      {
        _currentFrame = 0;
        _time = 0;
      }

      ForwardKinematics.ComputePose(_bvhData, _currentFrame, _positions, _rotations);

      for (var i = 0; i < _positions.Length; i++)
      {
        if (_bvhData.Parents[i] == -1)
          continue;
        
        var color = Color.green;

        if (_bvhData.Names[i].Contains("right", StringComparison.OrdinalIgnoreCase))
          color = Color.red;
        else if (_bvhData.Names[i].Contains("left", StringComparison.OrdinalIgnoreCase))
          color = Color.blue;
          
        Debug.DrawLine(_positions[i], _positions[_bvhData.Parents[i]], color);
      }
    }
  }
}