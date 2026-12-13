// Missing Limbs (2026-11-21 Claude, Sean's ask): hide limbs on a Humanoid character by shrinking the limb's top bone (upper arm /
// upper leg) to almost nothing, so the whole limb (and its hand / foot) disappears and only the stump remains. The skeleton and
// avatar stay complete, so every Humanoid animation still plays. Re-applied after the Animator each frame (LateUpdate), since some
// clips / IK can touch scale. Used by Screamer 2 (both arms). A model whose mesh already lacks a limb (Screamer 1) needs nothing.
using UnityEngine;

namespace ParadiZe.Infected
{
    [AddComponentMenu("ParadiZe/Infected/Missing Limbs")]
    [DisallowMultipleComponent]
    public class MissingLimbs : MonoBehaviour
    {
        public bool leftArm, rightArm, leftLeg, rightLeg;
        [Tooltip("Scale given to a hidden limb's top bone (tiny but not 0, so physics / IK never divide by zero).")]
        public float hiddenScale = 0.001f;

        Animator anim; Transform la, ra, ll, rl;

        void Awake() { Find(); }

        void Find()
        {
            anim = GetComponentInChildren<Animator>(true);
            if (anim == null || !anim.isHuman) return;
            la = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            ra = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            ll = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rl = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        }

        void LateUpdate()
        {
            if (anim == null) return;
            Set(la, leftArm); Set(ra, rightArm); Set(ll, leftLeg); Set(rl, rightLeg);
        }

        void Set(Transform t, bool hide) { if (t != null && hide) t.localScale = Vector3.one * hiddenScale; }

        void OnValidate() { if (!Application.isPlaying) return; Find(); }
    }
}
