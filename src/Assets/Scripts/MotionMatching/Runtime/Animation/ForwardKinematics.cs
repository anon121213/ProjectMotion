using MotionMatching.Bvh;
using Unity.Mathematics;

namespace MotionMatching.Animation
{
  public static class ForwardKinematics
  {
    public static void ComputePositions(in BvhData data, int frame, float3[] positions)
    {
      int motionStartIndex = frame * data.ChannelTypes.Length;
      int motionIndex = 0;

      for (int joint = 0; joint < data.Parents.Length; joint++)
      {
        int parent = data.Parents[joint];
        float3 position = data.Offsets[joint]; 
        
        if (parent >= 0)
          position += positions[parent];

        for (int chanel = 0; chanel < data.ChannelCount[joint]; chanel++)
        {
          switch (data.ChannelTypes[data.ChannelStart[joint] + chanel])
          {
            case BvhChannel.XPosition:
              position.x += data.Motion[motionStartIndex + motionIndex];
              break;

            case BvhChannel.YPosition:
              position.y += data.Motion[motionStartIndex + motionIndex];
              break;

            case BvhChannel.ZPosition:
              position.z += data.Motion[motionStartIndex + motionIndex];
              break;
          }

          motionIndex++;
        }

        positions[joint] = position;
      }
    }
  }
}