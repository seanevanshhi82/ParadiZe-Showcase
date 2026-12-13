// Horde mechanics (Claude 2026-11-21, all 8 approved by Sean). Numbers: Resources/Horde Balance.asset (sections 1-8).
//  1 Encircle      members take slots round the target, the escape gap first, hold until the ring is closed, then step in.
//  2 Noise pull    gunshots (GunFeel.AnyFired) and fight hits (HitFeedback.AnyHit) pull calm groups; suppressed guns / melee less.
//  3 Swell         a group whose leader sees its prey keeps calling stragglers / smaller calm groups, radius grows over time.
//  4 Pile-on       a grab (InfectedBehavior.GrabStarted) sends the grabber's group + nearby infected at the victim; Threat Level up.
//  5 Flank         a few members always take the back / side slots (side / back multipliers via GroupFlankBonus).
//  6 Corpse        now and then a member near a corpse breaks off to feed and leaves the group (thins the horde).
//  7 Surge         speed up with more members on the target, slow down when spread out (GroupSpeedMultiplier).
//  8 Doors / cover members blocked by a door / barricade pound on it; more of the group on it = more damage per bang.
// Driven by InfectedGroup.Tick (only while the group has a target, except noise pull which is for calm groups).
using System.Collections.Generic;
using UnityEngine;
using State = InfectedEnums.InfectedState;

namespace ParadiZe.Infected.Horde
{
    public partial class InfectedGroup
    {
        float targetSince, lastNoiseTime = -99f, nextSwell, pileOnUntil;
        Transform lastTarget;
        Vector3 lastTargetPos, targetVel;

        /// <summary> A grab by one of the group is on: the group counts extra on Momentum Threat Level. </summary>
        public bool PileOnActive => Time.time < pileOnUntil;

        static readonly HashSet<GameObject> s_Cover = new();
        static readonly List<InfectedGroupMember> s_Free = new();
        static readonly List<float> s_Angles = new();
        static readonly List<bool> s_Flank = new();
        static readonly RaycastHit[] s_Hits = new RaycastHit[8];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void HookMechanics()
        {
            s_Cover.Clear();
            InfectedBehavior.GrabStarted -= OnGrabStarted; InfectedBehavior.GrabStarted += OnGrabStarted;
            InfectedBehavior.DoorBusted -= OnDoorBusted; InfectedBehavior.DoorBusted += OnDoorBusted;
            Combat.Feel.GunFeel.AnyFired -= OnGunFired; Combat.Feel.GunFeel.AnyFired += OnGunFired;
            Combat.Feel.HitFeedback.AnyHit -= OnAnyHit; Combat.Feel.HitFeedback.AnyHit += OnAnyHit;
        }

        // ================================================================== 2. noise pull
        static void OnGunFired(Combat.Feel.GunFeel gun, Vector3 pos)
        {
            if (gun == null) return;
            Noise(pos, gun.suppressed ? HordeBalance.Get().suppressedLoudness : 1f, gun.gameObject);
        }

        static void OnAnyHit(Combat.Feel.HitFeedback hf, Combat.Feel.HitTier tier, Vector3 point, Vector3 dir)
        {
            if (tier == Combat.Feel.HitTier.Ranged) return;   // the shot itself already made the noise
            var l = HordeBalance.Get().meleeHitLoudness;
            int i = (int)tier;
            Noise(point, l != null && i < l.Length ? l[i] : 0.25f, hf != null ? hf.gameObject : null);
        }

        /// <summary> A noise at pos (loudness 1 = a normal gunshot). Calm groups within Gunshot Pull Radius x loudness go
        /// to check it; loose infected within that x Loose Infected Pull Scale too. Call it from anything noisy. </summary>
        public static void Noise(Vector3 pos, float loudness, GameObject source = null)
        {
            var b = HordeBalance.Get();
            if (!b.noisePull || loudness <= 0f) return;
            float r = b.gunshotPullRadius * loudness, r2 = r * r;
            foreach (var g in All.ToArray())
            {
                if (g.Leader == null || g.Target != null || Time.time - g.lastNoiseTime < b.noiseCooldown) continue;
                if ((g.Leader.transform.position - pos).sqrMagnitude > r2) continue;
                g.lastNoiseTime = Time.time;
                foreach (var m in g.Members)
                {
                    if (m == null || m.Infected == null || m.Infected.Alerted || m.Infected.Mods.Deaf) continue;
                    Vector2 o = Random.insideUnitCircle * b.followSpread;
                    m.Infected.Distract(pos + new Vector3(o.x, 0f, o.y));
                }
                if (b.debugLog) Debug.Log($"[Horde] group {g.Id} ({g.Count}) pulled by noise {loudness:0.##}", source);
            }
            float lr = r * b.looseInfectedPullScale, lr2 = lr * lr;
            foreach (var m in InfectedGroupMember.All)
            {
                if (m == null || m.Group != null || m.Infected == null || !m.Infected.IsActiveInfected) continue;
                var ib = m.Infected;
                if (ib.Mods.Deaf || (ib.Alerted && ib.CurrentTarget != null)) continue;
                if ((m.transform.position - pos).sqrMagnitude <= lr2) ib.Distract(pos);
            }
        }

