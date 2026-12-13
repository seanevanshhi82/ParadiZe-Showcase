using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-19, Sean: "the gun is hard to hit the target, it just grazes it ... help the bullet with a little slight
    /// guidance", within -5..+5 degrees.)
    /// When a gun fires, the bullet is turned straight at the target's chest if the target is within Max Assist Angle of
    /// where the shot was going (after spread). Further off = untouched, so a deliberate miss still misses.
    /// Target: the lock-on target (DirectionalTargetSelector) if there is one, otherwise the closest living infected inside
    /// the assist cone. A clear line from the muzzle is required (no curving round walls).
    /// GunFeel calls <see cref="Apply"/> on every shot. Optional: put this on the character to change the numbers;
    /// without it the defaults below are used.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Bullet Aim Assist")]
    public class BulletAimAssist : MonoBehaviour
    {
        public bool assist = true;
        [Header("Precise aim at the lock-on target (Claude 2026-11-19)")]
        [Tooltip("With a lock-on target, every bullet leaves the muzzle straight at the target's Target Point Chest (body facing no longer matters).")]
        public bool preciseLockOnAim = true;
        [Tooltip("Largest correction for the lock-on target (degrees). Beyond this the shot is left alone.")]
        [Range(0f, 90f)] public float maxPreciseAngle = 35f;
        [Tooltip("Keep the gun's left / right spread (Malbers Spread Angle x Spread Mult Y) on precise shots, so autos still scatter sideways.")]
        public bool keepSideSpread = true;
        [Tooltip("Random accuracy cone (degrees, any direction) on lock-on shots from the hip. An angle, so it misses more the further away the target is.")]
        [Range(0f, 10f)] public float hipAccuracyCone = 1.5f;
        [Tooltip("Same while holding LT (aimed).")]
        [Range(0f, 10f)] public float aimedAccuracyCone = 0.6f;
        [Tooltip("LT-aimed shots only: chance (0-1) to aim at the Target Point Head instead of the chest.")]
        [Range(0f, 1f)] public float headAimChance = 0.25f;
        [Tooltip("(Claude 2026-11-30, Sean) Chance a Charged shot (Aim held 3 s) goes for the head instead of the chest.")]
        [Range(0f, 1f)] public float chargedHeadAimChance = 0.5f;
        [Header("Quick shots (no LT) - Claude 2026-11-19")]
        [Tooltip("Unaimed shots at the lock-on target: the bullet waits until the barrel points at the target (left / right), then leaves.")]
        public bool holdQuickShots = true;
        [Tooltip("Barrel within this many degrees (flat, left / right) of the target = release. Up / down is left to the bullet aim, so shots at targets on the ground still go.")]
        [Range(1f, 45f)] public float quickShotAngle = 10f;
        [Tooltip("Longest wait (s) before the bullet goes anyway.")]
        [Range(0.05f, 1f)] public float quickShotMaxHold = 0.35f;
        [Header("Small assist cone (no lock-on)")]
        [Tooltip("Largest correction (degrees) between where the shot was going and the target.")]
        [Range(0f, 15f)] public float maxAssistAngle = 5f;
        public float maxRange = 60f;
        [Tooltip("Characters on these layers can be assisted onto when nothing is locked on.")]
        public string[] targetLayerNames = { "Infected", "Enemy", "Hostile" };
        [Tooltip("Layers that block the assist ray (walls etc.). Auto = everything except characters, triggers and ragdoll parts.")]
        public LayerMask blockers = 0;

        static BulletAimAssist s_Defaults;
        static readonly Collider[] s_Hits = new Collider[32];

        static BulletAimAssist Defaults
        {
            get
            {
                if (s_Defaults == null)
                {
                    var go = new GameObject("Bullet Aim Assist (defaults)") { hideFlags = HideFlags.HideAndDontSave };
                    s_Defaults = go.AddComponent<BulletAimAssist>();
                }
                return s_Defaults;
            }
        }

        int TargetMask => AI.Vision.LineOfSight.MaskAllNamed(targetLayerNames);

        int BlockMask
        {
            get
            {
                if (blockers.value != 0) return blockers.value;
                int skip = TargetMask | AI.Vision.LineOfSight.Mask("Player", "Ignore Raycast", "Transparent", "Triggers", "BodyPart",
                    "Ragdoll", "Ragdoll Layer", "Corpse", "Neutral", "Ally", "SquadMember", "Animal", "CompanionAI", "HeadTrack", "Item");
                return ~skip;
            }
        }

        /// <summary> (Claude 2026-11-19) Settings + lock-on target for a quick (not LT-aimed) shot that should wait for the barrel. </summary>
        public static bool QuickShotHold(MShootable gun, out Transform target, out float angle, out float maxHold)
        {
            target = null; angle = 0f; maxHold = 0f;
            if (gun == null) return false;
            var owner = gun.GetComponentInParent<MalbersAnimations.Controller.MAnimal>();
            Transform ownerT = owner != null ? owner.transform : ParadiZe.CharacterRoot.Of(gun.transform);
            var s = ownerT.GetComponentInChildren<BulletAimAssist>(); if (s == null) s = Defaults;
            if (!s.assist || !s.holdQuickShots) return false;
            var wm = ownerT.GetComponentInChildren<MalbersAnimations.MWeaponManager>();
            if (wm != null && wm.Aim) return false;                                    // LT-aimed: fire at once
            var lt = LockTarget(ownerT);
            if (lt == null) return false;
            target = lt; angle = s.quickShotAngle; maxHold = s.quickShotMaxHold;
            return true;
        }

        /// <summary> (Claude 2026-11-20) The player's lock-on target, or an AI Gunner's current target (AI shots aim like lock-on). </summary>
        static Transform LockTarget(Transform ownerT)
        {
            var sel = ownerT.GetComponentInChildren<DirectionalTargetSelector>();
            if (sel != null && sel.isActiveAndEnabled && sel.IsLocked && !AI.Vision.VisionCone.IsDead(sel.CurrentTarget)) return sel.CurrentTarget;
            var g = ownerT.GetComponentInChildren<AIGunner>();
            if (g != null && g.Engaged && g.Target != null && !AI.Vision.VisionCone.IsDead(g.Target)) return g.Target;
            return null;
        }

        /// <summary> Flat (left / right) angle between a barrel and a target. </summary>
        public static float FlatAngle(Vector3 from, Vector3 barrelDir, Transform target)
        {
            Vector3 f = barrelDir; f.y = 0f;
            Vector3 to = AimPoint(target) - from; to.y = 0f;
            if (f.sqrMagnitude < 0.0001f || to.sqrMagnitude < 0.0001f) return 0f;
            return Vector3.Angle(f, to);
        }

        /// <summary> Bends a freshly fired Malbers projectile onto the target (called by GunFeel). </summary>
        public static void Apply(MShootable gun, GameObject projectile)
        {
            if (gun == null || projectile == null) return;
            var owner = gun.GetComponentInParent<MalbersAnimations.Controller.MAnimal>();
            Transform ownerT = owner != null ? owner.transform : ParadiZe.CharacterRoot.Of(gun.transform);
            var s = ownerT.GetComponentInChildren<BulletAimAssist>();
            if (s == null) s = Defaults;
            if (!s.assist || s.maxAssistAngle <= 0f) return;

            var mp = projectile.GetComponent<MProjectile>();
            if (mp == null) return;
            Vector3 vel = mp.Velocity;
            if (vel.sqrMagnitude < 0.0001f) vel = projectile.transform.forward;
            Vector3 from = projectile.transform.position;
            Vector3 dir = vel.normalized;

            Transform target = null; Vector3 aim = Vector3.zero; float bestAngle = s.maxAssistAngle;
            bool precise = false; float cone = 0f;

            // 1) the lock-on target: straight at its chest point (or head, 10% on LT-aimed shots)
            var lockT = LockTarget(ownerT);
            if (lockT != null)
            {
                bool ltAim = false;
                var wm = ownerT.GetComponentInChildren<MalbersAnimations.MWeaponManager>();
                if (wm != null) ltAim = wm.Aim;
                // (Claude 2026-11-30, Sean) Aimed (LT / crouched / cover) and Charged shots go for the head more often
                var br = ownerT.GetComponentInChildren<ParadiZe.Combat.V6RangedAnimatorBridge>();
                bool aimedShot = br != null ? br.LastShotAimed : ltAim;
                float headChance = br != null && br.LastShotCharged ? s.chargedHeadAimChance : aimedShot ? s.headAimChance : 0f;
                ltAim = aimedShot;
                bool head = ltAim && s.preciseLockOnAim && headChance > 0f && Random.value < headChance;
                Vector3 p = AimPoint(lockT, head);
                float a = Vector3.Angle(dir, p - from);
                float limit = s.preciseLockOnAim ? Mathf.Max(s.maxPreciseAngle, s.maxAssistAngle) : s.maxAssistAngle;
                if (a <= limit) { target = lockT; aim = p; bestAngle = a; precise = s.preciseLockOnAim; cone = ltAim ? s.aimedAccuracyCone : s.hipAccuracyCone; }
            }
            // 2) otherwise the best character inside the assist cone
            if (target == null)
            {
                int n = Physics.OverlapCapsuleNonAlloc(from, from + dir * s.maxRange, s.maxRange * Mathf.Tan(s.maxAssistAngle * Mathf.Deg2Rad) + 0.5f,
                    s_Hits, s.TargetMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var root = AI.Vision.LineOfSight.ResolveRoot(s_Hits[i]);
                    if (root == null || root == ownerT || root.IsChildOf(ownerT) || AI.Vision.VisionCone.IsDead(root)) continue;
                    Vector3 p = AimPoint(root);
                    if ((p - from).magnitude > s.maxRange) continue;
                    float a = Vector3.Angle(dir, p - from);
                    if (a < bestAngle) { bestAngle = a; target = root; aim = p; }
                }
            }
            if (target == null) return;
            if (!AI.Vision.LineOfSight.RayClear(from, aim, ownerT, target, s.BlockMask)) return;

            Vector3 newDir = (aim - from).normalized;
            if (precise && s.keepSideSpread)
            {
                float side = gun.spreadAngle.Value * gun.spreadMult.Value.y;
                if (side > 0f) newDir = Quaternion.AngleAxis(Random.Range(-side, side), Vector3.up) * newDir;
            }
            if (precise && cone > 0f)
            {   // random point inside the cone (no steering: the bullet flies straight from here)
                Vector2 r = Random.insideUnitCircle * cone;
                Vector3 right = Vector3.Cross(Vector3.up, newDir); if (right.sqrMagnitude < 0.0001f) right = Vector3.right; right.Normalize();
                Vector3 up = Vector3.Cross(newDir, right);
                newDir = Quaternion.AngleAxis(r.x, up) * Quaternion.AngleAxis(r.y, right) * newDir;
            }
            mp.Velocity = newDir * vel.magnitude;
            projectile.transform.forward = newDir;
            if (mp.rb != null && !mp.rb.isKinematic) mp.rb.linearVelocity = mp.Velocity;
        }

        /// <summary> Target Point Chest / Head (TargetPoints), else the chest bone point. </summary>
        static Vector3 AimPoint(Transform t, bool head = false)
        {
            var tp = head ? AI.Vision.TargetPoints.Head(t) : AI.Vision.TargetPoints.Chest(t);
            if (tp == null && head) tp = AI.Vision.TargetPoints.Chest(t);
            return tp != null ? tp.position : AI.Vision.LineOfSight.GetBodyPoints(t).Chest;
        }
    }
}
