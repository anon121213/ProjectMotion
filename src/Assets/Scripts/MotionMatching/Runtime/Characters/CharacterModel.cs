using System;
using MotionMatching.Features;
using Unity.Mathematics;
using UnityEngine;

namespace MotionMatching.Characters
{
  internal sealed class CharacterModel : MonoBehaviour
  {
    [Serializable]
    private struct JointBone
    {
      [field: SerializeField] public string Joint { get; private set; }
      [field: SerializeField] public HumanBodyBones Bone { get; private set; }

      public JointBone(string joint, HumanBodyBones bone)
      {
        Joint = joint;
        Bone = bone;
      }
    }
    
    [SerializeField] private Animator _animator;
    [SerializeField] private JointBone[] _bones =
    {
      new("Hips", HumanBodyBones.Hips),
      new("Chest", HumanBodyBones.Spine),
      new("Chest2", HumanBodyBones.Chest),
      new("Chest4", HumanBodyBones.UpperChest),
      new("Neck", HumanBodyBones.Neck),
      new("Head", HumanBodyBones.Head),
      new("LeftCollar", HumanBodyBones.LeftShoulder),
      new("LeftShoulder", HumanBodyBones.LeftUpperArm),
      new("LeftElbow", HumanBodyBones.LeftLowerArm),
      new("LeftWrist", HumanBodyBones.LeftHand),
      new("LeftHip", HumanBodyBones.LeftUpperLeg),
      new("LeftKnee", HumanBodyBones.LeftLowerLeg),
      new("LeftAnkle", HumanBodyBones.LeftFoot),
      new("LeftToe", HumanBodyBones.LeftToes),
      new("RightCollar", HumanBodyBones.RightShoulder),
      new("RightShoulder", HumanBodyBones.RightUpperArm),
      new("RightElbow", HumanBodyBones.RightLowerArm),
      new("RightWrist", HumanBodyBones.RightHand),
      new("RightHip", HumanBodyBones.RightUpperLeg),
      new("RightKnee", HumanBodyBones.RightLowerLeg),
      new("RightAnkle", HumanBodyBones.RightFoot),
      new("RightToe", HumanBodyBones.RightToes),
    };

    private Transform[] _transforms;
    private Quaternion[] _defaultRotations;
    private int[] _jointIndexes;

    public void Initialize(string[] jointNames)
    {
      _transforms = new Transform[_bones.Length];
      _defaultRotations = new Quaternion[_bones.Length];
      _jointIndexes = new int[_bones.Length];
      var isHumanoid = Array.IndexOf(jointNames, nameof(HumanBodyBones.LeftUpperLeg)) >= 0;
      
      for (var i = 0; i < _bones.Length; i++)
      {
        var bone = _animator.GetBoneTransform(_bones[i].Bone);
        if (!bone)
        {
          Debug.LogError($"Could not find bone '{_bones[i].Bone}'.");
          continue;
        }
        
        _defaultRotations[i] = bone.rotation;
        _transforms[i] = bone;
        var joint = isHumanoid ? _bones[i].Bone.ToString() : _bones[i].Joint;
        _jointIndexes[i] = Array.IndexOf(jointNames, joint);
      }
    }

    public void SetPose(ReadOnlySpan<quaternion> rotations, ReadOnlySpan<float3> positions, float3 rootPosition, quaternion heading)
    {
      for (var i = 0; i < _transforms.Length; i++)
      {
        if (!_transforms[i])
          continue;
        
        _transforms[i].rotation = math.mul(heading, rotations[_jointIndexes[i]]) * _defaultRotations[i];

        if (_bones[i].Bone == HumanBodyBones.Hips)
        {
          _transforms[i].position = CharacterSpace.GetWorldPosition(positions[_jointIndexes[i]], rootPosition, heading);
        }
      }
    }
  }
}