        // ================================================================== 4. pile-on
        static void OnGrabStarted(InfectedBehavior grabber, Transform victim)
        {
            var b = HordeBalance.Get();
            if (!b.pileOn || grabber == null || victim == null) return;
            var g = InfectedGroupMember.For(grabber)?.Group;
            if (g != null) g.pileOnUntil = Time.time + b.pileOnDuration;
            float r2 = b.pileOnRadius * b.pileOnRadius;
            int n = 0;
            foreach (var m in InfectedGroupMember.All)
            {
                if (m == null || m.Infected == null || m.Infected == grabber) continue;
                var ib = m.Infected;
                if (!ib.IsActiveInfected || ib.IsGrabbing || ib.CurrentState == State.Feeding) continue;
                bool same = g != null && m.Group == g;
                if (!same && (m.transform.position - victim.position).sqrMagnitude > r2) continue;
                if (!same && ib.Alerted && ib.CurrentTarget != null && ib.CurrentTarget != victim) continue;   // busy with someone else
                ib.ShareTarget(victim); n++;
            }
            if (b.debugLog) Debug.Log($"[Horde] pile-on: {grabber.name} grabbed {victim.name}, {n} rushing in", grabber);
        }

        // ================================================================== 8. busted cover
        static void OnDoorBusted(GameObject door, InfectedBehavior by)
        {
            if (door == null || !s_Cover.Remove(door)) return;
            if (HordeBalance.Get().breakCoverWhenBusted && door.GetComponentInParent<IInfectedDoor>() == null) door.SetActive(false);
        }

        // ================================================================== per tick, group has a target
        void ClearTargetMechanics()
        {
            lastTarget = null;
            foreach (var m in Members)
                if (m != null && m.Infected != null) { m.Infected.HasApproachPoint = false; m.Infected.ApproachHold = false; m.Infected.GroupSpeedMultiplier = 1f; m.Infected.GroupDoorDamageMultiplier = 1f; }
        }

        void TargetMechanics(float dt, HordeBalance b)
        {
            Transform t = Target;
            Vector3 tp = t.position;
            if (t != lastTarget) { lastTarget = t; targetSince = Time.time; lastTargetPos = tp; targetVel = Vector3.zero; nextSwell = 0f; }
            Vector3 v = (tp - lastTargetPos) / Mathf.Max(0.05f, dt); v.y = 0f;
            targetVel = Vector3.Lerp(targetVel, v, 0.5f);
            lastTargetPos = tp;

            // 6. corpse distraction (before anything else: the feeder leaves the group)
            if (b.corpseDistraction && Count > Mathf.Max(2, b.feedKeepAtLeast) && Random.value < b.feedBreakOffChance)
                foreach (var m in Members.ToArray())
                {
                    if (m == null || (b.leaderNeverFeeds && m == Leader) || m.Infected.IsGrabbing) continue;
                    if (!m.Infected.TryBreakOffToFeed(b.feedBreakOffRadius)) continue;
                    Remove(m);
                    if (b.debugLog) Debug.Log($"[Horde] {m.name} broke off from group {Id} to feed", m);
                    break;
                }
            if (Count < 2 || Leader == null || this.Target == null) return;

            // 3. swell
            if (b.swell && Time.time >= nextSwell) { nextSwell = Time.time + b.swellInterval; Swell(t, b); }

            // 7. surge
            Vector3 c = Vector3.zero; int on = 0;
            foreach (var m in Members) { c += m.transform.position; if (FlatDist(m.transform.position, tp) <= b.surgeEngageRadius) on++; }
            c /= Count;
            float spread = 0f; foreach (var m in Members) spread += FlatDist(m.transform.position, c);
            spread /= Count;
            float speed = 1f;
            if (b.surge)
            {
                speed = Mathf.Min(b.surgeMaxMultiplier, 1f + b.surgePerMember * Mathf.Max(0, on - 1));
                if (spread > b.surgeSpreadDistance) speed *= b.spreadSlowMultiplier;
            }
            foreach (var m in Members) { var ib = m.Infected; ib.GroupSpeedMultiplier = speed; ib.HasApproachPoint = false; ib.ApproachHold = false; }

            // 1 + 5. encircle / flank slots
            AssignSlots(t, tp, c, b);

            // 8. doors and cover
            if (b.poundCover) PoundCover(t, tp, b);
        }

