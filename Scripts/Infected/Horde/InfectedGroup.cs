// Infected groups / hordes (Claude 2026-11-19, from Sean's InfectedGroups enum).
// A group forms when a scream calls calm infected together, when a calm infected tags along behind a wandering one,
// when an infected bumps into a Dormant one, or when infected are placed / spawned together (InfectedGroupMember.spawnGroup,
// InfectedGroup.Create). It gets a leader (random, or by traits). The leader decides the target and everyone chases it;
// with no target the others trail the leader, now and then wander off, big groups can split, and two groups that meet
// merge. Size tier = InfectedEnums.InfectedGroups (Pack 4-6 ... Plague 51+): bigger = more damage + more Threat Level.
// Danger reuses Momentum: Threat Level (Momentum.groupWeightMultiplier), side / back multipliers (DamageBonus) for flanking,
// plus an encircle bonus for how much of the ring round the target the group covers.
using System.Collections.Generic;
using UnityEngine;
using State = InfectedEnums.InfectedState;

namespace ParadiZe.Infected.Horde
{
    public partial class InfectedGroup   // 2026-11-21: the 8 horde mechanics are in InfectedGroup.Mechanics.cs
    {
        public static readonly List<InfectedGroup> All = new();
        static readonly Dictionary<int, InfectedGroup> s_SpawnGroups = new();
        static int s_NextId = 1;

        public readonly int Id;
        public readonly List<InfectedGroupMember> Members = new();
        public InfectedGroupMember Leader { get; private set; }
        public Transform Target { get; private set; }
        /// <summary> Size tier, or null below a Pack (2-3 members). </summary>
        public InfectedEnums.InfectedGroups? Tier { get; private set; }
        /// <summary> 0..1, how much of the ring round the target is covered by members. </summary>
        public float Encircle { get; private set; }
        public int Count => Members.Count;

        float nextTick;
        HordeBalance B => HordeBalance.Get();

        InfectedGroup() { Id = s_NextId++; All.Add(this); }

        // domain reload is off in this project: clear statics and re-hook the scream event each Play
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear(); s_SpawnGroups.Clear(); s_NextId = 1; LeaderLost = null;
            InfectedBehavior.Screamed -= OnScream;
            InfectedBehavior.Screamed += OnScream;
        }

        // ================================================================== creating / joining
        /// <summary> Make a group out of these infected (a spawned pack / horde). Loners are left out. </summary>
        public static InfectedGroup Create(IEnumerable<InfectedBehavior> infected)
        {
            InfectedGroup g = null;
            foreach (var ib in infected)
            {
                var m = InfectedGroupMember.For(ib);
                if (m == null || !m.CanGroup) continue;
                if (g == null) g = m.Group ?? new InfectedGroup();
                g.Add(m);
            }
            g?.ChooseLeader();
            return g;
        }

        internal static void JoinSpawnGroup(InfectedGroupMember m)
        {
            if (!m.CanGroup) return;
            if (!s_SpawnGroups.TryGetValue(m.spawnGroup, out var g) || g.Count == 0) { g = new InfectedGroup(); s_SpawnGroups[m.spawnGroup] = g; }
            g.Add(m);
            g.ChooseLeader();
        }

        /// <summary> Join a's group with b (makes one with a as leader if neither has one). </summary>
        static InfectedGroup Pair(InfectedGroupMember leaderSide, InfectedGroupMember other, string why)
        {
            if (leaderSide.Group != null && leaderSide.Group == other.Group) return leaderSide.Group;
            if (leaderSide.Group != null && other.Group != null) return Merge(leaderSide.Group, other.Group);
            var g = leaderSide.Group ?? other.Group;
            if (g == null) { g = new InfectedGroup(); g.Add(leaderSide); g.Leader = leaderSide; }
            g.Add(leaderSide.Group == null ? leaderSide : other);
            if (g.Leader == null) g.ChooseLeader();
            if (HordeBalance.Get().debugLog) Debug.Log($"[Horde] group {g.Id} ({g.Count}) formed / grew: {why}", other);
            return g;
        }

        public bool Add(InfectedGroupMember m)
        {
            if (m == null || Members.Contains(m) || Count >= B.maxGroupSize) return false;
            m.Group?.Remove(m);
            Members.Add(m); m.Group = this;
            if (m.Infected != null && m.Infected.CurrentState == State.Dormant) m.Infected.WakeFromDormant(State.Wandering);
            if (Leader != null && m.Infected != null && m.Infected.Mods.EvolvedLeader && !Leader.Infected.Mods.EvolvedLeader) Leader = m;   // takes the leader slot
            nextTick = 0f;
            return true;
        }

