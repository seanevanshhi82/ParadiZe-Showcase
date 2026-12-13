// ParadiZe damage bonuses (Claude 2026-11-19). Works without the meter.
//   Direction: a hit from the victim's side or back does more (Momentum Balance: side / back multipliers).
//   Status: a stunned, staggered or knocked back / down victim takes more.
//   Crit (stage 3): base chance + more with the attacker's Momentum + traits; a hit can also stagger (status chance).
// Infected: InfectedBehavior.TakeDamage calls Multiplier() (its one damage choke point).
// Malbers characters (Fran, survivors): the Momentum component scales the hit through MDamageable's profile multiplier.
using UnityEngine;

namespace ParadiZe.Combat.Advantage
{
    public enum CombatStatus { None, Staggered, KnockedBack, Stunned }

    public static class DamageBonus
    {
        /// <summary> Raised on a heavy hit or knockdown (victim root, attacker). The meter recalculates at once. </summary>
        public static event System.Action<Transform, GameObject> BigHit;
        public static void RaiseBigHit(Transform victim, GameObject attacker) => BigHit?.Invoke(victim, attacker);
        /// <summary> Raised on a crit (victim, attacker) - hook crit effects / sounds here. </summary>
        public static event System.Action<Transform, GameObject> Crit;
        /// <summary> True if the last Multiplier() call rolled a crit. </summary>
        public static bool LastWasCrit { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { LastWasCrit = false; BigHit = null; Crit = null; }   // domain reload is off (Momentum re-subscribes in OnEnable)

        /// <summary> Total damage multiplier for a hit on victim from sourcePos (direction x status, capped). </summary>
        public static float Multiplier(Transform victim, Vector3 sourcePos, GameObject attacker)
        {
            if (victim == null) return 1f;
            var b = MomentumBalance.Get();
            float m = DirectionMultiplier(victim, attacker != null ? attacker.transform.position : sourcePos, b)
                    * StatusMultiplier(CurrentStatus(victim, b), b);
            m = Mathf.Min(m, b.maxCombinedMultiplier);

            // stage 3: crit + status chance from the attacker's Momentum and traits (Opportunist)
            var vm = victim.GetComponentInParent<Momentum>();
            var am = attacker != null ? attacker.GetComponentInParent<Momentum>() : null;
            if (vm != null && am != null) vm.LastAttacker = am.transform;
            LastWasCrit = false;
            float up = am != null ? Mathf.Clamp01(am.Score / 100f) : 0f;
            float crit = b.baseCritChance + b.critChanceAtFullMomentum * up + (am != null ? am.CritChanceBonus : 0f);
            if (crit > 0f && Random.value < crit)
            {
                LastWasCrit = true;
                m = b.critIgnoresCap ? m * b.critDamageMultiplier : Mathf.Min(m * b.critDamageMultiplier, b.maxCombinedMultiplier);
                Crit?.Invoke(victim, attacker);
            }
            float stat = b.statusChanceAtFullMomentum * up + (am != null ? am.StatusChanceBonus : 0f);
            if (vm != null && stat > 0f && Random.value < stat) vm.SetStatus(CombatStatus.Staggered, b.staggerWindow);   // for the NEXT hits

            if (b.debugLog && m != 1f) Debug.Log($"[DamageBonus] {victim.name} x{m:0.00} (status {CurrentStatus(victim, b)}{(LastWasCrit ? ", CRIT" : "")})", victim);
            return m;
        }

        public static float DirectionMultiplier(Transform victim, Vector3 from, MomentumBalance b)
        {
            Vector3 to = from - victim.position; to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return 1f;
            float ang = Vector3.Angle(Flat(victim.forward), to);
            return ang >= b.backAngle ? b.backDamageMultiplier : ang >= b.sideAngle ? b.sideDamageMultiplier : 1f;
        }

        public static float StatusMultiplier(CombatStatus s, MomentumBalance b) => s switch
        {
            CombatStatus.Stunned => b.stunnedDamageMultiplier,
            CombatStatus.KnockedBack => b.knockedBackDamageMultiplier,
            CombatStatus.Staggered => b.staggeredDamageMultiplier,
            _ => 1f
        };

        /// <summary> Status from the Momentum component (any character) and InfectedBehavior's last reaction. Strongest wins. </summary>
        public static CombatStatus CurrentStatus(Transform victim, MomentumBalance b)
        {
            var best = CombatStatus.None;
            var mo = victim.GetComponentInParent<Momentum>();
            if (mo != null) best = mo.Status;
            var ib = victim.GetComponentInParent<InfectedBehavior>();
            if (ib != null)
            {
                float age = Time.time - ib.LastReactionTime;
                var s = CombatStatus.None;
                if (b.crawlingCountsAsKnockedDown && ib.CurrentState.ToString() == "Crawling") s = CombatStatus.KnockedBack;
                else if ((ib.LastReaction == InfectedBehavior.ImpactReaction.Knockdown || ib.LastReaction == InfectedBehavior.ImpactReaction.Tripped)
                         && age <= b.knockedBackWindow) s = CombatStatus.KnockedBack;
                else if (ib.LastReaction == InfectedBehavior.ImpactReaction.Stagger && age <= b.staggerWindow) s = CombatStatus.Staggered;
                if (Rank(s) > Rank(best)) best = s;
            }
            return best;
        }

        public static int Rank(CombatStatus s) => s switch { CombatStatus.Stunned => 3, CombatStatus.KnockedBack => 2, CombatStatus.Staggered => 1, _ => 0 };
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 0.0001f ? Vector3.forward : v; }
    }
}
