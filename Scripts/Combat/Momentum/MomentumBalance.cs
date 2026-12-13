// ParadiZe Momentum balance (Claude 2026-11-19). Every number of the fight-advantage meter ("Momentum", -100..+100) and of the
// side / back / status damage bonuses lives in ONE asset: Assets/-Scripts/-Combat/Momentum/Resources/Momentum Balance.asset
// (menu ParadiZe > Combat > Momentum > Select Balance Asset). Stage 1 = threats, close support, flank, side/back + status damage.
using UnityEngine;

namespace ParadiZe.Combat.Advantage
{
    [CreateAssetMenu(menuName = "ParadiZe/Momentum Balance", fileName = "Momentum Balance")]
    public class MomentumBalance : ScriptableObject
    {
        [Header("Timing")]
        [Tooltip("Seconds between full recalculations of the score.")]
        [Min(0.05f)] public float recalcInterval = 0.5f;
        [Tooltip("Seconds between the cheap 'did anyone join / leave / die' check that forces an instant recalculation.")]
        [Min(0.05f)] public float membershipCheckInterval = 0.15f;
        [Tooltip("How fast the shown meter follows the real score (points per second).")]
        [Min(1f)] public float meterSmoothSpeed = 60f;

        [Header("Engagement zone (ray fan for terrain)")]
        [Tooltip("Radius of the engagement zone around the character.")]
        [Min(1f)] public float zoneRadius = 8f;
        [Tooltip("Rays in the fan (more = finer hallway / doorway shape).")]
        [Range(4, 48)] public int fanRays = 16;
        [Tooltip("Height of the fan above the feet.")]
        public float fanHeight = 1.2f;
        [Tooltip("Anything this close always counts, even behind a thin wall edge.")]
        [Min(0f)] public float alwaysCountRadius = 1.5f;
        [Tooltip("What blocks the fan (walls, terrain, props). Empty = Default layer.")]
        public LayerMask terrainMask = 1;

        [Header("Threats (enemies in the zone)")]
        [Tooltip("Score lost for each enemy in the zone.")]
        public float threatWeight = 18f;
        [Tooltip("Extra score lost for each enemy behind you (outside your front arc).")]
        public float behindThreatWeight = 10f;
        [Tooltip("Front arc, degrees either side of your facing. Enemies outside it are 'behind'.")]
        [Range(30f, 180f)] public float frontArc = 100f;
        [Tooltip("Max enemies counted (stops a horde pinning the meter forever).")]
        [Min(1)] public int maxThreatsCounted = 8;

        [Header("Character weight (stage / skill)")]
        [Tooltip("How much an infected of stage 1 / 2 / 3 counts (threat or, for infected, support). Survivors count 1 until the skill stat exists.")]
        public float[] stageWeights = { 1f, 1.5f, 2.25f };
        public float StageWeight(int stage) => stageWeights == null || stageWeights.Length == 0 ? 1f : stageWeights[Mathf.Clamp(stage, 1, stageWeights.Length) - 1];

        [Header("Close support (allies near you)")]
        [Tooltip("Allies within this distance count as close support.")]
        [Min(0.5f)] public float supportRadius = 5f;
        [Tooltip("Score gained for each ally in close support.")]
        public float supportWeight = 15f;
        [Min(1)] public int maxSupportCounted = 6;

        [Header("Flank (angle on your target)")]
        [Tooltip("Max score for standing at your target's back (scales from its side to its back).")]
        public float flankWeight = 20f;
        [Tooltip("Angle off the target's facing where flank score starts (side starts around 60).")]
        [Range(0f, 180f)] public float flankStartAngle = 60f;
        [Tooltip("Max score when you and an ally pincer the target (180 degrees apart around it).")]
        public float pincerWeight = 15f;
        [Tooltip("Allies within this distance of your target count as engaging it (for the pincer).")]
        [Min(0.5f)] public float engageRadius = 3f;

        [Header("Score")]
        [Tooltip("Out of a fight (no enemies in the zone) the score is 0.")]
        public bool zeroWhenNoThreats = true;
        [Tooltip("A target joining / leaving / dying, or a heavy hit / knockdown, recalculates at once.")]
        public bool instantUpdates = true;

        [Header("Side / back damage bonus (melee + ranged)")]
        [Tooltip("Angle off the victim's facing that counts as a side hit.")]
        [Range(0f, 180f)] public float sideAngle = 60f;
        [Tooltip("Angle off the victim's facing that counts as a back hit.")]
        [Range(0f, 180f)] public float backAngle = 120f;
        [Min(0f)] public float sideDamageMultiplier = 1.15f;
        [Min(0f)] public float backDamageMultiplier = 1.35f;

