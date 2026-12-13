using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary> (Claude 2026-11-20, Sean's grab rules) Every character has both stats.
    /// Break Away = this character's base % to escape on each hidden roll (every 2 s) while grabbed.
    /// Grab Strength = how hard it is to escape this character's grabs (0 = no effect, 100 = escape chance halved).
    /// Roll chance % = victim Break Away x 100 / (100 + attacker Grab Strength) + Button East mash bonus. </summary>
    [DisallowMultipleComponent]
    public class GrabStats : MonoBehaviour
    {
        [Range(0f, 100f)] public float BreakAway = 25f;
        [Range(0f, 200f)] public float GrabStrength = 50f;

        public static float BreakAwayOf(Component c, float fallback = 25f)
        { var s = c != null ? c.GetComponentInParent<GrabStats>() : null; return s != null ? s.BreakAway : fallback; }
        public static float GrabStrengthOf(Component c, float fallback = 50f)
        { var s = c != null ? c.GetComponentInParent<GrabStats>() : null; return s != null ? s.GrabStrength : fallback; }
    }
}
