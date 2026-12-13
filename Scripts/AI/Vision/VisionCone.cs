using System;
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Controller.AI;
using UnityEngine;
using UnityEngine.Events;

namespace ParadiZe.AI.Vision
{
    /// <summary>
    /// Cone-of-vision for NPCs and infected (Malbers AI characters).
    ///
    /// Every <see cref="ScanInterval"/> seconds:
    ///  1. An overlap on <see cref="TargetLayers"/> only GATHERS candidates (it never decides anything by itself).
    ///  2. Each candidate's chest and ankle points (from its animated bones, see <see cref="LineOfSight"/>) must be inside
    ///     the cone (range + angle) AND have a clear raycast from the eyes. Any one clear point = seen.
    ///     With <see cref="LookFromLow"/> the same rays are also cast from ankle height on the viewer (crawlers).
    ///  3. Inside <see cref="CloseSenseRadius"/> the angle is ignored (it notices you behind it), but a clear ray is
    ///     still required unless <see cref="CloseSenseNeedsSight"/> is off.
    ///
    /// Malbers integration: the closest seen target can be handed to MAnimalAIControl.SetTarget (see <see cref="AssignToAI"/>),
    /// and the "ParadiZe/Line Of Sight" brain decision (<see cref="LineOfSightDecision"/>) uses this component.
    /// Dead characters (Malbers Death state, Corpse layer, dead infected) are ignored.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/AI/Vision Cone")]
    public class VisionCone : MonoBehaviour
    {
        public enum AIAssign { Off, WhenNoBrain, Always }

        [Header("Eyes")]
        [Tooltip("Where the rays start. Empty = Malbers brain Eyes, else the head bone, else pivot + Eye Height.")]
        public Transform Eyes;
        public float EyeHeight = 1.6f;
        [Tooltip("Cone faces the character's forward (true) or the Eyes transform's forward (false; head bones often point the wrong way).")]
        public bool UseBodyForward = true;
        [Tooltip("Also cast rays from ankle height on this character (sees under cars / low gaps, useful for crawlers).")]
        public bool LookFromLow = false;
        public float LowEyeHeight = 0.3f;

        [Header("Cone")]
        public float Range = 20f;
        [Range(1f, 360f)] public float Angle = 120f;
        [Tooltip("Half-angle limit up / down from the eyes (90 = no limit).")]
        [Range(5f, 90f)] public float VerticalHalfAngle = 70f;
        [Tooltip("Notices targets this close in ANY direction. Still raycast-checked unless the toggle below is off.")]
        public float CloseSenseRadius = 1.5f;
        public bool CloseSenseNeedsSight = true;
        [Tooltip("Also aim a ray at the target's head (3 rays instead of 2).")]
        public bool AimAtHead = false;

        [Header("Layers (auto-wired by name when ticked)")]
        public bool AutoWireLayers = true;
        [Tooltip("Layers whose characters can be seen.")]
        public LayerMask TargetLayers;
        [Tooltip("Layers that block sight. Target + own colliders never block.")]
        public LayerMask BlockerLayers;

        [Header("Timing / memory")]
        public float ScanInterval = 0.2f;
        [Tooltip("Seconds a target stays 'current' after it was last seen.")]
        public float LoseSightTime = 2f;

        [Header("Malbers AI")]
        [Tooltip("Give the closest seen target to MAnimalAIControl.SetTarget. WhenNoBrain = only if there is no MAnimalBrain " +
                 "(a brain should use the Line Of Sight decision instead).")]
        public AIAssign AssignToAI = AIAssign.WhenNoBrain;
        public bool MoveToTarget = true;
        [Tooltip("Clear the AI target when the current target has been out of sight for Lose Sight Time.")]
        public bool ClearAITargetWhenLost = false;

        [Header("Events")]
        public TransformEvent OnTargetSpotted = new();
        public TransformEvent OnTargetLost = new();

