// 2026-12-13 Claude: ported unchanged to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (same script GUID, so the ZTopia data assets load).
// Stat curve (2026-10-30, Claude - Sean: "a 1 in a stat is terrible, and 10 would be the equivalent as among the best in the world ... most
// players hovering around 4-6 ... the difference between points the biggest on 1 or 2 and 9 and 10: if you gained 10 between points, on
// point 9 you would gain 20, and point 10 would gain 30, and 2 would be 20 lower and 1 would be 30 lower").
// One editable table for every formula that turns a stat into a bonus: Assets/-Data/Resources/StatCurve.asset (built-in defaults if missing).
//   Stat (1-10, read straight from CharacterStats; above 10 counts as 10, below 1 as 1) -> Bonus (%), 5 = 0:
//   1 -65 | 2 -45 | 3 -35 | 4 -25 | 5 0 | 6 +10 | 7 +20 | 8 +30 | 9 +50 | 10 +80   (2026-10-31 shape: steps 20, 10, 10, 25, 10, 10, 10, 20, 30 -
//   big at the ends, a jump into the average 5, small in between; was -70 -40 -20 -10 0 +10 +20 +30 +50 +80)
//   Fractional stats (trait bonuses) blend between the two points.
// Docs/Formulas and Percentages.md "Stat curve".
using UnityEngine;

namespace ItsNotSoBad
{
    [CreateAssetMenu(menuName = "Ztopia/Stat Curve", fileName = "StatCurve")]
    public class StatCurve : ScriptableObject
    {
        public const string ResourcePath = "StatCurve";
        // 2026-10-31 (Sean): "the first 2 levels have the biggest difference between them and the last two do and add in the middle as well"
        // - small steps (10) except 1-2 (20) / 2nd-to-last pairs, a middle jump into 5 (25) and the top 8-9 (20) / 9-10 (30). Was -70 -40 -20 -10 0 +10 +20 +30 +50 +80.
        public static readonly float[] DefaultBonus = { -65f, -45f, -35f, -25f, 0f, 10f, 20f, 30f, 50f, 80f };

        [Tooltip("Bonus (%) for stat 1 .. 10 (element 0 = stat 1). 5 = average = 0.")]
        public float[] bonusPercent = (float[])DefaultBonus.Clone();

        /// <summary> Bonus (%) for a stat on the 1-10 scale (clamped; fractions blend). </summary>
        public static float Bonus(float stat) => Bonus(Default, stat);

        public static float Bonus(StatCurve c, float stat)
        {
            var t = c != null && c.bonusPercent != null && c.bonusPercent.Length >= 10 ? c.bonusPercent : DefaultBonus;
            float s = Mathf.Clamp(stat, 1f, 10f);
            int lo = Mathf.FloorToInt(s), hi = Mathf.Min(10, lo + 1);
            return Mathf.Lerp(t[lo - 1], t[hi - 1], s - lo);
        }

        /// <summary> 1 + Bonus/100 (e.g. stat 10 = x1.8, stat 1 = x0.3). </summary>
        public static float Gain(float stat) => 1f + Bonus(stat) / 100f;
        /// <summary> 1 - Bonus/100, never below min (e.g. a cost: stat 10 = x0.2, stat 1 = x1.7). </summary>
        public static float Reduce(float stat, float min = 0f) => Mathf.Max(min, 1f - Bonus(stat) / 100f);

        private static StatCurve cached; private static bool looked;
        public static StatCurve Default { get { if (!looked) { looked = true; cached = Resources.Load<StatCurve>(ResourcePath); } return cached; } }
    }
}
