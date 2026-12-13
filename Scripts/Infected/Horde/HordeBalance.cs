// Horde numbers (Claude 2026-11-19). Resources/Horde Balance.asset; code defaults are used if it is missing.
using UnityEngine;

namespace ParadiZe.Infected.Horde
{
    public enum LeaderChoice { Random, Traits }
    public enum LeaderLostRule { Traits, NextInList, DisbandHorde }

    [CreateAssetMenu(menuName = "ParadiZe/Infected/Horde Balance", fileName = "Horde Balance")]
    public class HordeBalance : ScriptableObject
    {
        [Header("Size tiers (InfectedGroups: Pack 4-6, Gang 7-10, Infestation 11-20, Horde 21-30, Swarm 31-50, Plague 51+)")]
        [Tooltip("Smallest group size for each tier, in enum order. Smaller groups (2-3) are a group without a tier.")]
        public int[] tierMinSize = { 4, 7, 11, 21, 31, 51 };
        [Tooltip("Attack damage x this for every member, per tier (bigger = more dangerous).")]
        public float[] tierDamageMultiplier = { 1.1f, 1.2f, 1.35f, 1.5f, 1.7f, 2f };
        [Tooltip("Momentum Threat Level x this for every member, per tier (survivors' meters feel the horde).")]
        public float[] tierThreatMultiplier = { 1.15f, 1.3f, 1.5f, 1.75f, 2f, 2.5f };

        [Header("Flank / encircle (reuses Momentum Balance: side / back multipliers, engage radius)")]
        [Tooltip("Group members' hits from the victim's side / back use Momentum Balance's side / back damage multipliers.")]
        public bool flankBonus = true;
        [Tooltip("Extra damage when the group surrounds its target completely (scaled by how much of the ring around it is covered).")]
        public float encircleDamageBonus = 0.3f;
        [Tooltip("The ring round the target is split into this many slices; each slice with a member in it counts.")]
        [Range(3, 16)] public int encircleSectors = 8;

        [Header("Forming")]
        public float checkInterval = 1f;
        [Tooltip("A calm infected may tag along behind a wandering infected this close (m).")]
        public float followWandererRadius = 6f;
        [Tooltip("Chance per check that it starts following (Herd trait / join threshold make it more likely).")]
        [Range(0f, 1f)] public float followWandererChance = 0.1f;
        [Tooltip("An infected this close to a Dormant one wakes it and they group up (m).")]
        public float dormantBumpRadius = 1.2f;
        [Tooltip("Calm infected that hear a scream join the screamer's group.")]
        public bool screamFormsGroups = true;
        [Tooltip("Two groups whose leaders come this close merge (m).")]
        public float mergeRadius = 8f;
        public int maxGroupSize = 200;

        [Header("Leader")]
        [Tooltip("Random: any member. Traits: Evolved Leader first, then Born Leader (Momentum trait), then the most threatening (stage x Threat Level); Herd infected rarely lead.")]
        public LeaderChoice leaderChoice = LeaderChoice.Traits;
        [Tooltip("2026-11-21 (Sean): when the leader dies or leaves, one of these happens, picked at random by weight. " +
                 "Traits = re-pick by Leader Choice, Next In List = the next member in the group takes over, Disband Horde = the group falls apart.")]
        [Min(0f)] public float leaderLostTraitsWeight = 0.6f;
        [Min(0f)] public float leaderLostNextInListWeight = 0.3f;
        [Min(0f)] public float leaderLostDisbandWeight = 0.1f;
        [Tooltip("Followers keep within this of the leader while calm (m).")]
        public float followSpread = 2.5f;
        [Tooltip("Chance per minute a calm leader drifts its whole group somewhere new.")]
        public float roamChancePerMinute = 0.6f;
        public float roamDistance = 15f;

        [Header("Breaking apart (only while the group has no target)")]
        [Tooltip("Chance per minute for each follower to wander off on its own.")]
        public float leaveChancePerMinute = 0.08f;
        [Tooltip("Chance per minute that a group this big splits in two.")]
        public float splitChancePerMinute = 0.05f;
        public int splitMinSize = 8;
        [Tooltip("A member farther than this from its leader drops out (m).")]
        public float maxLeaderDistance = 30f;

        // ================================================================== horde mechanics (Claude 2026-11-21, Sean approved all 8)
        [Header("1. Encircle (members spread to slots round the target, escape gaps first, then close in)")]
        public bool encircle = true;
        [Tooltip("Groups this big or bigger encircle (smaller ones just rush).")]
        public int encircleMinGroup = 3;
        [Tooltip("Members within this of the target take a ring slot (m). Farther ones just chase.")]
        public float encircleJoinDistance = 14f;
        [Tooltip("Ring radius while it forms (m); members hold here until the ring is closed.")]
        public float holdRingRadius = 3f;
        [Tooltip("Ring radius once closed = the infected's Attack Range x this.")]
        public float closeRingRangeScale = 0.85f;
        [Tooltip("Coverage (0-1 of the ring slices) that counts as closed: members step in to attack.")]
        [Range(0f, 1f)] public float closeRingCoverage = 0.6f;
        [Tooltip("Close in anyway after holding this long (s).")]
        public float maxHoldTime = 3f;
        [Tooltip("Most slots on the inner ring; extra members queue on a second ring.")]
        [Range(3, 16)] public int ringSlots = 8;

