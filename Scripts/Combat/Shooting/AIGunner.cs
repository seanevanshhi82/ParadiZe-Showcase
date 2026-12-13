// AI Gunner - 2026-11-20 Claude (Sean: AI squad members / armed NPC survivors aim + shoot their guns and use cover).
// Per character. The Squad Manager decides WHO to fight; when the character is AI and has a Malbers gun (MShootable) drawn it hands
// the fight to this component instead of walking up and punching:
//  - Aims like the player's LT: MWeaponManager.Aim_Set(true) (so the V6 Aim animations / upper-body aim play) with the Malbers Aim
//    pointed at the target's Target Point Chest (no camera). Fires with MainAttack / MainAttackReleased, the same calls as RT,
//    so the physical bullets, Gun Balance damage / cooldowns, Gun Feel overheat + spread, penetration all apply unchanged.
//    Bullet Aim Assist treats the AI's target like a lock-on target: chest shots, LT-aimed 10% head roll.
//  - Only shoots with a clear line from the eyes AND the muzzle to the target (Vision Cone rays when it has one).
//  - Semi guns: one press per shot at a human pace. Full-auto: short bursts, and lets the gun cool before it overheats.
//    Reloads when the chamber is empty. No ammo left = Can Shoot false (the squad falls back to melee).
//  - Cover: ANY collider (not characters / triggers / ragdoll parts) that blocks the line from a nearby NavMesh spot to the threat's
//    chest at Min Cover Height and is close to that spot counts. Low cover (clear at standing eye height) = crouch to hide, stand to
//    shoot. Tall cover = hide behind it, side-step to a peek spot to shoot. Taken against shooting enemies, when ordered (Take Cover /
//    Hide) or (option) against everything.
//  - Infected (melee) too close = back off while shooting.
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Weapons;
using ParadiZe.AI.Vision;
using UnityEngine;
using UnityEngine.AI;

namespace ParadiZe.Combat
{
    [AddComponentMenu("ParadiZe/Combat/AI Gunner")]
    public class AIGunner : MonoBehaviour
    {
        public enum Plan { None, Shoot, MoveTo }

        [Tooltip("Off = this character never shoots as AI (melee / punches like before).")]
        public bool useGuns = true;
        [Header("Range")]
        [Tooltip("Shoot targets up to this far (m). Farther = walk closer.")]
        [Min(2f)] public float maxRange = 28f;
        [Tooltip("Melee enemies (infected) closer than this: back away while shooting (m).")]
        [Min(0f)] public float backOffRange = 3.5f;
        [Tooltip("Below this the AI stops backing off and just fights (m).")]
        [Min(0f)] public float meleeRange = 1.4f;

        [Header("Aim + trigger")]
        [Tooltip("Seconds to settle the aim before the first shot (random in range).")]
        public Vector2 aimDelay = new Vector2(0.25f, 0.5f);
        [Tooltip("Semi guns: extra seconds between presses on top of the gun's own cooldown (random).")]
        public Vector2 shotGap = new Vector2(0.1f, 0.45f);
        [Tooltip("(2026-11-21 Sean: AI shoots too fast) Multiplies the time between shots / bursts. 1 = old rate, 2.5 = 2.5x slower.")]
        [Min(1f)] public float fireDelayMultiplier = 2.5f;
        [Tooltip("Full-auto: seconds the trigger is held per burst.")]
        public Vector2 burstHold = new Vector2(0.25f, 0.6f);
        [Tooltip("Full-auto: pause between bursts.")]
        public Vector2 burstPause = new Vector2(0.35f, 0.8f);
        [Tooltip("Stop firing a full-auto when Gun Feel heat passes this (0-1, 1 = overheat).")]
        [Range(0.1f, 1f)] public float stopAtHeat = 0.75f;
        [Tooltip("Shoot only when facing within this many degrees of the target (flat).")]
        [Range(5f, 90f)] public float fireAngle = 25f;
        [Tooltip("Turn speed toward the target while standing (deg/s).")]
        [Min(30f)] public float turnSpeed = 300f;

        [Header("Cover (any object)")]
        public bool useCover = true;
        [Tooltip("Also take cover from melee enemies (infected). Off = only from shooters, or when ordered.")]
        public bool coverFromMelee = false;
        [Tooltip("Search for cover within this distance (m).")]
        [Min(2f)] public float coverSearchRadius = 10f;
        [Tooltip("An object must block the line to the threat at this height above the spot to count as cover (m). Crouched chest height.")]
        [Min(0.3f)] public float minCoverHeight = 0.9f;
        [Tooltip("Standing eye height (m): clear here = low cover (stand to shoot), blocked = tall cover (side-step to shoot).")]
        [Min(0.5f)] public float standHeight = 1.55f;
        [Tooltip("The blocking object must be this close to the spot (m).")]
        [Min(0.3f)] public float coverHug = 2f;
        [Tooltip("Seconds hidden, then seconds shooting (peeking), random in range.")]
        public Vector2 hideTime = new Vector2(1.0f, 2.2f), peekTime = new Vector2(1.5f, 3f);
        [Tooltip("Layers that block shots / count as cover. Nothing = auto (everything except characters, triggers, ragdoll parts).")]
        public LayerMask blockers = 0;
        public bool debugLog;