        [Header("Debug")]
        public bool DrawRays = false;
        public Color ConeColor = new(1f, 0.85f, 0.1f, 0.12f);

        // ------------------------------------------------------------------ results (read only)
        [Header("Read only")]
        [SerializeField] Transform current;
        [SerializeField] int visibleCount;
        public Transform Current => current;
        public bool HasTarget => current != null;
        /// <summary> True when the last scan actually saw the current target (not just remembered it). </summary>
        public bool SeesCurrentNow => current != null && currentVisibleNow;
        public Vector3 LastKnownPosition { get; private set; }
        public float LastSeenTime { get; private set; } = -999f;
        public IReadOnlyList<Transform> Visible => visible;
        public float LastScanTime { get; private set; } = -999f;

        /// <summary> Scans only if the last scan is older than maxAge seconds (lets the brain decision share the scan). </summary>
        public void ScanIfStale(float maxAge) { if (Time.time - LastScanTime > maxAge) Scan(); }

        [Serializable] public class TransformEvent : UnityEvent<Transform> { }

        readonly List<Transform> visible = new();
        readonly HashSet<Transform> seenThisScan = new();
        static readonly Collider[] s_Overlap = new Collider[64];

        MAnimal animal;
        MAnimalBrain brain;
        IAIControl ai;
        float nextScan; int wiredLayer = -1;
        bool currentVisibleNow;

        public Transform Self => animal != null ? animal.transform : transform;

        void Reset() { WireLayers(); }

        void Awake()
        {
            animal = GetComponentInParent<MAnimal>();
            brain = GetComponentInChildren<MAnimalBrain>();
            if (brain == null) brain = GetComponentInParent<MAnimalBrain>();
            ai = GetComponentInChildren<IAIControl>() ?? GetComponentInParent<IAIControl>();
            if (AutoWireLayers || TargetLayers.value == 0) WireLayers();
            nextScan = Time.time + UnityEngine.Random.value * ScanInterval; // spread scans over frames
        }

        /// <summary> Infected see the living; everyone else sees infected + enemies. Everything else blocks except triggers/markers. </summary>
        [ContextMenu("Wire Layers")]
        public void WireLayers()
        {
            int infected = LineOfSight.MaskAllNamed("Infected");
            bool iAmInfected = ((1 << gameObject.layer) & infected) != 0 || GetComponentInParent<InfectedBehavior>() != null;
            // 2026-11-21 (Sean): Hostile sees Player / SquadMember / Ally / Neutral + infected; Neutral sees infected only;
            // Player / SquadMember / Ally see Hostile + infected. Re-wired when the character's layer changes (squad side switch).
            string myLayer = LayerMask.LayerToName(gameObject.layer);
            TargetLayers = iAmInfected
                ? LineOfSight.Mask("Player", "Neutral", "Ally", "Hostile", "SquadMember", "Animal", "CompanionAI")
                : myLayer == "Hostile" ? infected | LineOfSight.Mask("Player", "SquadMember", "Ally", "Neutral")
                : myLayer == "Neutral" ? infected
                : infected | LineOfSight.Mask("Enemy", "Hostile");
            wiredLayer = gameObject.layer;
            int nonBlocking = TargetLayers.value | LineOfSight.Mask("Ignore Raycast", "Transparent", "Triggers", "HeadTrack",
                "StopMove", "CoverPoint", "Corpse", "Item", "PostProcess", "UI", "TransparentFX", "Water", "BodyPart",
                "Ragdoll", "Ragdoll Layer");
            nonBlocking |= LineOfSight.CharacterLayers();   // 2026-11-21 (Sean): characters never block sight
            BlockerLayers = ~nonBlocking;
        }

        void Update()
        {
            if (Time.time < nextScan) return;
            if (AutoWireLayers && gameObject.layer != wiredLayer) WireLayers();
            nextScan = Time.time + Mathf.Max(0.02f, ScanInterval);
            Scan();
        }

