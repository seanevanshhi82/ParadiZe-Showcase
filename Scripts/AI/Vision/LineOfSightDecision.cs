using System.Collections.Generic;
using MalbersAnimations.Controller.AI;
using UnityEngine;

namespace ParadiZe.AI.Vision
{
    /// <summary>
    /// Malbers AI Brain decision that uses the character's <see cref="VisionCone"/> (cone + chest/ankle raycasts)
    /// instead of Malbers' single-ray Look decision. Malbers' Look decision is untouched and still available.
    ///
    /// Find Visible Target: true when the cone currently sees a valid target; on the transition it is given to
    ///   the AI with SetTarget (like Look's Assign Target / Move To Target).
    /// Current Target Visible: true while the brain's current target is inside the cone with a clear ray.
    /// Current Target Lost: true when there is no target, it died, or it has been out of sight for Lose Sight Time.
    ///
    /// If the character has no VisionCone, one is added at runtime with this decision's Range / Angle.
    /// </summary>
    [CreateAssetMenu(menuName = "Malbers Animations/Pluggable AI/Decision/ParadiZe Line Of Sight", order = -100)]
    public class LineOfSightDecision : MAIDecision
    {
        public enum Check { FindVisibleTarget, CurrentTargetVisible, CurrentTargetLost }

        public override string DisplayName => "ParadiZe/Line Of Sight";

        public Check check = Check.FindVisibleTarget;

        [Tooltip("Find Visible Target: give the found target to the AI.")]
        public bool AssignTarget = true;
        [Tooltip("Find Visible Target: also start moving to it.")]
        public bool MoveToTarget = true;
        [Tooltip("Current Target Lost: seconds out of sight before it counts as lost.")]
        public float LoseSightTime = 2f;

        [Header("Only used when the character has no Vision Cone")]
        public float Range = 20f;
        [Range(1f, 360f)] public float Angle = 120f;

        // per-brain state (the decision asset is shared by every AI using it)
        static readonly Dictionary<MAnimalBrain, VisionCone> s_Cones = new();
        static readonly Dictionary<MAnimalBrain, float> s_LastSeen = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_Cones.Clear(); s_LastSeen.Clear(); }   // domain reload is off

        void Reset() => Description = "Cone of vision with chest + ankle raycasts (crouching / crawling targets behind cover are not seen).";

        public override void PrepareDecision(MAnimalBrain brain, int index)
        {
            Cone(brain);
            s_LastSeen[brain] = Time.time;
        }

        public override bool Decide(MAnimalBrain brain, int index)
        {
            var cone = Cone(brain);
            if (cone == null) return false;
            float age = Mathf.Max(0.02f, interval.Value * 0.5f);

            switch (check)
            {
                case Check.FindVisibleTarget:
                    cone.ScanIfStale(age);
                    return cone.Current != null && cone.SeesCurrentNow;

                case Check.CurrentTargetVisible:
                    return brain.Target != null && !VisionCone.IsDead(brain.Target) && cone.CanSee(brain.Target);

                case Check.CurrentTargetLost:
                {
                    var id = brain;
                    if (brain.Target == null || VisionCone.IsDead(brain.Target)) return true;
                    if (cone.CanSee(brain.Target)) { s_LastSeen[id] = Time.time; return false; }
                    if (!s_LastSeen.TryGetValue(id, out float t)) { s_LastSeen[id] = t = Time.time; }
                    return Time.time - t > LoseSightTime;
                }
            }
            return false;
        }

        public override void FinishDecision(MAnimalBrain brain, int index)
        {
            if (check != Check.FindVisibleTarget || !AssignTarget) return;
            var cone = Cone(brain);
            if (cone == null || cone.Current == null) return;
            if (brain.AIControl != null && brain.AIControl.Target != cone.Current)
                brain.AIControl.SetTarget(cone.Current, MoveToTarget);
        }

        VisionCone Cone(MAnimalBrain brain)
        {
            var id = brain;
            if (s_Cones.TryGetValue(id, out var c) && c != null) return c;
            var root = brain.Animal != null ? brain.Animal.gameObject : brain.gameObject;
            c = root.GetComponentInChildren<VisionCone>();
            if (c == null)
            {
                c = root.AddComponent<VisionCone>();
                c.Range = Range;
                c.Angle = Angle;
                c.AssignToAI = VisionCone.AIAssign.Off; // this decision assigns
                if (brain.Eyes != null) c.Eyes = brain.Eyes;
            }
            s_Cones[id] = c;
            return c;
        }

#if UNITY_EDITOR
        public override void DrawGizmos(MAnimalBrain brain)
        {
            if (brain == null) return;
            var root = brain.Animal != null ? brain.Animal.transform : brain.transform;
            var cone = root.GetComponentInChildren<VisionCone>();
            float range = cone != null ? cone.Range : Range, angle = cone != null ? cone.Angle : Angle;
            Vector3 eye = brain.Eyes != null ? brain.Eyes.position : root.position + Vector3.up * 1.6f;
            Vector3 fwd = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
            Vector3 left = Quaternion.Euler(0, -angle * 0.5f, 0) * fwd;
            UnityEditor.Handles.color = new Color(1f, 0.85f, 0.1f, 0.08f);
            UnityEditor.Handles.DrawSolidArc(eye, Vector3.up, left, angle, range);
        }
#endif
    }
}