        // ---------------------------------------------------------------- state
        public Transform Target { get; private set; }
        public bool Engaged { get; private set; }
        public bool InCover => hasCover;
        public string Doing { get; private set; } = "-";

        MAnimal animal; MWeaponManager wm; Aim aimer; VisionCone vision;
        bool aimerUsedCamera, aimerSaved, crouchedByMe;
        float aimReadyAt, nextShotAt, releaseAt, nextCoverSearch, phaseUntil, nextReloadTry;
        bool triggerHeld, peeking, hasCover, tallCover, coverOrdered;
        Vector3 coverSpot, peekSpot;
        Transform aimPoint;

        static AIGunner() { }

        void Awake() { Cache(); }
        void Cache()
        {
            if (animal == null) animal = GetComponentInParent<MAnimal>();
            if (wm == null) wm = (animal != null ? animal.transform : transform).GetComponentInChildren<MWeaponManager>(true);
            if (aimer == null && wm != null) aimer = wm.Aimer as Aim;
            if (aimer == null) aimer = (animal != null ? animal.transform : transform).GetComponentInChildren<Aim>(true);
            if (vision == null) vision = (animal != null ? animal.transform : transform).GetComponentInChildren<VisionCone>(true);
        }

        /// <summary> The AI Gunner on (or under) this character's root, or null. </summary>
        public static AIGunner Of(Transform owner) => owner == null ? null : owner.GetComponentInChildren<AIGunner>();

        public MShootable Gun => wm != null && wm.CombatMode ? wm.Weapon as MShootable : null;

        /// <summary> AI with a gun out that still has ammo. </summary>
        public bool CanShoot
        {
            get
            {
                Cache();
                if (!useGuns || animal == null || animal.isPlayer.Value) return false;
                var g = Gun; if (g == null) return false;
                return g.HasAmmo || g.TotalAmmo != 0;
            }
        }

        /// <summary> Does 't' have a gun drawn (a ranged threat worth taking cover from)? </summary>
        public static bool IsShooter(Transform t)
        {
            if (t == null) return false;
            var w = t.GetComponentInChildren<MWeaponManager>();
            return w != null && w.CombatMode && w.Weapon is MShootable;
        }

        int BlockMask
        {
            get
            {
                if (blockers.value != 0) return blockers.value;
                int skip = LineOfSight.MaskAllNamed("Infected", "Enemy", "Hostile") | LineOfSight.Mask("Player", "Ignore Raycast", "Transparent",
                    "Triggers", "BodyPart", "Ragdoll", "Ragdoll Layer", "Corpse", "Neutral", "Ally", "SquadMember", "Animal", "CompanionAI",
                    "HeadTrack", "Item", "Water", "UI");
                return ~skip;
            }
        }

        // ---------------------------------------------------------------- called by the Squad Manager (~5x / s)

