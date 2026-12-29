using System;
using System.IO;
using MotionMatching.Animation;
using MotionMatching.Features;
using Unity.Mathematics;

namespace MotionMatching.Bvh
{
  internal static class BvhExtensions
  {
    private const float MetersPerUnit = 0.01f;
    
    public static BvhData ToUnityInPlace(this BvhData bvhData)
    {
      for (var i = 0; i < bvhData.Offsets.Length; i++) 
        bvhData.Offsets[i] *= new float3(-MetersPerUnit, MetersPerUnit, MetersPerUnit);

      int channelTypeIndex = 0;
      for (var i = 0; i < bvhData.Motion.Length; i++)
      {
        if (bvhData.ChannelTypes.Length - 1 < channelTypeIndex) 
          channelTypeIndex = 0;
        
        switch (bvhData.ChannelTypes[channelTypeIndex])
        {
          case BvhChannel.XPosition:
            bvhData.Motion[i] *= -MetersPerUnit;
            break;
          
          case BvhChannel.YPosition:
          case BvhChannel.ZPosition:
            bvhData.Motion[i] *= MetersPerUnit;
            break;

          case BvhChannel.YRotation:
          case BvhChannel.ZRotation:
            bvhData.Motion[i] *= -1f;
            break;
        }
        
        channelTypeIndex++;
      }

      return bvhData;
    }

    public static SkeletonClip ToSkeletonClip(this BvhData data, string hipsName)
    {
      var hipsPositions = new float3[data.FrameCount];
      var allRotations = new quaternion[data.Parents.Length * data.FrameCount];
      var headings = new quaternion[data.FrameCount];
      
      var positions = new float3[data.Parents.Length];
      var rotations = new quaternion[data.Parents.Length];
      
      var hipsIndex = Array.IndexOf(data.Names, hipsName);

      if (hipsIndex == -1)
        throw new InvalidDataException($"Joint name {hipsName} not found.");
      
      for (var frame = 0; frame < data.FrameCount; frame++)
      {
        ForwardKinematics.ReadLocalPose(data, frame, positions, rotations);
        hipsPositions[frame] = positions[hipsIndex];
        headings[frame] = CharacterSpace.GetHeading(rotations[hipsIndex]);

        for (var joint = 0; joint < data.Parents.Length; joint++) 
          allRotations[rotations.Length * frame + joint] = rotations[joint];
      }
      
      return new SkeletonClip(data.Names, data.Parents, data.Offsets, data.FrameTime, data.FrameCount, hipsIndex, allRotations, hipsPositions, headings);
    }
  }
}