using System.Collections.Generic;
using MotionMatching.Animation;
using MotionMatching.Features;
using Unity.Mathematics;
using UnityEditor;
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

    // The root bone of an Unreal skeleton has its Z axis up.
    private static readonly Quaternion RootAxes = Quaternion.Euler(-90f, 0f, 0f);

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

      var root = GetRootCurves(clip);

      // With a motion node Unity stores the pose relative to where the root bone starts. The rotation is put back here.
      // The place stays shifted for the whole clip, which is fine: only differences between frames are used.
      if (root != null)
        animator.transform.rotation = GetRootRotation(root, 0f);

      var playable = AnimationPlayableUtilities.PlayClip(animator, clip, out var graph);
      graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

      var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
      var hipsIndex = bones.IndexOf(hips);
      var frameCount = Mathf.RoundToInt(clip.length * clip.frameRate) + 1;
      
      var rotations = new quaternion[frameCount * bones.Count];
      var hipsPositions = new float3[frameCount];
      var headings = new quaternion[frameCount];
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

        var facing = root != null
          ? GetRootRotation(root, frame / clip.frameRate) * Quaternion.Inverse(RootAxes)
          : worldRotations[hipsIndex];

        headings[frame] = CharacterSpace.GetHeading(facing);
      }

      var frameTime = 1f / clip.frameRate;
      
      graph.Destroy();
      Object.DestroyImmediate(animator.gameObject);
      return new SkeletonClip(names.ToArray(), parents, offsets, frameTime, frameCount, hipsIndex, rotations, hipsPositions, headings);
    }

    private static AnimationCurve[] GetRootCurves(AnimationClip clip)
    {
      if (!clip.hasMotionCurves)
        return null;

      var curves = new AnimationCurve[4];

      for (var i = 0; i < curves.Length; i++)
        curves[i] = AnimationUtility.GetEditorCurve(clip, "", typeof(Animator), $"MotionQ.{"xyzw"[i]}");

      return curves;
    }

    private static Quaternion GetRootRotation(AnimationCurve[] curves, float time) =>
      new(curves[0].Evaluate(time), curves[1].Evaluate(time), curves[2].Evaluate(time), curves[3].Evaluate(time));

    private static int FindParent(List<Transform> bones, Transform bone)
    {
      var parent = bone.parent;
      while (parent && !bones.Contains(parent))
        parent = parent.parent;

      return bones.IndexOf(parent);
    }
  }
}