        public void Remove(InfectedGroupMember m)
        {
            if (m == null || !Members.Remove(m)) return;
            if (m.Group == this) m.Group = null;
            m.ResetGroupEffects();
            if (Leader == m) { Leader = null; if (Count > 0 && !OnLeaderLost()) return; }
            if (Count < 2) Disband();
        }

        public void Disband()
        {
            foreach (var m in Members.ToArray()) { if (m != null) { m.Group = null; m.ResetGroupEffects(); } }
            Members.Clear(); Leader = null; Target = null;
            All.Remove(this);
        }

        static InfectedGroup Merge(InfectedGroup a, InfectedGroup b)
        {
            if (a == b) return a;
            var big = a.Count >= b.Count ? a : b; var small = big == a ? b : a;
            var smallLeader = small.Leader;
            foreach (var m in small.Members.ToArray()) { small.Members.Remove(m); m.Group = null; big.Add(m); }
            small.Disband();
            if (smallLeader != null && smallLeader.Group == big && smallLeader.Infected.Mods.EvolvedLeader && (big.Leader == null || !big.Leader.Infected.Mods.EvolvedLeader)) big.Leader = smallLeader;
            if (big.Leader == null) big.ChooseLeader();
            if (HordeBalance.Get().debugLog) Debug.Log($"[Horde] groups merged into {big.Id} ({big.Count}, {big.Tier?.ToString() ?? "no tier"})");
            return big;
        }

        /// <summary> Raised when a group loses its leader, with what happened (Traits / NextInList / DisbandHorde). </summary>
        public static event System.Action<InfectedGroup, LeaderLostRule> LeaderLost;

        /// <summary> Leader died / left: Horde Balance weights pick Traits (re-pick), Next In List or Disband Horde.
        /// Returns false if the group disbanded. </summary>
        bool OnLeaderLost()
        {
            var b = B;
            float wt = b.leaderLostTraitsWeight, wn = b.leaderLostNextInListWeight, wd = b.leaderLostDisbandWeight, sum = wt + wn + wd;
            var rule = LeaderLostRule.Traits;
            if (sum > 0f) { float r = Random.value * sum; rule = r < wt ? LeaderLostRule.Traits : r < wt + wn ? LeaderLostRule.NextInList : LeaderLostRule.DisbandHorde; }
            if (b.debugLog) Debug.Log($"[Horde] group {Id} lost its leader: {rule}");
            LeaderLost?.Invoke(this, rule);
            switch (rule)
            {
                case LeaderLostRule.DisbandHorde: Disband(); return false;
                case LeaderLostRule.NextInList:
                    foreach (var o in Members) if (o != null && o.Infected != null && o.Infected.IsActiveInfected) { Leader = o; return true; }
                    ChooseLeader(); return true;
                default: ChooseLeader(); return true;
            }
        }

        public void ChooseLeader()
        {
            InfectedGroupMember best = null; float bestScore = float.MinValue;
            foreach (var m in Members)
            {
                if (m == null || m.Infected == null || !m.Infected.IsActiveInfected) continue;
                float s = Random.value;
                if (B.leaderChoice == LeaderChoice.Traits)
                {
                    var mods = m.Infected.Mods;
                    if (mods.EvolvedLeader) s += 100f;
                    if (m.Momentum != null)
                    {
                        if (m.Momentum.HasTrait("Born Leader")) s += 50f;
                        s += m.Momentum.infectedStage * Mathf.Max(0.1f, m.Momentum.threatLevel);
                    }
                    if (mods.Is(InfectedEnums.InfectedTraitType.Herd)) s -= 5f;
                }
                if (s > bestScore) { bestScore = s; best = m; }
            }
            Leader = best;
        }

        // ================================================================== natural forming (called by members' checks)
        static void OnScream(InfectedBehavior screamer, float radius)
        {
            if (!HordeBalance.Get().screamFormsGroups || screamer == null) return;
            var sm = InfectedGroupMember.For(screamer);
            if (sm == null || !sm.CanGroup) return;
            float r2 = radius * radius;
            foreach (var o in InfectedGroupMember.All.ToArray())
            {
                if (o == null || o == sm || !o.CanGroup || o.Group == sm.Group && sm.Group != null) continue;
                if ((o.transform.position - screamer.transform.position).sqrMagnitude > r2) continue;
                if (o.Infected.Alerted && o.Group == null && o.Infected.CurrentTarget != null) continue;   // busy hunting on its own
                Pair(sm, o, $"{screamer.name} screamed");
            }
        }

