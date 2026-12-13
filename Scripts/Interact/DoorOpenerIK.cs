using System;
using UnityEngine;

namespace ParadiZe.Interact
{
    /// <summary>
    /// (Claude 2026-11-26, Sean: doors that open with the interact input, hand reaches for the handle first.)
    /// Procedural hand IK: moves one hand to a world point (a door handle) with a two-bone arm solve that runs after the
    /// Animator / Malbers IK (late LateUpdate), so no IK pass or animation is needed. Blends in, tells the caller when the
    /// hand arrives, follows the point while the door swings, then blends back out.
    /// Added by Character Setup (Survivor); a ParadiZeDoor also adds it at runtime to a humanoid opener that has none.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    [AddComponentMenu("ParadiZe/Interact/Door Opener IK")]
    public class DoorOpenerIK : MonoBehaviour
    {
        [Tooltip("Seconds for the hand to reach the handle.")]
        public float reachTime = 0.3f;
        [Tooltip("Seconds the hand stays on the handle once the door starts moving.")]
        public float holdTime = 0.45f;
        [Tooltip("Seconds for the hand to go back to the animation.")]
        public float releaseTime = 0.3f;
        [Tooltip("The hand lets go early if the handle gets this many arm lengths away from the shoulder.")]
        public float letGoDistance = 1.15f;
        [Tooltip("The wrist stops this far short of the handle, so the palm (not the wrist) is on it.")]
        public float palmOffset = 0.07f;

        Animator anim;
        Transform[] right, left;      // upper arm, forearm, hand
        Transform[] arm;              // the arm in use
        Func<Vector3> target;
        Action onGrab;
        float weight, holdTimer;
        enum Phase { Idle, Reach, Hold, Release }
        Phase phase;

        public bool Busy => phase == Phase.Reach;

        void Awake() { Init(); }

        bool Init()
        {
            if (anim != null) return right != null;
            anim = GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) return false;
            right = Bones(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            left = Bones(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            return right != null || left != null;
        }

        Transform[] Bones(HumanBodyBones a, HumanBodyBones b, HumanBodyBones c)
        {
            var t = new[] { anim.GetBoneTransform(a), anim.GetBoneTransform(b), anim.GetBoneTransform(c) };
            return t[0] && t[1] && t[2] ? t : null;
        }

        /// <summary> Reach for target(). onGrab runs once when the hand arrives (or right away if this character can't do IK). </summary>
        public void Reach(Func<Vector3> targetPoint, Action grabbed)
        {
            if (!Init() || targetPoint == null) { grabbed?.Invoke(); return; }
            Vector3 p = targetPoint();
            arm = right ?? left;
            if (right != null && left != null)   // use the hand on the handle's side of the body
                arm = Vector3.Dot(p - transform.position, transform.right) >= 0f ? right : left;
            target = targetPoint;
            onGrab = grabbed;
            phase = Phase.Reach;
        }

        void LateUpdate()
        {
            if (phase == Phase.Idle || arm == null) return;
            float dt = Time.deltaTime;
            Vector3 p = target();
            float armLen = Vector3.Distance(arm[0].position, arm[1].position) + Vector3.Distance(arm[1].position, arm[2].position);
            bool tooFar = Vector3.Distance(arm[0].position, p) > armLen * letGoDistance;

            switch (phase)
            {
                case Phase.Reach:
                    weight = Mathf.MoveTowards(weight, 1f, dt / Mathf.Max(0.01f, reachTime));
                    if (weight >= 1f || tooFar) { phase = Phase.Hold; holdTimer = holdTime; Grab(); }
                    break;
                case Phase.Hold:
                    holdTimer -= dt;
                    if (holdTimer <= 0f || tooFar) phase = Phase.Release;
                    break;
                case Phase.Release:
                    weight = Mathf.MoveTowards(weight, 0f, dt / Mathf.Max(0.01f, releaseTime));
                    if (weight <= 0f) { phase = Phase.Idle; return; }
                    break;
            }
            Vector3 toward = (arm[0].position - p).normalized;
            Solve(arm, p + toward * palmOffset, Mathf.SmoothStep(0f, 1f, weight));
        }

        void Grab() { var g = onGrab; onGrab = null; g?.Invoke(); }

        void OnDisable() { if (onGrab != null) Grab(); phase = Phase.Idle; weight = 0f; }

        /// <summary> Two-bone IK: bend the elbow to the right length, aim the arm at the target, keep the elbow pointing down / out. </summary>
        void Solve(Transform[] b, Vector3 t, float w)
        {
            if (w <= 0f) return;
            Transform a = b[0], m = b[1], c = b[2];
            Quaternion aLoc = a.localRotation, mLoc = m.localRotation, cRot = c.rotation;
            Vector3 elbowAnim = m.position;

            float la = Vector3.Distance(a.position, m.position), lb = Vector3.Distance(m.position, c.position);
            float d = Mathf.Clamp(Vector3.Distance(a.position, t), 0.01f, (la + lb) * 0.999f);

            // 1) elbow angle
            Vector3 u = a.position - m.position, v = c.position - m.position;
            Vector3 n = Vector3.Cross(u, v);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(u, -transform.up);
            float cur = Vector3.Angle(u, v);
            float want = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - d * d) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
            m.rotation = Quaternion.AngleAxis(want - cur, n.normalized) * m.rotation;

            // 2) aim the whole arm at the target
            a.rotation = Quaternion.FromToRotation(c.position - a.position, t - a.position) * a.rotation;

            // 3) swing the elbow (around the shoulder-target line) toward the hint: animated elbow, a bit down and out
            Vector3 axis = (t - a.position).normalized;
            float side = Vector3.Dot(elbowAnim - a.position, transform.right) >= 0f ? 1f : -1f;
            Vector3 hint = elbowAnim - transform.up * 0.25f + transform.right * side * 0.15f;
            Vector3 e = Vector3.ProjectOnPlane(m.position - a.position, axis), h = Vector3.ProjectOnPlane(hint - a.position, axis);
            if (e.sqrMagnitude > 1e-6f && h.sqrMagnitude > 1e-6f)
                a.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(e, h, axis), axis) * a.rotation;

            // blend with the animation
            if (w < 1f)
            {
                Quaternion aIK = a.localRotation, mIK = m.localRotation;
                a.localRotation = Quaternion.Slerp(aLoc, aIK, w);
                m.localRotation = Quaternion.Slerp(mLoc, mIK, w);
            }
            c.rotation = cRot;   // hand keeps its animated world rotation
        }
    }
}