        void Swell(Transform t, HordeBalance b)
        {
            var lib = Leader.Infected;
            if (!lib.HasLineOfSight(t)) return;
            float r = Mathf.Min(b.swellMaxRadius, b.swellStartRadius + b.swellGrowthPerSecond * (Time.time - targetSince));
            Vector3 lp = Leader.transform.position;
            int added = 0;
            foreach (var o in InfectedGroupMember.All.ToArray())
            {
                if (added >= b.swellMaxPerCall || Count >= b.maxGroupSize) break;
                if (o == null || o.Group == this || !o.CanGroup) continue;
                var oi = o.Infected;
                if (oi.CurrentState == State.Feeding || oi.IsGrabbing) continue;
                if ((o.transform.position - lp).sqrMagnitude > r * r) continue;
                if (oi.Alerted && oi.CurrentTarget != null && oi.CurrentTarget != t) continue;
                if (o.Group != null)
                {
                    if (o.Group.Target != null || o.Group.Count >= Count || Count + o.Group.Count > b.maxGroupSize) continue;
                    added += o.Group.Count;
                    Merge(this, o.Group);
                }
                else { if (!Add(o)) continue; added++; }
                oi.ShareTarget(t);
            }
            if (added > 0 && b.debugLog) Debug.Log($"[Horde] group {Id} swelled +{added} -> {Count} (radius {r:0})");
        }

        void AssignSlots(Transform t, Vector3 tp, Vector3 centre, HordeBalance b)
        {
            bool ring = b.encircle && Count >= b.encircleMinGroup;
            int flankers = b.flankPressure && Count >= b.flankMinGroup ? b.flankers : 0;
            if (!ring && flankers == 0) return;

            s_Free.Clear();
            float join2 = b.encircleJoinDistance * b.encircleJoinDistance;
            foreach (var m in Members)
            {
                var ib = m.Infected;
                if (ib.IsGrabbing || ib.IsInteracting || !ib.Alerted) continue;
                Vector3 d = m.transform.position - tp; d.y = 0f;
                if (d.sqrMagnitude <= join2) s_Free.Add(m);
            }
            if (s_Free.Count == 0) return;

            Vector3 face = Flat(t.forward);
            Vector3 escape = targetVel.sqrMagnitude > 0.25f ? Flat(targetVel) : Flat(tp - centre);   // where it would run: cut that off first
            int n = ring ? Mathf.Min(Mathf.Max(3, b.ringSlots), s_Free.Count) : Mathf.Min(flankers, s_Free.Count);
            bool closed = Encircle >= b.closeRingCoverage || Time.time - targetSince > b.maxHoldTime || PileOnActive || !ring;

            // slot angles (degrees round the target, 0 = escape direction), in priority order
            s_Angles.Clear(); s_Flank.Clear();
            float esc = Mathf.Atan2(escape.x, escape.z) * Mathf.Rad2Deg;
            float fwd = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            float step = 360f / Mathf.Max(1, n);
            var used = new bool[n];
            float[] flankDirs = { 180f, -90f, 90f, 135f, -135f, 180f };
            for (int f = 0; f < flankers && s_Angles.Count < n; f++)
            {
                float want = fwd + flankDirs[f % flankDirs.Length];
                if (!ring) { s_Angles.Add(want); s_Flank.Add(true); continue; }
                int best = -1; float bestD = float.MaxValue;
                for (int i = 0; i < n; i++) { if (used[i]) continue; float dd = Mathf.Abs(Mathf.DeltaAngle(esc + i * step, want)); if (dd < bestD) { bestD = dd; best = i; } }
                if (best < 0) break;
                used[best] = true; s_Angles.Add(esc + best * step); s_Flank.Add(true);
            }
            if (ring)
                for (int k = 0; k < n; k++)   // escape slot, then out from it both ways
                {
                    int i = (k % 2 == 1 ? (k + 1) / 2 : n - k / 2) % n;
                    if (used[i]) continue;
                    used[i] = true; s_Angles.Add(esc + i * step); s_Flank.Add(false);
                }

            for (int s = 0; s < s_Angles.Count && s_Free.Count > 0; s++)
            {
                Vector3 dir = Quaternion.Euler(0f, s_Angles[s], 0f) * Vector3.forward;
                // nearest free member to this slot
                int bi = 0; float bd = float.MaxValue;
                for (int i = 0; i < s_Free.Count; i++)
                {
                    float d = (s_Free[i].transform.position - (tp + dir * b.holdRingRadius)).sqrMagnitude;
                    if (d < bd) { bd = d; bi = i; }
                }
                var m = s_Free[bi]; s_Free.RemoveAt(bi);
                var ib = m.Infected;
                bool hold = !closed && !s_Flank[s];
                float radius = hold ? b.holdRingRadius : Mathf.Max(0.6f, ib.AttackRange * b.closeRingRangeScale);
                ib.ApproachPoint = tp + dir * radius;
                ib.HasApproachPoint = true;
                ib.ApproachHold = hold;
            }
            // members beyond the slots just press in behind
        }

