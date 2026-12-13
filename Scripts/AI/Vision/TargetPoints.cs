using UnityEngine;

namespace ParadiZe.AI.Vision
{
    /// <summary>
    /// (Claude 2026-11-19, Sean) Aim / hit markers on a character: "Target Point Head" (child of the head bone, centre of the
    /// head) and "Target Point Chest" (child of the chest bone). They follow the animation, so later headshots / random
    /// critical hits can aim at or test against them. Baked into prefabs by ParadiZe > AI > Target Points; any humanoid
    /// without them gets them created at runtime the first time they are asked for.
    /// </summary>
    public static class TargetPoints
    {
        public const string HeadName = "Target Point Head";
        public const string ChestName = "Target Point Chest";
        const float HeadCentreUp = 0.09f;   // head bone pivot is at the neck; centre of the skull is a bit above

        public static Transform Head(Transform root) => Get(root, true);
        public static Transform Chest(Transform root) => Get(root, false);

        /// <summary> Finds the marker under the character, or creates it on the bone (returns null for non-humanoids). </summary>
        public static Transform Get(Transform root, bool head)
        {
            if (root == null) return null;
            string n = head ? HeadName : ChestName;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return Create(root, head);
        }

        /// <summary> Adds both markers if missing. Returns how many were added. </summary>
        public static int Ensure(Transform root)
        {
            int added = 0;
            foreach (bool head in new[] { true, false })
            {
                string n = head ? HeadName : ChestName;
                bool has = false;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) { has = true; break; }
                if (!has && Create(root, head) != null) added++;
            }
            return added;
        }

        static Transform Create(Transform root, bool head)
        {
            var anim = root.GetComponentInChildren<Animator>(true);
            Transform bone = null;
            if (anim != null && anim.isHuman && anim.avatar != null)
            {
                if (head) bone = anim.GetBoneTransform(HumanBodyBones.Head);
                else
                {
                    bone = anim.GetBoneTransform(HumanBodyBones.UpperChest);
                    if (bone == null) bone = anim.GetBoneTransform(HumanBodyBones.Chest);
                    if (bone == null) bone = anim.GetBoneTransform(HumanBodyBones.Spine);
                }
            }
            if (bone == null) bone = LineOfSight.FindHead(root) is Transform h && head ? h : null;
            if (bone == null) return null;
            var go = new GameObject(head ? HeadName : ChestName);
            go.transform.SetParent(bone, false);
            go.transform.position = head ? bone.position + root.up * HeadCentreUp * root.lossyScale.y : bone.position;
            go.transform.rotation = root.rotation;
            go.layer = bone.gameObject.layer;
            return go.transform;
        }
    }
}