        /// <summary>
        /// Fight 't' with the gun. Returns what the body should do: Shoot (stand still; this component turns and fires) or MoveTo
        /// 'goal' (run if 'run'). 'orderedCover' = the squad was told to take cover / hide.
        /// </summary>
        public Plan Engage(Transform t, bool orderedCover, out Vector3 goal, out bool run)
        {
            Cache();
            goal = transform.position; run = false;
            if (t == null || !CanShoot) { Disengage(); return Plan.None; }
            if (Target != t) { Target = t; aimPoint = TargetPoints.Chest(t); aimReadyAt = Time.time + Random.Range(aimDelay.x, aimDelay.y); hasCover = false; nextCoverSearch = 0f; }
            Engaged = true;
            Vector3 me = animal.transform.position, tp = AimAt();
            float d = Flat(tp - me).magnitude;
            bool shooter = IsShooter(t);
            coverOrdered = orderedCover;

            // ---- cover
            bool wantCover = useCover && (orderedCover || shooter || coverFromMelee) && d > backOffRange;
            if (wantCover)
            {
                if (hasCover && !StillCovers(coverSpot, tp)) hasCover = false;
                if (!hasCover && Time.time >= nextCoverSearch) { nextCoverSearch = Time.time + 2.5f; hasCover = FindCover(me, tp, out coverSpot, out tallCover, out peekSpot); if (hasCover) { peeking = false; phaseUntil = 0f; Log("cover " + (tallCover ? "tall" : "low") + " at " + coverSpot); } }
                if (hasCover)
                {
                    Vector3 spot = peeking && tallCover ? peekSpot : coverSpot;
                    if (Flat(spot - me).magnitude > 0.6f) { Doing = "Going to cover"; goal = spot; run = true; SetCrouch(false); HoldFire(); return Plan.MoveTo; }
                    if (Time.time >= phaseUntil)
                    {
                        peeking = !peeking;
                        phaseUntil = Time.time + (peeking ? Random.Range(peekTime.x, peekTime.y) : Random.Range(hideTime.x, hideTime.y));
                        if (peeking) aimReadyAt = Time.time + Random.Range(aimDelay.x, aimDelay.y) * 0.6f;
                    }
                    if (!peeking) { Doing = "In cover"; HoldFire(); if (!tallCover) SetCrouch(true); return Plan.Shoot; }
                    SetCrouch(false);
                    Doing = tallCover ? "Peeking out" : "Popping up";
                    if (tallCover && Flat(peekSpot - me).magnitude > 0.4f) { goal = peekSpot; return Plan.MoveTo; }
                    return Plan.Shoot;
                }
            }
            else if (hasCover) { hasCover = false; SetCrouch(false); }

            // ---- open ground
            if (!shooter && d < backOffRange && d > meleeRange)
            {
                Vector3 away = Flat(me - tp).normalized;
                Vector3 p = me + away * 3f;
                if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) { Doing = "Backing off"; goal = hit.position; return Plan.MoveTo; }
            }
            if (d > maxRange || !ClearShot(t, tp)) { Doing = "Moving to shoot"; goal = t.position; run = d > maxRange * 0.5f; HoldFire(); return Plan.MoveTo; }
            Doing = "Shooting " + t.name;
            return Plan.Shoot;
        }

        /// <summary> Stop aiming / shooting and stand up (no target, switched to the player, gun put away). </summary>
        public void Disengage()
        {
            if (!Engaged && !triggerHeld) return;
            HoldFire();
            Engaged = false; Target = null; hasCover = false; peeking = false;
            SetCrouch(false);
            if (wm != null && wm.Aim && (animal == null || !animal.isPlayer.Value)) wm.Aim_Set(false);
            RestoreAimer();
            Doing = "-";
        }

        // ---------------------------------------------------------------- frame update: turn, aim, trigger

        void Update()
        {
            if (!Engaged) return;
            if (animal == null || animal.isPlayer.Value || Target == null || VisionCone.IsDead(Target) || Gun == null) { Disengage(); return; }
            var g = Gun;
            Vector3 tp = AimAt();
            bool hiding = hasCover && !peeking;
            if (hiding) { if (wm.Aim) wm.Aim_Set(false); return; }

            // face the target when not walking a path
            Vector3 to = Flat(tp - animal.transform.position);
            if (to.sqrMagnitude > 0.01f && !animal.IsPlayingMode && animal.MovementAxis.sqrMagnitude < 0.04f)
                animal.transform.rotation = Quaternion.RotateTowards(animal.transform.rotation, Quaternion.LookRotation(to), turnSpeed * Time.deltaTime);

            PointAimer();
            if (!wm.Aim) wm.Aim_Set(true);

            if (triggerHeld && Time.time >= releaseAt) HoldFire();

            // reload / out of ammo
            if (!g.HasAmmo)
            {
                HoldFire();
                if (g.TotalAmmo != 0 && !g.IsReloading && Time.time >= nextReloadTry) { nextReloadTry = Time.time + 1f; wm.ReloadWeapon(); Log("reload"); }
                return;
            }
            if (g.IsReloading || Time.time < aimReadyAt || Time.time < nextShotAt || triggerHeld) return;
            var feel = g.GetComponent<ParadiZe.Combat.Feel.GunFeel>();
            if (feel != null && (feel.Overheated || feel.Heat >= stopAtHeat)) return;
            if (to.sqrMagnitude > 0.01f && Vector3.Angle(Flat(animal.transform.forward), to) > fireAngle) return;
            if (!ClearShot(Target, tp)) return;

            // pull the trigger (same calls as the player's RT)
            wm.MainAttack();
            triggerHeld = true;
            if (g.Automatic) { releaseAt = Time.time + Random.Range(burstHold.x, burstHold.y); nextShotAt = releaseAt + Random.Range(burstPause.x, burstPause.y) * fireDelayMultiplier; }
            else { releaseAt = Time.time + 0.08f; nextShotAt = Time.time + (Mathf.Max(0.1f, g.Rate) + Random.Range(shotGap.x, shotGap.y)) * fireDelayMultiplier; }
        }

        void OnDisable() { Disengage(); }

        void HoldFire() { if (triggerHeld) { triggerHeld = false; if (wm != null) wm.MainAttackReleased(); } }