        void PoundCover(Transform t, Vector3 tp, HordeBalance b)
        {
            float range2 = b.coverTargetRange * b.coverTargetRange;
            foreach (var m in Members)
            {
                var ib = m.Infected;
                if (ib.IsGrabbing || !ib.Alerted) continue;
                if (ib.IsInteracting)
                {
                    // more of the group pounding next to it = more damage per bang
                    int near = 0;
                    foreach (var o in Members) if (o != m && o.Infected.IsInteracting && (o.transform.position - m.transform.position).sqrMagnitude < 6.25f) near++;
                    ib.GroupDoorDamageMultiplier = Mathf.Min(b.poundMaxMultiplier, 1f + b.poundBonusPerMember * near);
                    continue;
                }
                ib.GroupDoorDamageMultiplier = 1f;
                Vector3 from = m.transform.position + Vector3.up * 1.1f;
                Vector3 to = tp + Vector3.up * 1.1f - from;
                if (to.sqrMagnitude > range2 || to.sqrMagnitude < 0.01f) continue;
                int hits = Physics.RaycastNonAlloc(from, to.normalized, s_Hits, Mathf.Min(b.coverCheckDistance, to.magnitude), ~0, QueryTriggerInteraction.Ignore);
                Collider blocker = null; float bd = float.MaxValue;
                for (int i = 0; i < hits; i++)
                {
                    var h = s_Hits[i];
                    if (h.collider == null || h.transform.IsChildOf(m.transform) || h.transform.IsChildOf(t)) continue;
                    if (h.collider.GetComponentInParent<InfectedBehavior>() != null || h.collider.GetComponentInParent<MalbersAnimations.MDamageable>() != null) continue;   // a body, not cover
                    if (h.distance < bd) { bd = h.distance; blocker = h.collider; }
                }
                if (blocker == null) continue;
                Transform cover = CoverRoot(blocker, ib, b, out bool isDoor);
                if (cover == null) continue;
                if (!isDoor)
                {
                    InfectedBehavior.SeedDoorHealth(cover, Mathf.Max(1f, Combat.Durability.Of(blocker)) * b.coverHealthPerDurability);
                    s_Cover.Add(cover.gameObject);
                }
                ib.BangOnDoor(cover);
                if (b.debugLog) Debug.Log($"[Horde] {m.name} pounding on {cover.name}", m);
            }
        }

        /// <summary> The breakable thing a collider belongs to: a door (Door tag / layer, IInfectedDoor) or cover (Durability
        /// component, or a root tag in Cover Tags). Null for plain walls / ground. </summary>
        static Transform CoverRoot(Collider c, InfectedBehavior ib, HordeBalance b, out bool isDoor)
        {
            isDoor = false;
            int doorLayer = LayerMask.NameToLayer(ib.DoorLayerName);
            for (Transform p = c.transform; p != null; p = p.parent)
                if ((!string.IsNullOrEmpty(ib.DoorTag) && p.gameObject.tag == ib.DoorTag) || (doorLayer >= 0 && p.gameObject.layer == doorLayer) || p.GetComponent<IInfectedDoor>() != null)
                { isDoor = true; return p; }
            var d = c.GetComponentInParent<Combat.Durability>();
            if (d != null) return d.transform;
            if (b.coverTags != null && b.coverTags.Length > 0)
            {
                var root = Combat.Durability.RootOf(c) as Component;
                Transform rt = root != null ? root.transform : c.transform;
                foreach (var tag in b.coverTags) if (!string.IsNullOrEmpty(tag) && rt.gameObject.tag == tag) return rt;
            }
            return null;
        }

        static float FlatDist(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
    }
}