        internal static void TryForm(InfectedGroupMember m)
        {
            var b = HordeBalance.Get();
            var ib = m.Infected;
            if (!m.CanGroup) return;
            Vector3 p = m.transform.position;

            // bumping a Dormant infected wakes it and they group up (any moving member, grouped or not)
            bool moving = ib.CurrentState != State.Dormant && ib.CurrentState != State.Idle && ib.CurrentState != State.Feeding;
            if (moving)
                foreach (var o in InfectedGroupMember.All)
                {
                    if (o == null || o == m || !o.CanGroup || o.Infected.CurrentState != State.Dormant) continue;
                    if ((o.transform.position - p).sqrMagnitude > b.dormantBumpRadius * b.dormantBumpRadius) continue;
                    o.Infected.WakeFromDormant(State.Wandering);
                    Pair(m, o, $"{m.name} bumped Dormant {o.name}");
                    return;
                }

            // a calm loose infected tags along behind a wandering one
            if (m.Group != null || ib.Alerted) return;
            if (ib.CurrentState != State.Idle && ib.CurrentState != State.Wandering) return;
            float chance = b.followWandererChance / Mathf.Max(0.05f, ib.Mods.JoinThreshold);
            if (Random.value > chance) return;
            float r2 = b.followWandererRadius * b.followWandererRadius;
            foreach (var o in InfectedGroupMember.All)
            {
                if (o == null || o == m || !o.CanGroup || o.Infected.CurrentState != State.Wandering) continue;
                if ((o.transform.position - p).sqrMagnitude > r2) continue;
                var leaderSide = o.Group != null && o.Group.Leader != null ? o.Group.Leader : o;
                Pair(leaderSide, m, $"{m.name} followed wanderer {o.name}");
                return;
            }
        }

        // ================================================================== group update (driven by its members)
        internal void TickIfDue()
        {
            if (Time.time < nextTick) return;
            float dt = nextTick <= 0f ? B.tickInterval : Time.time - (nextTick - B.tickInterval);
            nextTick = Time.time + B.tickInterval;
            Tick(Mathf.Clamp(dt, 0f, 2f));
        }

        void Tick(float dt)
        {
            var b = B;
            // drop the dead, corpses, loners-by-now and stragglers
            for (int i = Members.Count - 1; i >= 0; i--)
            {
                var m = Members[i];
                if (m == null || !m.CanGroup) { Remove(m); if (Count == 0) return; continue; }
            }
            if (Count < 2) { Disband(); return; }
            if (Leader == null || !Leader.CanGroup) ChooseLeader();
            if (Leader == null) { Disband(); return; }
            var lib = Leader.Infected;
            Vector3 lp = Leader.transform.position;
            for (int i = Members.Count - 1; i >= 0; i--)
                if (Members[i] != Leader && (Members[i].transform.position - lp).sqrMagnitude > b.maxLeaderDistance * b.maxLeaderDistance) { Remove(Members[i]); if (Count < 2) return; }

            // the leader decides the target; a follower that spots someone tells the leader
            Transform t = lib.CurrentTarget;
            if (t == null)
                foreach (var m in Members)
                    if (m != Leader && m.Infected.CurrentTarget != null && m.Infected.Alerted) { t = m.Infected.CurrentTarget; break; }
            if (t != null && VisionDead(t)) t = null;
            // (Claude 2026-11-30, Sean) share the freshest real sighting of t (where + when), never its live position:
            // the old per-tick ShareTarget(t) refreshed "last seen" forever, so groups followed you through walls / doors
            float seenAt = float.MinValue; Vector3 seenPos = default;
            if (t != null)
                foreach (var m in Members)
                {
                    var mi = m != null ? m.Infected : null;
                    if (mi != null && mi.CurrentTarget == t && mi.LastSeenTime > seenAt) { seenAt = mi.LastSeenTime; seenPos = mi.LastKnownPos; }
                }
            if (t != null && (seenAt == float.MinValue || Time.time - seenAt > lib.SightingMemory)) t = null;   // nobody has seen it lately
            if (t != null) lib.ShareTarget(t, seenPos, seenAt);
            Target = t;

            // size tier (bigger = more dangerous)
            Tier = TierFor(Count, b);
            int ti = Tier.HasValue ? (int)Tier.Value : -1;
            float tierDmg = ti >= 0 && ti < b.tierDamageMultiplier.Length ? b.tierDamageMultiplier[ti] : 1f;
            float tierThreat = ti >= 0 && ti < b.tierThreatMultiplier.Length ? b.tierThreatMultiplier[ti] : 1f;
            Encircle = Target != null ? EncircleCoverage(Target, b) : 0f;
            float dmg = tierDmg * (1f + b.encircleDamageBonus * Encircle);

            int slot = 0;
            Vector3 back = -Flat(Leader.transform.forward);
            foreach (var m in Members)
            {
                var ib = m.Infected;
                ib.GroupDamageMultiplier = dmg;
                ib.GroupFlankBonus = b.flankBonus;
                if (m.Momentum != null) m.Momentum.groupWeightMultiplier = tierThreat * (PileOnActive ? b.pileOnThreatMultiplier : 1f);
                if (m == Leader) { ib.HasFollowPoint = false; continue; }
                if (Target != null)
                {
                    ib.HasFollowPoint = false;
                    ib.ShareTarget(Target, seenPos, seenAt);   // only real sightings (no x-ray through walls)
                    continue;
                }
                // calm: trail the leader in a loose blob
                slot++;
                float ang = slot * 137.5f * Mathf.Deg2Rad;
                float ring = b.followSpread * (0.6f + 0.25f * Mathf.Sqrt(slot));
                ib.FollowSpread = b.followSpread;
                ib.FollowPoint = lp + back * ring + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * ring * 0.5f;
                ib.HasFollowPoint = true;
                if (!ib.Alerted)
                {
                    ib.CalmState = State.Wandering;
                    float far = (ib.transform.position - ib.FollowPoint).sqrMagnitude;
                    if (ib.CurrentState == State.Idle && far > b.followSpread * b.followSpread * 2.25f) ib.SetState(State.Wandering);
                }
            }

            if (Target != null) { TargetMechanics(dt, b); return; }
            ClearTargetMechanics();

            // calm group: the leader drifts it somewhere new now and then
            if (!lib.Alerted && Random.value < b.roamChancePerMinute * dt / 60f)
            {
                Vector2 r = Random.insideUnitCircle.normalized * b.roamDistance;
                lib.HomePosition = lp + new Vector3(r.x, 0f, r.y);
                if (lib.CurrentState == State.Idle || lib.CurrentState == State.Dormant) { lib.CalmState = State.Wandering; lib.SetState(State.Wandering); }
            }
            // members wander off on their own
            foreach (var m in Members.ToArray())
            {
                if (m == Leader || m.Group != this) continue;
                if (Random.value < b.leaveChancePerMinute * dt / 60f)
                {
                    Remove(m);
                    Vector2 r = Random.insideUnitCircle.normalized * b.roamDistance;
                    m.Infected.HomePosition = m.transform.position + new Vector3(r.x, 0f, r.y);
                    if (b.debugLog) Debug.Log($"[Horde] {m.name} wandered off from group {Id}", m);
                    if (Count < 2) return;
                }
            }
            // big groups split in two
            if (Count >= b.splitMinSize && Random.value < b.splitChancePerMinute * dt / 60f) Split();
            // groups that meet merge
            foreach (var o in All.ToArray())
            {
                if (o == this || o.Leader == null || o.Count == 0) continue;
                if ((o.Leader.transform.position - lp).sqrMagnitude > b.mergeRadius * b.mergeRadius) continue;
                if (Count + o.Count > b.maxGroupSize) continue;
                Merge(this, o);
                return;
            }
        }