        void OnDisable()
        {
            visible.Clear();
            current = null;
        }

        // ================================================================== scanning
        /// <summary> Runs one sight check now and updates <see cref="Visible"/> / <see cref="Current"/>. </summary>
        public void Scan()
        {
            LastScanTime = Time.time;
            visible.Clear();
            seenThisScan.Clear();
            Transform self = Self;
            if (IsDead(self)) { visibleCount = 0; return; }

            Vector3 eye = EyePosition;
            float radius = Mathf.Max(Range, CloseSenseRadius) * Scale;
            int n = Physics.OverlapSphereNonAlloc(eye, radius + 1f, s_Overlap, TargetLayers, QueryTriggerInteraction.Ignore);

            Transform best = null; float bestD = float.MaxValue;
            currentVisibleNow = false;
            for (int i = 0; i < n; i++)
            {
                var root = LineOfSight.ResolveRoot(s_Overlap[i]);
                if (root == null || root == self || root.IsChildOf(self) || !seenThisScan.Add(root)) continue;
                if (IsDead(root)) continue;
                if (!CanSee(root, out float d)) continue;
                visible.Add(root);
                if (root == current) currentVisibleNow = true;
                if (d < bestD) { bestD = d; best = root; }
            }
            visibleCount = visible.Count;

            // keep the current target while still visible (no flip-flopping), else take the closest
            Transform pick = currentVisibleNow ? current : best;
            currentVisibleNow = pick != null;
            if (pick != null)
            {
                bool isNew = pick != current;
                current = pick;
                LastSeenTime = Time.time;
                LastKnownPosition = pick.position;
                if (isNew)
                {
                    OnTargetSpotted.Invoke(pick);
                    if (ShouldAssign) ai.SetTarget(pick, MoveToTarget);
                }
            }
            else if (current != null && (Time.time - LastSeenTime > LoseSightTime || IsDead(current)))
            {
                var lost = current;
                current = null;
                OnTargetLost.Invoke(lost);
                if (ClearAITargetWhenLost && ai != null && !ai.IsUnityRefNull() && ai.Target == lost) ai.ClearTarget();
            }
        }

        bool ShouldAssign => ai != null && !ai.IsUnityRefNull() && (AssignToAI == AIAssign.Always || (AssignToAI == AIAssign.WhenNoBrain && brain == null));

        /// <summary> Full check: cone (range + angle, or close-sense radius) and raycast line of sight. </summary>
        public bool CanSee(Transform target) => CanSee(target, out _);

        public bool CanSee(Transform target, out float distance)
        {
            distance = float.MaxValue;
            if (target == null) return false;
            Transform self = Self;
            Vector3 eye = EyePosition;
            var bp = LineOfSight.GetBodyPoints(target);
            Vector3 flat = target.position - self.position; flat.y = 0f;
            distance = flat.magnitude;

            float range = Range * Scale;
            bool close = distance <= CloseSenseRadius * Scale;
            if (!close && distance > range + 0.5f) return false;

            if (close && !CloseSenseNeedsSight) return true;

            if (TestPoint(eye, bp.Chest, target, close, range)) return true;
            if (TestPoint(eye, bp.Ankle, target, close, range)) return true;
            if (AimAtHead && TestPoint(eye, bp.Head, target, close, range)) return true;
            if (LookFromLow)
            {
                Vector3 low = self.position + self.up * LowEyeHeight * Scale;
                if (TestPoint(low, bp.Chest, target, close, range)) return true;
                if (TestPoint(low, bp.Ankle, target, close, range)) return true;
            }
            return false;
        }

        /// <summary> Raycast-only check (ignores the cone): is any of the target's chest / ankle points unobstructed? </summary>
        public bool HasLineOfSight(Transform target)
        {
            if (target == null) return false;
            var bp = LineOfSight.GetBodyPoints(target);
            Vector3 eye = EyePosition;
            Transform self = Self;
            return LineOfSight.RayClear(eye, bp.Chest, self, target, BlockerLayers)
                || LineOfSight.RayClear(eye, bp.Ankle, self, target, BlockerLayers)
                || (AimAtHead && LineOfSight.RayClear(eye, bp.Head, self, target, BlockerLayers));
        }