        void PointAimer()
        {
            if (aimer == null) return;
            if (!aimerSaved) { aimerSaved = true; aimerUsedCamera = aimer.UseCamera; }
            aimer.UseCamera = false;
            Transform want = aimPoint != null ? aimPoint : Target;
            if (aimer.AimTarget != want) aimer.SetTarget(want);
        }

        void RestoreAimer()
        {
            if (aimer == null || !aimerSaved) return;
            aimerSaved = false;
            aimer.ClearTarget();
            aimer.UseCamera = aimerUsedCamera;
        }

        void SetCrouch(bool on)
        {
            if (animal == null) return;
            bool isCrouch = animal.ActiveStance != null && animal.ActiveStance.ID != null && animal.ActiveStance.ID.name == "Crouch";
            if (on && !isCrouch)
            {
                foreach (var s in animal.Stances) if (s != null && s.ID != null && s.ID.name == "Crouch") { animal.Stance_Set(s.ID); crouchedByMe = true; return; }
            }
            else if (!on && isCrouch && crouchedByMe) { animal.Stance_Reset(); crouchedByMe = false; }
        }

        // ---------------------------------------------------------------- sight + cover tests

        Vector3 AimAt() => aimPoint != null ? aimPoint.position : LineOfSight.GetBodyPoints(Target).Chest;

        /// <summary> Eyes see it (Vision Cone rays if any) and the muzzle has a clear line. </summary>
        bool ClearShot(Transform t, Vector3 tp)
        {
            Transform root = animal.transform;
            bool eyes = vision != null ? vision.HasLineOfSight(t) : LineOfSight.RayClear(LineOfSight.GetEyePosition(root), tp, root, t, BlockMask);
            if (!eyes) return false;
            var g = Gun;
            Vector3 muzzle = g != null && g.ProjectileParent != null ? g.ProjectileParent.position : LineOfSight.GetEyePosition(root) - Vector3.up * 0.2f;
            return LineOfSight.RayClear(muzzle, tp, root, t, BlockMask);
        }

        bool Blocked(Vector3 spot, float h, Vector3 threat, out float hug)
        {
            Vector3 from = spot + Vector3.up * h;
            hug = 0f;
            if (!LineOfSight.RayClear(from, threat, animal.transform, Target, BlockMask, out var bp)) { hug = Flat(bp - spot).magnitude; return true; }
            return false;
        }

        bool StillCovers(Vector3 spot, Vector3 threat) => Blocked(spot, minCoverHeight, threat, out float hug) && hug <= coverHug + 0.5f;

        /// <summary> Best NavMesh spot near 'me' with an object (any collider) between it and the threat. </summary>
        bool FindCover(Vector3 me, Vector3 threat, out Vector3 best, out bool tall, out Vector3 peek)
        {
            best = me; tall = false; peek = me;
            float bestScore = float.MaxValue; bool found = false;
            float tooNear = Mathf.Max(backOffRange, 4f);
            for (int ring = 0; ring < 4; ring++)
            {
                float r = ring == 0 ? 0f : coverSearchRadius * ring / 3f;
                int n = ring == 0 ? 1 : 12;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = me + Quaternion.Euler(0f, i * (360f / n) + ring * 13f, 0f) * Vector3.forward * r;
                    if (!NavMesh.SamplePosition(p, out var nh, 1.5f, NavMesh.AllAreas)) continue;
                    p = nh.position;
                    float dThreat = Flat(threat - p).magnitude;
                    if (dThreat < tooNear || dThreat > maxRange) continue;
                    if (!Blocked(p, minCoverHeight, threat, out float hug) || hug > coverHug) continue;
                    bool isTall = Blocked(p, standHeight, threat, out _);
                    Vector3 pk = p;
                    if (isTall && !FindPeek(p, threat, out pk)) { if (!coverOrdered) continue; pk = p; }   // nowhere to shoot from: only for a hide order
                    float score = Flat(p - me).magnitude + (isTall ? 0.5f : 0f) + Mathf.Abs(dThreat - maxRange * 0.5f) * 0.15f;
                    if (score < bestScore) { bestScore = score; best = p; tall = isTall; peek = pk; found = true; }
                }
            }
            return found;
        }

        bool FindPeek(Vector3 spot, Vector3 threat, out Vector3 peek)
        {
            Vector3 dir = Flat(threat - spot).normalized; Vector3 right = Vector3.Cross(Vector3.up, dir);
            foreach (float s in new[] { 0.9f, -0.9f, 1.4f, -1.4f })
            {
                Vector3 p = spot + right * s;
                if (!NavMesh.SamplePosition(p, out var nh, 0.6f, NavMesh.AllAreas)) continue;
                if (!Blocked(nh.position, standHeight - 0.15f, threat, out _)) { peek = nh.position; return true; }
            }
            peek = spot; return false;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        void Log(string s) { if (debugLog) Debug.Log("[AIGunner] " + name + ": " + s, this); }
    }
}
