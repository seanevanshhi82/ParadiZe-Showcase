// ParadiZe Momentum AI helpers (Claude 2026-11-19, stage 4).
//   TargetCostScale: infected (InfectedBehavior.Sense) treat exposed targets as closer: back turned to them, low Momentum,
//   staggered / knocked back / stunned. The current target gets a small "stickiness" discount so they don't flip-flop.
//   FlankSpot: where a squad member should stand to hit the target's exposed side / back (SquadManager Flank order).
using UnityEngine;

namespace ParadiZe.Combat.Advantage
{
    public static class MomentumAI
    {
        /// <summary> Multiply a candidate's distance by this (lower = more attractive). 1 when retarget is off. </summary>
        public static float TargetCostScale(Transform seeker, Transform candidate, Transform current)
        {
            var b = MomentumBalance.Get();
            if (!b.infectedRetarget || seeker == null || candidate == null) return 1f;
            float discount = 0f;
            Vector3 toSeeker = seeker.position - candidate.position; toSeeker.y = 0f;
            Vector3 fwd = candidate.forward; fwd.y = 0f;
            if (toSeeker.sqrMagnitude > 0.0001f && fwd.sqrMagnitude > 0.0001f && Vector3.Angle(fwd, toSeeker) >= b.backAngle)
                discount += b.exposedBackDiscount;
            var m = candidate.GetComponent<Momentum>();
            if (m != null)
            {
                discount += b.lowMomentumDiscount * Mathf.Clamp01(-m.Score / 100f);
                if (DamageBonus.CurrentStatus(candidate, b) != CombatStatus.None) discount += b.helplessDiscount;
            }
            if (candidate == current) discount += b.stickiness;
            return Mathf.Max(0.1f, 1f - discount);
        }

        /// <summary> A spot at the target's side / back by its own facing. Even slots go right, odd go left; slot 0/1 sit
        /// diagonally behind, later slots wrap further round. </summary>
        public static Vector3 FlankSpot(Transform target, int slot, float offset)
        {
            Vector3 f = target.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
            f.Normalize();
            float side = slot % 2 == 0 ? 1f : -1f;
            float ang = Mathf.Lerp(120f, 165f, Mathf.Clamp01((slot / 2) / 2f)) * side;   // degrees off the target's facing
            return target.position + Quaternion.Euler(0f, ang, 0f) * f * offset;
        }
    }
}