        [Header("Status damage bonus (victim is helpless)")]
        [Min(0f)] public float stunnedDamageMultiplier = 1.5f;
        [Min(0f)] public float staggeredDamageMultiplier = 1.25f;
        [Min(0f)] public float knockedBackDamageMultiplier = 1.4f;
        [Tooltip("Seconds a stagger counts after it starts.")]
        [Min(0f)] public float staggerWindow = 1.0f;
        [Tooltip("Seconds a knockback / knockdown counts after it starts.")]
        [Min(0f)] public float knockedBackWindow = 2.5f;
        [Tooltip("Crawling (tripped) infected count as knocked down.")]
        public bool crawlingCountsAsKnockedDown = true;
        [Tooltip("Malbers characters (Fran, survivors): a Heavy hit = knocked back, a Medium hit = staggered.")]
        public bool hitTierGivesStatus = true;
        [Tooltip("Cap on the combined (direction x status) multiplier.")]
        [Min(1f)] public float maxCombinedMultiplier = 2f;

        [Header("Stage 2: ranged threats + long-range support")]
        [Tooltip("Enemies with a gun out, beyond the zone but within this range and with line of sight, count as ranged threats.")]
        [Min(1f)] public float rangedRadius = 30f;
        [Tooltip("Score lost per ranged threat (x its weight).")]
        public float rangedThreatWeight = 10f;
        [Tooltip("Score gained per ally with a gun out, beyond close support, within Ranged Radius, who can see your target (or you).")]
        public float longSupportWeight = 8f;
        [Min(1)] public int maxRangedCounted = 6;
        [Tooltip("What blocks line of sight for ranged threats / support. Empty = Terrain Mask.")]
        public LayerMask sightMask = 0;

        [Header("Stage 2: suppression")]
        [Tooltip("Seconds you count as suppressed after a ranged hit lands on you.")]
        [Min(0f)] public float suppressedTime = 2f;
        [Tooltip("Score lost while you are suppressed.")]
        public float suppressedPenalty = 15f;
        [Tooltip("Score gained while your target is suppressed (your side is pinning it).")]
        public float targetSuppressedBonus = 10f;

        [Header("Stage 2: boosts (fade out over their time)")]
        [Tooltip("Score added when an ally arrives in close support.")]
        public float allyArrivalBoost = 15f;
        [Min(0.1f)] public float allyArrivalTime = 3f;
        [Tooltip("Score added to everyone on the killer's side in range when an enemy in their zone dies.")]
        public float killBoost = 10f;
        [Tooltip("Extra score for the one who landed the last hit.")]
        public float killerExtraBoost = 10f;
        [Min(0.1f)] public float killBoostTime = 4f;
        [Tooltip("Score lost by enemies of the dead one's killer... i.e. the dead one's allies in range lose this.")]
        public float allyDownPenalty = 12f;
        [Min(0.1f)] public float allyDownTime = 4f;
        [Tooltip("Cap on all boosts added together (either sign).")]
        [Min(0f)] public float maxBoostTotal = 40f;

        [Header("Stage 3: crit + status chance")]
        [Tooltip("Base crit chance of every hit.")]
        [Range(0f, 1f)] public float baseCritChance = 0.05f;
        [Tooltip("Extra crit chance at +100 Momentum (scales from 0 at 0 Momentum). Negative Momentum adds none.")]
        [Range(0f, 1f)] public float critChanceAtFullMomentum = 0.15f;
        [Min(1f)] public float critDamageMultiplier = 1.75f;
        [Tooltip("Chance a hit staggers the victim (Momentum status, gives the staggered damage bonus) at +100 Momentum.")]
        [Range(0f, 1f)] public float statusChanceAtFullMomentum = 0.1f;
        [Tooltip("Crits are NOT capped by Max Combined Multiplier when on.")]
        public bool critIgnoresCap = true;

        [Header("Stage 3: combo window")]
        [Tooltip("Extra normalized time added to the end of each combo sequence's input window at +100 Momentum (Malbers Combo Manager).")]
        [Range(0f, 0.5f)] public float comboWindowExtension = 0.15f;

        [Header("Stage 4: AI")]
        [Tooltip("Infected prefer exposed targets (back turned, low Momentum, staggered) over simply the nearest.")]
        public bool infectedRetarget = true;
        [Tooltip("Distance discount for a target whose back is to the infected (0.3 = counts as 30% closer).")]
        [Range(0f, 0.9f)] public float exposedBackDiscount = 0.3f;
        [Tooltip("Distance discount at -100 Momentum of the target (scales from 0 at 0).")]
        [Range(0f, 0.9f)] public float lowMomentumDiscount = 0.25f;
        [Tooltip("Distance discount for a staggered / knocked back / stunned target.")]
        [Range(0f, 0.9f)] public float helplessDiscount = 0.2f;
        [Tooltip("Current target counts this much closer (stops flip-flopping).")]
        [Range(0f, 0.9f)] public float stickiness = 0.15f;
        [Tooltip("Squad Flank order goes for the target's back / sides (by its facing) instead of the sides as seen from the leader.")]
        public bool squadFlankExposesBack = true;

        [Header("Debug")]
        public bool debugLog;

        static MomentumBalance cached;
        public static MomentumBalance Get()
        {
            if (cached == null) cached = Resources.Load<MomentumBalance>("Momentum Balance");
            if (cached == null) cached = CreateInstance<MomentumBalance>();   // defaults if the asset is missing
            return cached;
        }
    }
}