        void Split()
        {
            var lp = Leader.transform.position;
            var others = new List<InfectedGroupMember>(Members);
            others.Remove(Leader);
            others.Sort((x, y) => (y.transform.position - lp).sqrMagnitude.CompareTo((x.transform.position - lp).sqrMagnitude));
            int n = others.Count / 2;
            if (n < 2) return;
            var g = new InfectedGroup();
            for (int i = 0; i < n; i++) { Members.Remove(others[i]); others[i].Group = null; g.Add(others[i]); }
            g.ChooseLeader();
            Vector2 r = Random.insideUnitCircle.normalized * B.roamDistance;
            if (g.Leader != null) g.Leader.Infected.HomePosition = g.Leader.transform.position + new Vector3(r.x, 0f, r.y);
            if (B.debugLog) Debug.Log($"[Horde] group {Id} split: {Count} + {g.Count}");
        }

        public static InfectedEnums.InfectedGroups? TierFor(int count, HordeBalance b)
        {
            InfectedEnums.InfectedGroups? tier = null;
            for (int i = 0; i < b.tierMinSize.Length; i++) if (count >= b.tierMinSize[i]) tier = (InfectedEnums.InfectedGroups)i;
            return tier;
        }

        float EncircleCoverage(Transform target, HordeBalance b)
        {
            float e = Combat.Advantage.MomentumBalance.Get().engageRadius;
            int sectors = Mathf.Max(3, b.encircleSectors);
            int mask = 0;
            Vector3 tp = target.position;
            foreach (var m in Members)
            {
                Vector3 d = m.transform.position - tp; d.y = 0f;
                if (d.sqrMagnitude > e * e || d.sqrMagnitude < 0.0001f) continue;
                float a = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg; if (a < 0f) a += 360f;
                mask |= 1 << Mathf.Min(sectors - 1, (int)(a / (360f / sectors)));
            }
            int c = 0; for (int i = 0; i < sectors; i++) if ((mask & (1 << i)) != 0) c++;
            return c <= 1 ? 0f : (float)c / sectors;
        }

        static bool VisionDead(Transform t) => AI.Vision.VisionCone.IsDead(t);
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized; }
    }
}
