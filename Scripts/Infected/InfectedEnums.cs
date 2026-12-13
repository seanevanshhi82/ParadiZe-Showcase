using System;
using System.Collections.Generic;
using UnityEngine;

public class InfectedEnums : MonoBehaviour
{
    public enum InfectedState
    {
        //States tied to an Animator Integer Parameter in the InfectedController that determines its posture and state. 
        Dormant,
        Idle,
        Wandering,
        Searching,
        Crawling,
        Chase,
        Running,
        Attack,
        Feeding,
        SpecialAttack,
        JumpAttack,
        Climbing,
        Distracted,
        Dazed,
        Fence,
        Interacting,
        Dead
    }

    public enum InfectedStages
        //Carrier: Freshly infected, may still receive treatment.
        //Stage 1: Basic Level of the infection, Very common.
        //Stage 2: The first evolution of the virus.
        //Stage 3: Third and final evolution of the virus, extremely rare. 
    {
        Carrier,
        Stage_1,
        Stage_2,
        Stage_3

    }
    public enum InfectedDefintions
    {
        //Carriers
        Twitcher,
        Scratcher,
        Fevered,
        Rash,
        Rager,
        Dazed,

        //Stage One
        Walker,
        MouthBreather,
        Wanderer,
        Shuffler,
        Limper,           // (renamed from Limber 2026-11-19, same enum slot so saved values keep)
        Faker,
        Feeder,
        Runner,
        Seeker,
        Crawler,
        Dragger,
        Screetcher,
        Rotter,
        Charred,


        //Stage Two
        Lump,
        Bloater,
        Leaker,
        Skunk,
        Hunter,
        Stalker,
        Lurker,
        Screamer,
        Spitter,
        Squid,
        Lasher,
        Snatcher,
        Spiker,
        Echo,
        Slug,
        Bulker,

        //Stage 3
        Abomination,
        Behemoth,
        Berseker,
        Colossus,
        Devourer,
        Fleshwall,
        HiveSwarm,
        Juggernaut,
        Monstrocity,
        PlagueCarrier,
        Titan,

        //Stage One, added later (kept at the end so every saved Definition keeps its value)
        Shambler,   // 2026-11-20, Sean: slow walker, can't run


    }
    public enum InfectedGroups
    {
        //Groups of Infected that can be spawned together in a horde. Or created at run time. They can form naturally when a scream calls several together, 
        //or randomly when 1 infected follows a wandering infected. or if a Dormant is bumped into by another infected. They can also randomly wander off and leave the pack
        //if that pack does not have a target. When a pack or greater forms it should choose a leader either randomly or based on traits. The leader will determine the target
        //and the other infected will follow it. Groups can naturally break apart, or two groups can merge together if they meet. The group size is determined by the InfectedGroups enum.
        //The larger the group, the more dangerous it is.
        Pack, //4-6
       Gang, //7-10
       Infestation, //11-20
       Horde, //21-30
       Swarm, //31-50
       Plague //51+

    }
    public enum InfectedTraitType
    {
        Loner = 0,            // never joins packs / hordes, keeps its distance
        Blind = 1,
        Deaf = 2,
        MotionOnlyVision = 3, // only sees bodies that move
        Screamer = 4,         // calls others with a sound (an Infected noise), radius below
        VisionCap = 5,        // narrower view cone (engine cap 150)
        EvolvedLeader = 6,    // takes the leader slot of a leaderless group it joins
        Modifier = 7,         // plain scales only
        Ravenous = 8,         // hunger builds twice as fast, smells bodies from further
        Stalker = 9,          // creeps closer while you look at it, rushes when you turn away / get close
        Wanderlust = 10,      // roams four times as far
        Explorer = 11,        // wanders into houses / buildings
        LongMemory = 12,      // keeps after a lost target 3x as long, searches twice as long
        NeverForgets = 13,    // never stops hunting whoever hurt it
        Vengeful = 14,        // hit: goes straight for whoever did it (seen or not), angrier
        Dormant = 15,         // stands still, ignoring everything until someone is right there, it is hit, or a loud noise
        Nocturnal = 16,       // faster + sharper at night, sluggish by day
        DayLover = 17,        // the other way round
        VibrationSensitive = 18, // footsteps / engines alert it 2.5x
        FirePhobic = 19,      // won't come near a torch / lantern flame - backs off
        LightSensitive = 20,  // a beam (flashlight / headlamp / weapon light) on it makes it recoil and back off
        Skittish = 21,        // bolts away from gunfire close by / sometimes when hit, comes back later
        Ambusher = 22,        // waits motionless until prey is close, then lunges in a rage
        Cannibal = 23,        // feeds on infected bodies too
        TunnelVision = 24,    // narrow view, but once it has a target nothing else distracts it
        PlayDead = 25,        // lies like a corpse until prey comes close (the Infected Play Dead option)
        DoorOpener = 26,      // opens unlocked, unbarred doors instead of pounding them
        LockSmasher = 27,     // pounds doors three times as hard (locks / bars give sooner)
        WindowBreaker = 28,   // pounds through boarded windows three times as fast
        Echo = 29,            // freshly turned, still mimics people: walks, sits, leans, stumbles, keeps its back to survivors, runs and
                              // hides when studied - survivors take it for a person (can't target it) until they have watched its face
                              // long enough; lures them in and bites when they get close. Infected asleep in bed count as echoes too.
        BloodHound = 30,      // follows scent: smells survivors through walls (18 m) and keeps tracking a lost target by its trail
        // ---- mutations (2026-10-19, Sean) - same lists, same random rolls; Model + Bone show the growth
        Stench = 31,          // a horrible smell all round (Radius): survivors nearby grow nauseous (shaky aim, slow stamina, retching)
        Boils = 32,           // hit or bumped: a boil may pop - acid splash (burns + nausea) on survivors close by, enrages nearby infected
        ExtraLimbs = 33,      // attacks come 40% faster, grabs half as often again
        Tentacles = 34,       // reaches a metre further, grabs from 1.5 m further
        BoneSpurs = 35,       // natural armour (takes 35% less), cuts whoever hits it up close, hits 40% harder
        GiantArm = 36,        // one huge arm: slow dragging wind-up, a massive knockdown hit (x3), moves slower
        FleshWall = 37,       // grown too big to move: a wall of flesh (x5 health) that grabs anyone who comes close
        Herd = 38,            // the opposite of a loner: drifts to other infected and stays pressed up against them, joins packs eagerly
    }
    [Serializable]
    public class InfectedTrait
    {
        public InfectedTraitType type = InfectedTraitType.Loner;
        [Tooltip("Untick to switch this trait off without removing it.")]
        public bool enabled = true;
        [Tooltip("Screamer: how far the scream carries, metres.")]
        public float screamRadius = 25f;
        [Tooltip("Vision Cap: cone in degrees (engine cap 150).")]
        [Range(10f, 150f)] public float viewAngle = 150f;
        [Tooltip("Radius: how far Stench / Boils reach (m). Strength: Stench only, how strong (1 = normal).")]
        public float radius = 6f, strength = 1f;
        [Tooltip("Mutation look: a model put on this bone when it spawns (extra limb, tentacles, spurs, the giant arm, boils...).")]
        public GameObject model;
        public HumanBodyBones bone = HumanBodyBones.Chest;