        bool TestPoint(Vector3 from, Vector3 point, Transform target, bool close, float range)
        {
            Vector3 to = point - from;
            if (!close)
            {
                if (to.magnitude > range) return false;
                Vector3 fwd = Forward;
                Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (flat.sqrMagnitude > 0.0001f && Vector3.Angle(fwd, flat) > Angle * 0.5f) return false;
                if (VerticalHalfAngle < 89.9f && to.sqrMagnitude > 0.0001f)
                {
                    float vert = Mathf.Abs(90f - Vector3.Angle(Vector3.up, to));
                    if (vert > VerticalHalfAngle) return false;
                }
            }
            bool clear = LineOfSight.RayClear(from, point, Self, target, BlockerLayers, out var block);
            if (DrawRays)
            {
                if (clear) Debug.DrawLine(from, point, Color.green, ScanInterval);
                else { Debug.DrawLine(from, block, Color.yellow, ScanInterval); Debug.DrawLine(block, point, Color.red, ScanInterval); }
            }
            return clear;
        }

        // ================================================================== helpers
        float Scale => animal != null ? animal.ScaleFactor : transform.lossyScale.y;

        public Vector3 EyePosition
        {
            get
            {
                if (Eyes != null) return Eyes.position;
                if (brain != null && brain.Eyes != null) return brain.Eyes.position;
                var head = LineOfSight.FindHead(Self);
                if (head != null) return LineOfSight.GetEyePosition(Self, EyeHeight);
                return Self.position + Self.up * EyeHeight * Scale;
            }
        }

        public Vector3 Forward
        {
            get
            {
                Transform src = UseBodyForward ? Self : (Eyes != null ? Eyes : (brain != null && brain.Eyes != null ? brain.Eyes : Self));
                Vector3 f = Vector3.ProjectOnPlane(src.forward, Vector3.up);
                return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
            }
        }

        static int s_Corpse = -2;

        /// <summary> Malbers Death state, the Corpse layer, or a dead / corpse infected. </summary>
        public static bool IsDead(Transform t)
        {
            if (t == null) return true;
            if (s_Corpse == -2) s_Corpse = LayerMask.NameToLayer("Corpse");
            if (s_Corpse >= 0 && t.gameObject.layer == s_Corpse) return true;
            var a = t.GetComponent<MAnimal>();
            if (a != null && a.ActiveStateID != null && a.ActiveStateID == StateEnum.Death) return true;
            var inf = t.GetComponent<InfectedBehavior>();
            if (inf != null && (inf.IsDead || inf.IsCorpse)) return true;
            return !t.gameObject.activeInHierarchy;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Transform self = Self;
            Vector3 eye = Application.isPlaying ? EyePosition : self.position + self.up * EyeHeight * Scale;
            Vector3 fwd = Forward;
            float r = Range * Scale;
            Vector3 left = Quaternion.Euler(0, -Angle * 0.5f, 0) * fwd;
            UnityEditor.Handles.color = ConeColor;
            UnityEditor.Handles.DrawSolidArc(eye, Vector3.up, left, Angle, r);
            var c = ConeColor; c.a = 1f;
            UnityEditor.Handles.color = c;
            UnityEditor.Handles.DrawWireArc(eye, Vector3.up, left, Angle, r);
            UnityEditor.Handles.DrawWireDisc(self.position, Vector3.up, CloseSenseRadius * Scale);
            if (Application.isPlaying)
                foreach (var v in visible)
                    if (v != null) { Gizmos.color = v == current ? Color.red : Color.green; Gizmos.DrawLine(eye, LineOfSight.GetBodyPoints(v).Chest); }
        }
#endif
    }
}
