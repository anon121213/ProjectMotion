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
  }
}