        [Header("Scales (1 = no change; apply for any trait type)")]
        public float sightScale = 1f;
        public float hearingScale = 1f;
        [Tooltip("Alert gained from noises x this (0 = noises never alert it).")]
        public float noiseAlertScale = 1f;
        public float speedScale = 1f;
        [Tooltip("Group join threshold x this (below 1 joins more easily).")]
        public float joinThresholdScale = 1f;

        public InfectedTrait() { }
        public InfectedTrait(InfectedTraitType t) { type = t; }
        /// <summary> A full copy of this entry (every field, model reference included). </summary>
        public InfectedTrait Clone() => (InfectedTrait)MemberwiseClone();
    }

    /// <summary> Combined effect of every trait on one infected. </summary>
    public struct InfectedTraitMods
    {
        public bool Blind, Deaf, MotionOnly, Loner, Screamer, EvolvedLeader;
        /// <summary> Every trait type present (bit = type number) - Is(type) for the newer behaviour traits. </summary>
        public ulong Flags;
        public readonly bool Is(InfectedTraitType t) => (Flags & (1UL << (int)t)) != 0;
        public float Sight, Hearing, NoiseAlert, JoinThreshold, Speed, ViewCap, ScreamRadius, StenchRadius, StenchStrength;

        public static InfectedTraitMods Neutral => new() { Sight = 1f, Hearing = 1f, NoiseAlert = 1f, JoinThreshold = 1f, Speed = 1f };

        public readonly bool Has(InfectedTraitType t) => t switch
        {
            InfectedTraitType.Loner => Loner,
            InfectedTraitType.Blind => Blind,
            InfectedTraitType.Deaf => Deaf,
            InfectedTraitType.MotionOnlyVision => MotionOnly,
            InfectedTraitType.Screamer => Screamer,
            InfectedTraitType.VisionCap => ViewCap > 0f,
            InfectedTraitType.EvolvedLeader => EvolvedLeader,
            _ => false,
        };

        public void Add(InfectedTrait t)
        {
            if (t == null || !t.enabled) return;
            Flags |= 1UL << (int)t.type;
            if (t.type == InfectedTraitType.TunnelVision) { ViewCap = ViewCap > 0f ? Mathf.Min(ViewCap, 70f) : 70f; }
            switch (t.type)
            {
                case InfectedTraitType.Loner: Loner = true; break;
                case InfectedTraitType.Herd: JoinThreshold *= 0.5f; break;                                   // joins from twice as far
                case InfectedTraitType.Blind: Blind = true; break;
                case InfectedTraitType.Deaf: Deaf = true; break;
                case InfectedTraitType.MotionOnlyVision: MotionOnly = true; break;
                case InfectedTraitType.Screamer: Screamer = true; if (t.screamRadius > 0f) ScreamRadius = Mathf.Max(ScreamRadius, t.screamRadius); break;
                case InfectedTraitType.VisionCap: float cap = Mathf.Clamp(t.viewAngle, 10f, 150f); ViewCap = ViewCap > 0f ? Mathf.Min(ViewCap, cap) : cap; break;
                case InfectedTraitType.EvolvedLeader: EvolvedLeader = true; break;
                case InfectedTraitType.Stench: StenchRadius = Mathf.Max(StenchRadius, t.radius); StenchStrength = Mathf.Max(StenchStrength, t.strength); break;
            }
            Sight *= Mathf.Max(0f, t.sightScale);
            Hearing *= Mathf.Max(0f, t.hearingScale);
            NoiseAlert *= Mathf.Max(0f, t.noiseAlertScale);
            Speed *= Mathf.Max(0.05f, t.speedScale);
            JoinThreshold *= Mathf.Max(0.05f, t.joinThresholdScale);
        }

        /// <summary> Type asset's default traits first, then the infected's own list (both optional). </summary>
        public static InfectedTraitMods Gather(IList<InfectedTrait> typeTraits, IList<InfectedTrait> own)
        {
            var m = Neutral;
            if (typeTraits != null) foreach (var t in typeTraits) m.Add(t);
            if (own != null) foreach (var t in own) m.Add(t);
            return m;
        }
    }
}
