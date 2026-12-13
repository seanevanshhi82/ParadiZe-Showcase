using System;
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Scriptables;
using MalbersAnimations.Utilities;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Lock-on target picker for the player / squad members.
    ///
    /// 1. Lock on picks the closest valid target (automatically when one is in range, or on the optional toggle action).
    /// 2. Flicking the right stick past <see cref="flickThreshold"/> switches to the target that best matches the
    ///    flick direction, measured on the ground plane relative to the camera (so "up" on the stick = away from the camera).
    ///    The stick must return inside <see cref="rearmThreshold"/> before the next flick counts.
    ///
    /// Targets come from a Malbers RuntimeGameObjects set (e.g. "Lock on Targets") and/or a physics overlap
    /// (layer mask + optional tag). The chosen target can drive a Malbers <see cref="Aim"/> component directly.
    ///
    /// Do not run Malbers' LockOnTarget on the same character at the same time: both would set the Aim target.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Directional Target Selector")]
    public class DirectionalTargetSelector : MonoBehaviour
    {
        [Header("Owner & View")]
        [Tooltip("The character doing the targeting. Empty = this transform.")]
        public Transform owner;

        [Tooltip("Camera used to work out which way the stick points in the world. Empty = Camera.main.")]
        public Camera viewCamera;

        [Header("Where targets come from")]
        [Tooltip("Optional Malbers runtime set of lockable objects (e.g. Common/Assets/Collections/Lock on Targets). Objects in the set are candidates.")]
        public RuntimeGameObjects targetSet;

        [Tooltip("Also search with a physics overlap around the owner.")]
        public bool usePhysicsSearch = true;

        [Tooltip("Layers that lockable targets' colliders are on (physics search only).")]
        public LayerMask targetLayers = ~0;

        [Tooltip("Optional tag a target (or one of its parents) must have. Leave empty for any tag.")]
        public string requiredTag = "";

        [Header("Faction rules (ParadiZe)")]
        [Tooltip("On: a target must be on one of the layers below. Survivors always target Infected / Hostile; " +
                 "a survivor that is not friendly with the player also targets Player / SquadMember / Ally.")]
        public bool useFactionRules = true;
        [Tooltip("Layer names this character always targets (every layer with that name counts, e.g. both 'Infected' layers).")]
        public string[] hostileLayerNames = { "Infected", "Hostile" };
        [Tooltip("Off on a hostile survivor NPC: it also targets the player side below.")]
        public bool friendlyToPlayer = true;
        [Tooltip("Layer names added to the target list when friendlyToPlayer is off.")]
        public string[] playerSideLayerNames = { "Player", "SquadMember", "Ally" };

        [Tooltip("Max distance from the owner for a target to be lockable.")]
        [Min(0.5f)] public float range = 20f;

        [Header("Line of sight")]
        [Tooltip("Ignore targets hidden behind walls.")]
        public bool requireLineOfSight = true;

        [Tooltip("What blocks line of sight (walls, terrain). Do not include the target layers.")]
        public LayerMask obstacleLayers = 1; // Default

        [Tooltip("Height above the owner's feet the sight ray starts from.")]
        public float eyeHeight = 1.5f;

        [Header("Lock behaviour")]
        [Tooltip("Lock onto the closest target automatically as soon as one is in range.")]
        public bool autoLock = true;

        [Tooltip("Optional button that toggles lock on/off (Malbers Inputs > Gameplay > LockOn). Turning on picks the closest target.")]
        public InputActionReference lockToggleAction;

        [Tooltip("When the locked target is lost (dies, leaves range, hidden), jump to the closest remaining target instead of unlocking.")]
        public bool reacquireOnLoss = true;

        [Tooltip("How often (seconds) the current target is re-checked for range / sight / still alive.")]
        [Min(0.02f)] public float validateInterval = 0.2f;

        [Header("Flick to switch")]
        [Tooltip("Vector2 action read for the flick direction (Malbers Inputs > Gameplay > LockTargetDirection, bound to the right stick).")]
        public InputActionReference directionAction;

        [Tooltip("Stick magnitude (0-1) that counts as a flick.")]
        [Range(0.2f, 1f)] public float flickThreshold = 0.7f;

        [Tooltip("Stick must come back inside this magnitude before another flick is accepted.")]
        [Range(0f, 0.9f)] public float rearmThreshold = 0.3f;

        [Tooltip("Targets more than this many degrees off the flick direction are ignored.")]
        [Range(10f, 90f)] public float maxFlickAngle = 60f;

        [Tooltip("How much the angle matters vs distance when picking the flick target. 1 = angle only, 0 = distance only.")]
        [Range(0f, 1f)] public float angleWeight = 0.7f;

        [Tooltip("A flick with nothing locked locks the best target in that direction (otherwise it does nothing).")]
        public bool flickLocksWhenUnlocked = true;

        [Header("Malbers integration")]
        [Tooltip("Malbers Aim component to push the target into (Aim.SetTarget / ClearTarget). Empty = search on the owner.")]
        public Aim aim;

        [Tooltip("Set the chosen target on the Aim component.")]
        public bool driveAim = true;

        [Tooltip("Use the target's Malbers AimTarget aim point (if it has one) instead of its root transform.")]
        public bool useAimTargetPoint = true;

        [Tooltip("(Claude 2026-11-19) Malbers Aim (head / arms IK) gets a helper point that is never closer than this (flat), so a target "
               + "right next to her doesn't bend her head straight down. Bullets still aim at the real chest point (BulletAimAssist).")]
        public float minAimDistance = 1.75f;
        Transform aimProxy;

        [Tooltip("Enable the input actions in OnEnable. Leave on unless another system already enables the asset.")]
        public bool enableActionsOnEnable = true;

        [Header("Events")]
        [Tooltip("New target (aim point if available), or null when lock is released. Hook this to a camera, UI marker, Malbers TransformVar, etc.")]
        public UnityEvent<Transform> OnTargetChanged = new UnityEvent<Transform>();

        [Tooltip("True when lock starts, false when it ends.")]
        public UnityEvent<bool> OnLockChanged = new UnityEvent<bool>();

        [Header("Debug")]
        public bool debug;

        /// <summary>Extra filter your code can add (e.g. skip dead or friendly characters). Return false to reject.</summary>
        public Func<Transform, bool> ExtraFilter;

        /// <summary>The locked target's root transform (null when not locked).</summary>
        public Transform CurrentTarget { get; private set; }

        /// <summary>Point to aim at on the current target (AimTarget point or the root).</summary>
        public Transform CurrentAimPoint { get; private set; }

        /// <summary>Is lock-on active?</summary>
        public bool IsLocked => CurrentTarget != null;

        private readonly List<Transform> candidates = new List<Transform>();
        private readonly HashSet<Transform> seen = new HashSet<Transform>();
        private Collider[] overlapBuffer = new Collider[64];
        private bool flickArmed = true;
        private bool manuallyUnlocked;
        private float nextValidate;

        private Transform Owner => owner != null ? owner : transform;
        private Camera ViewCamera => viewCamera != null ? viewCamera : Camera.main;

        private void Reset()
        {
            owner = transform;
            aim = GetComponentInParent<Aim>();
            if (aim == null) aim = GetComponentInChildren<Aim>();
        }

        private void Awake()
        {
            if (owner == null) owner = transform;
            if (aim == null) aim = owner.GetComponentInChildren<Aim>();
        }

        private void OnEnable()
        {
            if (directionAction != null && directionAction.action != null && enableActionsOnEnable)
                directionAction.action.Enable();

            if (lockToggleAction != null && lockToggleAction.action != null)
            {
                lockToggleAction.action.performed += OnLockTogglePerformed;
                if (enableActionsOnEnable) lockToggleAction.action.Enable();
            }
        }

        private void OnDisable()
        {
            if (lockToggleAction != null && lockToggleAction.action != null)
                lockToggleAction.action.performed -= OnLockTogglePerformed;
            Unlock();
        }

        private void OnLockTogglePerformed(InputAction.CallbackContext _)
        {
            if (Time.timeScale == 0f) return;
            if (IsLocked) { manuallyUnlocked = true; Unlock(); }
            else { manuallyUnlocked = false; LockClosest(); }
        }

        Transform AimProxy()
        {
            if (aimProxy == null) { aimProxy = new GameObject("Aim Point (min distance)").transform; aimProxy.SetParent(Owner, false); }
            UpdateAimProxy();
            return aimProxy;
        }

        void UpdateAimProxy()
        {
            if (aimProxy == null || CurrentAimPoint == null) return;
            Vector3 p = CurrentAimPoint.position, o = Owner.position;
            Vector3 flat = p - o; flat.y = 0f;
            float d = flat.magnitude;
            if (d < minAimDistance) p += (d > 0.01f ? flat / d : Owner.forward) * (minAimDistance - d);
            aimProxy.position = p;
        }

        void LateUpdate() => UpdateAimProxy();

        private void Update()
        {
            if (Time.timeScale == 0f) return;

            ReadFlick();

            if (Time.time >= nextValidate)
            {
                nextValidate = Time.time + validateInterval;

                if (IsLocked && !IsValid(CurrentTarget))
                {
                    Log($"Lost {CurrentTarget.name}");
                    if (reacquireOnLoss) LockClosest(); else Unlock();
                }
                else if (!IsLocked && autoLock && !manuallyUnlocked)
                {
                    LockClosest();
                }
            }
        }

        // ------------------------------------------------------------------ flick

        private void ReadFlick()
        {
            if (directionAction == null || directionAction.action == null) return;

            Vector2 stick = directionAction.action.ReadValue<Vector2>();
            float mag = stick.magnitude;

            if (!flickArmed)
            {
                if (mag <= rearmThreshold) flickArmed = true;
                return;
            }

            if (mag >= flickThreshold)
            {
                flickArmed = false;
                SelectInDirection(stick / mag);
            }
        }

        /// <summary>
        /// Switch to the target that best matches a stick direction (x = right, y = away from camera).
        /// Called automatically on flicks; also usable from code.
        /// </summary>
        public bool SelectInDirection(Vector2 stickDir)
        {
            if (!IsLocked && !flickLocksWhenUnlocked) return false;

            GatherCandidates();
            if (candidates.Count == 0) return false;

            // Camera-relative ground-plane axes.
            var cam = ViewCamera;
            Vector3 fwd = cam != null ? cam.transform.forward : Owner.forward;
            Vector3 right = cam != null ? cam.transform.right : Owner.right;
            fwd.y = 0f; right.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = cam != null ? cam.transform.up : Vector3.forward; // camera looking straight down
            fwd.Normalize(); right.Normalize();

            Vector3 from = IsLocked ? CurrentTarget.position : Owner.position;
            Transform best = null;
            float bestScore = float.MaxValue;

            foreach (var c in candidates)
            {
                if (c == CurrentTarget) continue;
                Vector3 d = c.position - from;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < 0.01f) continue;

                Vector2 dir2 = new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, fwd)) / dist;
                float angle = Vector2.Angle(stickDir, dir2);
                if (angle > maxFlickAngle) continue;

                float score = angleWeight * (angle / maxFlickAngle) + (1f - angleWeight) * Mathf.Clamp01(dist / (range * 2f));
                if (score < bestScore) { bestScore = score; best = c; }
            }

            if (best == null) return false;
            manuallyUnlocked = false;
            SetTarget(best);
            return true;
        }

        // ------------------------------------------------------------------ lock / unlock

        /// <summary>Lock onto the valid target closest to the owner. Returns false if none in range.</summary>
        public bool LockClosest()
        {
            GatherCandidates();
            Transform best = null;
            float bestSqr = float.MaxValue;
            Vector3 o = Owner.position;
            foreach (var c in candidates)
            {
                float sqr = (c.position - o).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = c; }
            }

            if (best == null) { if (IsLocked) Unlock(); return false; }
            SetTarget(best);
            return true;
        }

        /// <summary>Release lock-on (auto-lock stays off until a flick, the toggle, or LockClosest()).</summary>
        public void ReleaseLock()
        {
            manuallyUnlocked = true;
            Unlock();
        }

        /// <summary>Force a specific target (e.g. from AI or squad commands). Null releases.</summary>
        public void SetTarget(Transform newTarget)
        {
            if (newTarget == CurrentTarget) return;
            if (newTarget == null) { Unlock(); return; }

            bool wasLocked = IsLocked;
            CurrentTarget = newTarget;
            CurrentAimPoint = ResolveAimPoint(newTarget);

            if (driveAim && aim != null) aim.SetTarget(CurrentAimPoint != null ? AimProxy() : null);

            Log($"Target → {newTarget.name}");
            OnTargetChanged.Invoke(CurrentAimPoint);
            if (!wasLocked) OnLockChanged.Invoke(true);
        }

        private void Unlock()
        {
            if (!IsLocked) return;
            CurrentTarget = null;
            CurrentAimPoint = null;
            if (driveAim && aim != null) aim.ClearTarget();
            Log("Unlocked");
            OnTargetChanged.Invoke(null);
            OnLockChanged.Invoke(false);
        }

        // ------------------------------------------------------------------ candidates

        private void GatherCandidates()
        {
            candidates.Clear();
            seen.Clear();

            if (targetSet != null && targetSet.items != null)
            {
                foreach (var go in targetSet.items)
                    if (go != null) TryAdd(go.transform);
            }

            if (usePhysicsSearch)
            {
                int n = Physics.OverlapSphereNonAlloc(Owner.position, range, overlapBuffer, targetLayers, QueryTriggerInteraction.Collide);
                if (n == overlapBuffer.Length) // buffer full: grow and retry once
                {
                    overlapBuffer = new Collider[overlapBuffer.Length * 2];
                    n = Physics.OverlapSphereNonAlloc(Owner.position, range, overlapBuffer, targetLayers, QueryTriggerInteraction.Collide);
                }
                for (int i = 0; i < n; i++)
                {
                    var col = overlapBuffer[i];
                    if (col == null) continue;
                    TryAdd(TargetRootOf(col));
                }
            }
        }

        private void TryAdd(Transform t)
        {
            if (t == null || !seen.Add(t)) return;
            if (IsValid(t)) candidates.Add(t);
        }

        /// <summary>Is this transform currently a lockable target?</summary>
        public bool IsValid(Transform t)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return false;

            // Never target ourselves.
            Transform o = Owner;
            if (t == o || t.IsChildOf(o) || o.IsChildOf(t)) return false;

            if (!string.IsNullOrEmpty(requiredTag) && !HasTagInParents(t, requiredTag)) return false;
            if (useFactionRules && !IsFactionTarget(t)) return false;

            Vector3 delta = t.position - o.position;
            if (delta.sqrMagnitude > range * range) return false;

            if (requireLineOfSight)
            {
                Vector3 eye = o.position + Vector3.up * eyeHeight;
                Vector3 aimAt = ResolveAimPoint(t).position;
                Vector3 dir = aimAt - eye;
                float len = dir.magnitude;
                if (len > 0.01f && Physics.Raycast(eye, dir / len, out var hit, len, obstacleLayers, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.transform.IsChildOf(t) && !hit.transform.IsChildOf(o)) return false;
                }
            }

            if (ExtraFilter != null && !ExtraFilter(t)) return false;
            return true;
        }

        private int factionMask = -1;
        private bool factionFriendlyCached;

        /// <summary>Layer mask of everything this character may target under the faction rules.</summary>
        public int FactionMask
        {
            get
            {
                if (factionMask == -1 || factionFriendlyCached != friendlyToPlayer)
                {
                    factionFriendlyCached = friendlyToPlayer;
                    factionMask = MaskOf(hostileLayerNames);
                    if (!friendlyToPlayer) factionMask |= MaskOf(playerSideLayerNames);
                }
                return factionMask;
            }
        }

        /// <summary>Call after changing the faction layer lists or friendlyToPlayer at run time.</summary>
        public void RefreshFactionMask() => factionMask = -1;

        private static int MaskOf(string[] names)
        {
            int m = 0;
            if (names == null) return 0;
            for (int i = 0; i < 32; i++)
            {
                var n = LayerMask.LayerToName(i);
                if (string.IsNullOrEmpty(n)) continue;
                foreach (var w in names) if (n == w) { m |= 1 << i; break; }
            }
            return m;
        }

        private bool IsFactionTarget(Transform t)
        {
            int mask = FactionMask;
            for (var p = t; p != null; p = p.parent)
                if ((mask & (1 << p.gameObject.layer)) != 0) return true;
            return false;
        }

        private static bool HasTagInParents(Transform t, string tag)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.CompareTag(tag)) return true;
            return false;
        }

        /// <summary>Collapse a hit collider to the object we treat as "the target".</summary>
        private static Transform TargetRootOf(Collider col)
        {
            var aimTarget = col.GetComponentInParent<AimTarget>();
            if (aimTarget != null) return aimTarget.transform;
            // ragdoll bones (Ragdoll layer, own kinematic rigidbodies) collapse to the character root
            var damageable = col.GetComponentInParent<MDamageable>();
            if (damageable != null && damageable.Root != null) return damageable.Root.transform;
            var ragdoll = col.GetComponentInParent<RagdollDeathSwitch>();
            if (ragdoll != null) return ragdoll.transform;
            if (col.attachedRigidbody != null) return col.attachedRigidbody.transform;
            return col.transform;
        }

        private Transform ResolveAimPoint(Transform t)
        {
            if (!useAimTargetPoint || t == null) return t;
            // (Claude 2026-11-19) the "Target Point Chest" marker first, so Malbers Aim (arms / gun IK) points where the bullets go
            var tp = ParadiZe.AI.Vision.TargetPoints.Chest(t);
            if (tp != null) return tp;
            var at = t.GetComponentInChildren<AimTarget>();
            if (at == null) at = t.GetComponentInParent<AimTarget>();
            if (at != null && at.AimPoint != null) return at.AimPoint;
            // (Claude 2026-11-19) no Malbers AimTarget (e.g. the infected): aim at the chest bone, not the root at the feet,
            // otherwise Aim / head look-at bent Fran's head straight down at close range
            var anim = t.GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                var b = anim.GetBoneTransform(HumanBodyBones.UpperChest);
                if (b == null) b = anim.GetBoneTransform(HumanBodyBones.Chest);
                if (b == null) b = anim.GetBoneTransform(HumanBodyBones.Spine);
                if (b != null) return b;
            }
            return t;
        }

        private void Log(string msg)
        {
            if (debug) Debug.Log($"[{nameof(DirectionalTargetSelector)}:{name}] {msg}", this);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
            Gizmos.DrawWireSphere(Owner.position, range);
            if (CurrentAimPoint != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(Owner.position + Vector3.up * eyeHeight, CurrentAimPoint.position);
                Gizmos.DrawWireSphere(CurrentAimPoint.position, 0.4f);
            }
        }
#endif
    }
}
