using System.Collections.Generic;
using MotionMatching.Animation;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Playables;

namespace MotionMatching.Editor
{
  internal static class HumanoidClipBaker
  {
    private static readonly HumanBodyBones[] Bones =
    {
      HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest,
      HumanBodyBones.Neck, HumanBodyBones.Head,
      HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
      HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
      HumanBodyBones.RightHand,
      HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
      HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
    };

    public static SkeletonClip Bake(AnimationClip clip, Animator model)
    {
      var animator = Object.Instantiate(model);
      animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

      var bones = new List<Transform>();
      var names = new List<string>();

      foreach (var humanBone in Bones)
      {
        var bone = animator.GetBoneTransform(humanBone);
        if (!bone)
          continue;

        bones.Add(bone);
        names.Add(humanBone.ToString());
      }

      var parents = new int[bones.Count];
      var offsets = new float3[bones.Count];
      var defaultRotations = new quaternion[bones.Count];

      for (var i = 0; i < bones.Count; i++)
      {
        parents[i] = FindParent(bones, bones[i]);

        if (parents[i] >= 0)
          offsets[i] = bones[i].position - bones[parents[i]].position;
        
        defaultRotations[i] = bones[i].rotation;

        Debug.Log($"{names[i]}: parent {(parents[i] < 0 ? "none" : names[parents[i]])}, offset {offsets[i]}");
      }

      var playable = AnimationPlayableUtilities.PlayClip(animator, clip, out var graph);
      graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

      var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
      var frameCount = Mathf.RoundToInt(clip.length * clip.frameRate) + 1;
      
      var rotations = new quaternion[frameCount * bones.Count];
      var hipsPositions = new float3[frameCount];
      var worldRotations = new Quaternion[bones.Count];
      
      for (var frame = 0; frame < frameCount; frame++)
      {
        playable.SetTime(frame / clip.frameRate);
        graph.Evaluate();

        hipsPositions[frame] = hips.position;

        for (var i = 0; i < bones.Count; i++)
        {
          worldRotations[i] = bones[i].rotation * math.inverse(defaultRotations[i]);

          var local = worldRotations[i];
          if (parents[i] >= 0)
            local = math.inverse(worldRotations[parents[i]]) * worldRotations[i];

          rotations[bones.Count * frame + i] = local;
        }
      }

      var frameTime = 1f / clip.frameRate;
      var hipsIndex = bones.IndexOf(hips);
      
      graph.Destroy();
      Object.DestroyImmediate(animator.gameObject);
      return new SkeletonClip(names.ToArray(), parents, offsets, frameTime, frameCount, hipsIndex, rotations, hipsPositions);
    }

    private static int FindParent(List<Transform> bones, Transform bone)
    {
      var parent = bone.parent;
      while (parent && !bones.Contains(parent))
        parent = parent.parent;

      return bones.IndexOf(parent);
    }
  }
}