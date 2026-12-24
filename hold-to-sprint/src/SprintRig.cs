using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoldToSprint
{
    // A separate procedural animation evaluated after the game's legacy Animation.
    // Use character space: the various model roots have different import rotations.
    internal sealed class SprintRig
    {
        private readonly Transform pelvis, spine, chest, neck, head;
        private readonly Side left, right;
        private readonly Transform[] joints;
        private readonly Quaternion[] saved;
        private Vector3 savedPosition;
        private bool posed;

        private sealed class Side
        {
            internal readonly Transform Thigh, Calf, Foot, Shoulder, Elbow;
            internal readonly float Upper, Lower, Sole;

            internal Side(Dictionary<string, Transform> bones, string side)
            {
                Thigh = bones[side + "Thigh"];
                Calf = bones[side + "Calf"];
                Foot = bones[side + "Foot"];
                Shoulder = bones[side + "UpperArm"];
                Elbow = bones[side + "Forearm"];
                Transform toe = bones[side + "Toe0"];
                Upper = Vector3.Distance(Thigh.position, Calf.position);
                Lower = Vector3.Distance(Calf.position, Foot.position);
                Sole = -toe.localPosition.x * Foot.lossyScale.x + .012f * (Upper + Lower);
                if (Upper < .01f || Lower < .01f || Calf.localPosition.x >= 0 || Foot.localPosition.x >= 0)
                    throw new ArgumentException("Unsupported leg axes");
            }

            internal void Pose(LegPose pose, float sign, float weight, Settings settings,
                               Quaternion facing, Quaternion legBasis)
            {
                // Stock rigs point the thigh and shin down local -X. Point the foot
                // separately so the ankle can roll through toe-off and heel recovery.
                Blend(Thigh, facing * Quaternion.Euler(-pose.Thigh, 0, 0) * legBasis, weight);
                Blend(Calf, facing * Quaternion.Euler(-pose.Calf, 0, 0) * legBasis, weight);
                Blend(Foot, facing * Quaternion.Euler(pose.Foot, sign * 4, 0) * legBasis, weight);

                if (settings.ArmWeight == 0) return;
                float swing = pose.Swing;
                float armWeight = weight * settings.ArmWeight;
                Aim(Shoulder, facing * Quaternion.Euler(-swing, 0, sign * 12) * Vector3.down, armWeight);
                Aim(Elbow, facing * Quaternion.Euler(-swing - pose.ElbowBend, 0, sign * 6) * Vector3.down, armWeight);
            }
        }

        internal SprintRig(Animation animation)
        {
            Transform[] all = animation.GetComponentsInChildren<Transform>(true);
            string prefix = null;
            foreach (Transform bone in all)
            {
                if (!bone.name.EndsWith(" Pelvis", StringComparison.Ordinal)) continue;
                prefix = bone.name.Substring(0, bone.name.Length - "Pelvis".Length);
                break;
            }
            if (prefix == null) throw new ArgumentException("No compatible pelvis");

            // Preserve spaces in the prefix, including the two spaces in Jaune's rig.
            var bones = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (Transform bone in all)
                if (bone.name.StartsWith(prefix, StringComparison.Ordinal))
                    bones[bone.name.Substring(prefix.Length)] = bone;
            pelvis = bones["Pelvis"];
            spine = bones["Spine"];
            chest = bones["Spine1"];
            neck = bones["Neck"];
            head = bones["Head"];
            left = new Side(bones, "L ");
            right = new Side(bones, "R ");
            joints = new Transform[] { pelvis, spine, chest, neck, head,
                left.Thigh, left.Calf, left.Foot, left.Shoulder, left.Elbow,
                right.Thigh, right.Calf, right.Foot, right.Shoulder, right.Elbow };
            saved = new Quaternion[joints.Length];
        }

        private static void Blend(Transform bone, Quaternion target, float weight)
        {
            bone.rotation = Quaternion.Slerp(bone.rotation, target, weight);
        }

        private static void Aim(Transform bone, Vector3 direction, float weight)
        {
            Quaternion original = bone.rotation;
            Blend(bone, Quaternion.FromToRotation(original * Vector3.left, direction) * original, weight);
        }

        internal void Restore()
        {
            if (!posed) return;
            posed = false;
            if (pelvis != null) pelvis.localPosition = savedPosition;
            for (int i = 0; i < joints.Length; i++)
                if (joints[i] != null) joints[i].localRotation = saved[i];
        }

        internal void Play(Transform player, Sprint sprint, Settings s)
        {
            for (int i = 0; i < joints.Length; i++) saved[i] = joints[i].localRotation;
            savedPosition = pelvis.localPosition;
            posed = true;

            float phase = sprint.Phase, weight = sprint.Weight;
            float height = LegPose.HipHeight(s, phase);
            LegPose l = LegPose.Sample(s, phase, height, left.Upper, left.Lower);
            LegPose r = LegPose.Sample(s, phase + .5f, height, right.Upper, right.Lower);
            float twist = (l.Arm - r.Arm) * .5f * s.Twist;
            float lean = s.Lean + (.92f - height) * 24;
            float bank = -s.TurnLean * sprint.Bank;
            Quaternion facing = player.rotation;
            Quaternion back = Quaternion.LookRotation(Vector3.left, Vector3.forward);
            Quaternion legs = Quaternion.LookRotation(Vector3.right, Vector3.forward);
            // Capture the animated chest before moving any of its parents.
            // Local -X points up the torso. Tilt this axis into the custom lean
            // without replacing the game's rotation around it.
            Quaternion gameChest = chest.rotation;
            Vector3 torsoUp = facing * Quaternion.Euler(lean, 0, bank) * Vector3.up;
            Quaternion leanedChest = Quaternion.FromToRotation(gameChest * Vector3.left, torsoUp) * gameChest;
            if (s.ArmWeight > 0)
                leanedChest = Quaternion.Slerp(leanedChest,
                    facing * Quaternion.Euler(lean, twist, bank) * back, s.ArmWeight);

            // Both clavicles descend from Neck. Keep their shared frame so the
            // support hand stays on the weapon when the custom torso banks.
            Quaternion gameNeck = neck.rotation;
            // Spine also parents both thighs. Pose it before solving the leg chains.
            Blend(pelvis, facing * Quaternion.Euler(lean * .22f, -twist * .6f, 0) * back, weight);
            Blend(spine, facing * Quaternion.Euler(lean * .72f, -twist * .4f, bank * .4f) * back, weight);
            chest.rotation = Quaternion.Slerp(gameChest, leanedChest, weight);
            if (s.ArmWeight == 0) neck.rotation = gameNeck;
            else
            {
                Blend(neck, facing * Quaternion.Euler(lean * .62f, twist * .65f, bank * .8f) * back, weight);
                if (s.ArmWeight < 1) Blend(neck, gameNeck, 1 - s.ArmWeight);
            }
            Blend(head, facing * Quaternion.Euler(lean * .22f, twist * .25f, bank * .5f) * back, weight);

            float length = (left.Upper + left.Lower + right.Upper + right.Lower) * .5f;
            float y = height * length + (left.Sole + right.Sole) * .5f;
            float sway = -.028f * length * Mathf.Cos(phase * 2 * Mathf.PI);
            Vector3 target = player.position + facing * new Vector3(sway, y, -.045f * length);
            Vector3 hips = (left.Thigh.position + right.Thigh.position) * .5f;
            pelvis.position += weight * (target - hips);
            left.Pose(l, -1, weight, s, facing, legs);
            right.Pose(r, 1, weight, s, facing, legs);
        }
    }
}
