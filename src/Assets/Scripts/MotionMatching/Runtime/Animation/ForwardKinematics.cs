using MotionMatching.Bvh;
using Unity.Mathematics;

namespace MotionMatching.Animation
{
  internal static class ForwardKinematics
  {
    public static void ComputePose(in BvhData data, int frame, float3[] positions, quaternion[] rotations)
    {
      ReadLocalPose(data, frame, positions, rotations);
      LocalToWorld(data.Parents, positions, rotations);
    }

    public static void ReadLocalPose(in BvhData data, int frame, float3[] positions, quaternion[] rotations)
    {
      var motionStartIndex = frame * data.ChannelTypes.Length;
      for (var joint = 0; joint < data.Parents.Length; joint++)
      {
        var position = data.Offsets[joint];
        var rotation = GetLocalRotation(data, frame, joint);

        for (var channel = 0; channel < data.ChannelCount[joint]; channel++)
        {
          var channelIndex = data.ChannelStart[joint] + channel;

          switch (data.ChannelTypes[channelIndex])
          {
            case BvhChannel.XPosition:
              position.x += data.Motion[motionStartIndex + channelIndex];
              break;

            case BvhChannel.YPosition:
              position.y += data.Motion[motionStartIndex + channelIndex];
              break;

            case BvhChannel.ZPosition:
              position.z += data.Motion[motionStartIndex + channelIndex];
              break;
          }
        }

        positions[joint] = position;
        rotations[joint] = rotation;
      }
    }

    public static void ComputePose(in SkeletonClip data, int frame, float3[] positions, quaternion[] rotations)
    {
      ReadLocalPose(data, frame, positions, rotations);
      LocalToWorld(data.Parents, positions, rotations);
    }

    public static void ReadLocalPose(in SkeletonClip data, int frame, float3[] positions, quaternion[] rotations)
    {
      for (var joint = 0; joint < data.Parents.Length; joint++)
      {
        var position = data.Offsets[joint];
        var rotation = data.Rotations[rotations.Length * frame + joint];

        positions[joint] = position;
        rotations[joint] = rotation;
      }

      positions[data.HipsIndex] = data.HipsPositions[frame];
    }

    public static void LocalToWorld(int[] parents, float3[] positions, quaternion[] rotations)
    {
      for (var joint = 0; joint < parents.Length; joint++)
      {
        var parent = parents[joint];
        var position = positions[joint];
        var rotation = rotations[joint];

        if (parent >= 0)
        {
          position = positions[parent] + math.mul(rotations[parent], position);
          rotation = math.mul(rotations[parent], rotation);
        }

        positions[joint] = position;
        rotations[joint] = rotation;
      }
    }

    public static quaternion GetLocalRotation(in BvhData data, int frame, int joint)
    {
      var motionStartIndex = frame * data.ChannelTypes.Length;
      quaternion rotation = quaternion.identity;

      for (var channel = 0; channel < data.ChannelCount[joint]; channel++)
      {
        var channelIndex = data.ChannelStart[joint] + channel;

        switch (data.ChannelTypes[channelIndex])
        {
          case BvhChannel.XRotation:
            rotation = math.mul(rotation,
              quaternion.RotateX(math.radians(data.Motion[motionStartIndex + channelIndex])));
            break;

          case BvhChannel.YRotation:
            rotation = math.mul(rotation,
              quaternion.RotateY(math.radians(data.Motion[motionStartIndex + channelIndex])));
            break;

          case BvhChannel.ZRotation:
            rotation = math.mul(rotation,
              quaternion.RotateZ(math.radians(data.Motion[motionStartIndex + channelIndex])));
            break;
        }
      }

      return rotation;
    }
  }
}