        [Header("2. Noise pull (gunshots / fights draw nearby groups)")]
        public bool noisePull = true;
        [Tooltip("A normal gunshot pulls groups whose leader is within this (m).")]
        public float gunshotPullRadius = 45f;
        [Tooltip("Suppressed guns (Gun Feel > Suppressed) x this.")]
        [Range(0f, 1f)] public float suppressedLoudness = 0.2f;
        [Tooltip("Melee / fight hits x this (Light, Medium, Heavy hit tiers). Melee kills are quiet.")]
        public float[] meleeHitLoudness = { 0.15f, 0.25f, 0.4f };
        [Tooltip("Loose (ungrouped) infected also hear it within the radius x this.")]
        [Range(0f, 1f)] public float looseInfectedPullScale = 0.5f;
        [Tooltip("The same group is pulled at most once per this (s).")]
        public float noiseCooldown = 2f;

        [Header("3. Swell (a group that sees prey calls stragglers, growing over time)")]
        public bool swell = true;
        public float swellInterval = 2f;
        public float swellStartRadius = 10f;
        [Tooltip("Radius grows by this per second the group keeps its target (m/s).")]
        public float swellGrowthPerSecond = 1.5f;
        public float swellMaxRadius = 35f;
        [Tooltip("Most stragglers pulled in per call.")]
        public int swellMaxPerCall = 4;

        [Header("4. Pile-on (a grab draws others to that spot; raises Threat Level)")]
        public bool pileOn = true;
        [Tooltip("Infected within this of the grab rush the victim (m). Grabber's group always does.")]
        public float pileOnRadius = 12f;
        [Tooltip("Momentum Threat Level x this for the grabber's group while the grab lasts.")]
        public float pileOnThreatMultiplier = 1.5f;
        public float pileOnDuration = 6f;

        [Header("5. Flank pressure (a few members always go for the back / sides)")]
        public bool flankPressure = true;
        [Tooltip("Members sent to the back / sides (back first, then left, right).")]
        [Range(0, 6)] public int flankers = 2;
        [Tooltip("Groups this big or bigger send flankers.")]
        public int flankMinGroup = 3;

        [Header("6. Corpse distraction (some members break off to feed)")]
        public bool corpseDistraction = true;
        [Tooltip("Chance per group tick that one member near a corpse breaks off (target groups too).")]
        [Range(0f, 1f)] public float feedBreakOffChance = 0.08f;
        [Tooltip("Corpse must be this close to the member (m).")]
        public float feedBreakOffRadius = 5f;
        [Tooltip("Never leaves fewer than this many chasing.")]
        public int feedKeepAtLeast = 3;
        [Tooltip("The leader never breaks off.")]
        public bool leaderNeverFeeds = true;

        [Header("7. Surge (faster with numbers on the target, slower when spread out)")]
        public bool surge = true;
        [Tooltip("Members within this of the target count as 'on' it (m).")]
        public float surgeEngageRadius = 6f;
        [Tooltip("Speed + this per extra member on the target.")]
        public float surgePerMember = 0.04f;
        public float surgeMaxMultiplier = 1.35f;
        [Tooltip("Average distance from the group's centre above this = spread out (m).")]
        public float surgeSpreadDistance = 10f;
        [Tooltip("Speed x this when spread out.")]
        [Range(0.3f, 1f)] public float spreadSlowMultiplier = 0.85f;

        [Header("8. Doors and cover (pound on barricades / cover, group durability damage)")]
        public bool poundCover = true;
        [Tooltip("Members this close to a blocker between them and the target pound on it (m).")]
        public float coverCheckDistance = 1.6f;
        [Tooltip("Target must be within this for members to pound its cover (m).")]
        public float coverTargetRange = 10f;
        [Tooltip("Objects with these root tags count as breakable cover (also: a Durability component, Door tag / layer, IInfectedDoor).")]
        public string[] coverTags = { "Barricade", "Cover" };
        [Tooltip("Cover health = its Durability (root tag, Durability Defaults) x this.")]
        public float coverHealthPerDurability = 60f;
        [Tooltip("Door / cover damage per bang + this for every other group member pounding the same thing.")]
        public float poundBonusPerMember = 0.35f;
        public float poundMaxMultiplier = 4f;
        [Tooltip("Busted cover (not doors) is switched off so the horde gets through.")]
        public bool breakCoverWhenBusted = true;

        [Header("Misc")]
        public float tickInterval = 0.5f;
        public bool debugLog;

        static HordeBalance cached;
        public static HordeBalance Get()
        {
            if (cached == null) cached = Resources.Load<HordeBalance>("Horde Balance");
            if (cached == null) cached = CreateInstance<HordeBalance>();
            return cached;
        }
    }
}
