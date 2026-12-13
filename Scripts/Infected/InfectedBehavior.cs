using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using State = InfectedEnums.InfectedState;

/// <summary>
/// The whole infected in one script (Cody 2026-11-17): stats, root-motion movement + scripted turning,
/// targeting / line of sight, the attack loop, impacts, feeding, death -> corpse, and corpses turning.
/// A dead body of any kind (infected or survivor) uses this same component in "corpse mode";
/// survivor death code calls InfectedBehavior.MakeCorpse(gameObject, canTurn).
/// </summary>
[DisallowMultipleComponent]
public class InfectedBehavior : MonoBehaviour
{
    // ------------------------------------------------------------------ original fields (kept)
    [Header("Type")]
    [Tooltip("Rolled 1..Type Count on spawn and sent to the Animator float 'Type' (Idle/Walk/Run + Feed style).")]
    public int Type;
    [Tooltip("How many Idle/Walk/Run styles to roll from (1..this).")]
    [Min(1)] public int TypeCount = 5;

    [Header("Movement")]
    public float MinSpeed = 1f;
    public float MaxSpeed = 3f;
    [Tooltip("Top speed rolled on spawn (m/s). At or above Run Speed Threshold it charges at run, below it walks.")]
    public float Speed;
    public float RunSpeedThreshold = 2f;

    [Header("Health")]
    public float MinHealth = 50f;
    public float MaxHealth = 100f;
    public float Health;
    [Tooltip("The health it spawned with (feeding heals back up to this).")]
    public float StartingHealth;

    // ------------------------------------------------------------------ state
    [Header("State")]
    [Tooltip("What it does when calm. Random Start picks Dormant / Idle / Wandering.")]
    public State StartState = State.Idle;
    public bool RandomStartState = true;
    [Tooltip("Animator 'State' = (int)InfectedState + this. The controller uses Dormant=1 ... Interacting=16, Dead=17.")]
    public int StateParamOffset = 1;
    public State CurrentState;
    public bool Alerted;
    public bool InAttackRange;
    public bool InFeedingRange;
    public bool IsDead;
    public bool CanWalk = true;

    [Header("Definition")]
    [Tooltip("What kind of infected this is (InfectedEnums.InfectedDefintions). Default Walker.")]
    public InfectedEnums.InfectedDefintions Definition = InfectedEnums.InfectedDefintions.Walker;
    [Tooltip("Definitions that scream (on spotting a target, or when TriggerScream() is called).")]
    public InfectedEnums.InfectedDefintions[] ScreamingDefinitions = { InfectedEnums.InfectedDefintions.Screetcher, InfectedEnums.InfectedDefintions.Screamer };

    [Header("Traits")]
    [Tooltip("Add traits here (Blind, Deaf, Screamer, LockSmasher...). Each entry can scale sight / hearing / speed.")]
    public List<InfectedEnums.InfectedTrait> Traits = new();

    // ------------------------------------------------------------------ senses
    [Header("Senses")]
    public float SightRange = 20f;
    [Range(10f, 360f)] public float ViewAngle = 120f;
    [Tooltip("Always notices a target this close, any direction (also wakes Dormant).")]
    public float CloseSenseRadius = 1.75f;
    [Tooltip("Close sense still needs a clear ray (no noticing you through a wall). Off = old behaviour.")]
    public bool CloseSenseNeedsSight = true;
    [Tooltip("Aim sight rays at the target's animated chest + ankle bones and look from this infected's head bone, " +
             "so crouching / crawling behind cover hides you. Off = old fixed heights (1.2 m / 0.15 m above the target).")]
    public bool UseBodyPointSight = true;
    public float HearingRange = 15f;
    [Tooltip("Seconds without seeing the target before it goes to the last known spot.")]
    public float LoseSightTime = 1f;
    [Tooltip("Seconds it looks around the last known spot before giving up.")]
    public float SearchTime = 6f;
    public float SenseInterval = 0.2f;
    public Vector3 EyeOffset = new(0f, 1.6f, 0f);

    [Header("Layers (auto-wired by name)")]
    public bool AutoWireLayers = true;
    public LayerMask TargetLayers;
    public LayerMask CorpseLayers;
    public LayerMask GroundLayers;
    public LayerMask LineOfSightBlockers;

    // ------------------------------------------------------------------ combat
    [Header("Attack")]
    public float AttackRange = 1.4f;
    public float AttackDamage = 10f;
    [Tooltip("Normal attacks roll ActionType 1..this.")]
    public int AttackVariants = 6;
    [Tooltip("When in range: weights for Normal / Special / Paired (80 / 10 / 10 by default; they don't need to add to 100).")]
    [Range(0f, 100f)] public float NormalAttackPercent = 80f;
    [Range(0f, 100f)] public float SpecialAttackPercent = 10f;
    [Range(0f, 100f)] public float PairedAttackPercent = 10f;
    public int SpecialAttackVariants = 5;
    [Tooltip("Arriving in range while charging at run: chance the Running Attack is used instead of the roll above.")]
    [Range(0f, 1f)] public float RunningAttackChance = 0.75f;
    public int RunningAttackVariants = 6;
    [Tooltip("Crawler: chance the crawl attack is the Power Forward one (SpecialAttack trigger).")]
    [Range(0f, 1f)] public float CrawlPowerAttackChance = 0.3f;
    public float AttackReach = 1.6f;
    [Tooltip("(2026-11-21 Sean: slower attacks) Seconds of pause after each attack before the next one (random in range). 0,0 = back to back.")]
    public Vector2 AttackCooldown = new Vector2(1.2f, 2.2f);
    [Header("Hitboxes (hands + mouth)")]
    [Tooltip("Child objects with a SphereCollider that deal the damage. Auto-filled from children named AttackHitbox_LeftHand / _RightHand / _Mouth.")]
    public List<SphereCollider> Hitboxes = new();
    public string[] HitboxNames = { "AttackHitbox_LeftHand", "AttackHitbox_RightHand", "AttackHitbox_Mouth" };
    [Tooltip("Hitboxes are live between these normalized times of the attack clip (unless an AttackHit() event opens them).")]
    [Range(0f, 1f)] public float HitWindowStart = 0.3f;
    [Range(0f, 1f)] public float HitWindowEnd = 0.6f;
    [Tooltip("An AttackHit() animation event opens the hitboxes for this many seconds.")]
    public float HitEventWindow = 0.15f;
    [Tooltip("Extra radius added to every hitbox sphere (m).")]
    public float HitboxPadding = 0.05f;
    [Tooltip("Layers the hitboxes can hit (auto: target layers + BodyPart).")]
    public LayerMask HitboxTargetLayers;
    [Tooltip("No hitboxes found: damage lands at this normalized time if the target is within Attack Reach.")]
    [Range(0f, 1f)] public float FallbackHitTime = 0.45f;
    public float AttackStartTimeout = 0.6f;

    [Header("Impacts")]
    public ImpactReaction WeakReaction = ImpactReaction.Hit;          // 1.x
    public ImpactReaction ModerateReaction = ImpactReaction.Stagger;  // 2.x
    public ImpactReaction StrongReaction = ImpactReaction.Knockdown;  // 3.x
    public ImpactReaction CriticalReaction = ImpactReaction.Knockdown;// 4.x  (5 = death)
    [Tooltip("Crawlers only take damage (no flinch) unless it kills them.")]
    public bool CrawlersIgnoreFlinch = true;
    [Tooltip("Tripped infected crawl for this long, then stand if Can Walk.")]
    public float CrawlRecoverTime = 6f;
    public float DamageTakenMultiplier = 1f;
    [Tooltip("Last hit reaction and when (read by the Momentum damage bonus: staggered / knocked down take more).")]
    public ImpactReaction LastReaction;
    public float LastReactionTime = -99f;
    [Header("Last impact (read only)")]
    public float LastImpactDirection;   // 1.0-8.9 map direction it came from (1 = north/up, clockwise)
    public int LastHitDirection;        // 1 front, 2 right, 3 back, 4 left
    public float LastImpactStrength;

    // ------------------------------------------------------------------ movement
    [Header("Root motion / turning")]
    public float TurnSpeed = 220f;
    public float AttackTurnSpeed = 300f;
    [Tooltip("Only walks forward when the target is within this angle in front, otherwise turns first (no sliding).")]
    public float MoveConeAngle = 35f;
    public float StopDistance = 0.3f;
    [Tooltip("Root motion never carries it closer than this (m) to its target, so attack lunges don't end up inside the target. 0 = off.")]
    public float PersonalSpace = 0.65f;
    [Tooltip("(Claude 2026-11-19) m/s the infected backs out when its target is inside Personal Space.")]
    public float PersonalSpacePushSpeed = 2.5f;
    public bool SnapToGround = true;
    [Tooltip("(Claude 2026-11-19) Physics body (non-kinematic Rigidbody): if the feet ever end up below the ground (sinking root motion, " +
             "thin floor colliders), lift it back onto the ground. Rays use Ground Layers.")]
    public bool KeepAboveGround = true;
    public float WanderRadius = 10f;
    public Vector2 WanderWait = new(3f, 8f);
    [Range(0f, 1f)] public float WalkParam = 0.5f;
    [Range(0f, 1f)] public float RunParam = 1f;
    public float ParamDamp = 0.15f;
    [Tooltip("In-place Walk/Run clips (no root motion): move it from script at its rolled Speed instead of walking on the spot.")]
    public bool RootMotionFallback = true;
    [Tooltip("Root motion slower than this (m/s) while it should be moving counts as an in-place clip.")]
    public float MinRootMotionSpeed = 0.15f;

    // ------------------------------------------------------------------ feeding
    [Header("Feeding")]
    public bool FeedsOnCorpses = true;
    public float FeedSearchRadius = 15f;
    public float FeedRangeTolerance = 0.35f;
    [Tooltip("While kneeling: if the body's feed spot is further than Feed Range Tolerance + this (m), it stands up at once and leaves Feed mode.")]
    public float FeedLeaveMargin = 0.5f;
    [Tooltip("After leaving a body with no target in sight, it picks one of these at random (Wandering / Idle / Dormant).")]
    public State[] AfterFeedStates = { State.Wandering, State.Idle, State.Dormant };
    public float HealthRegenPerSecond = 2f;
    [Tooltip("Once health is full, feeding keeps adding this much bonus per second (speed + strength).")]
    public float FeedBonusPerSecond = 0.01f;
    public float MaxFeedBonus = 0.5f;
    [Range(0f, 0.6f)] public float FeedSpeedAnimScale = 0.5f;
    public float FeedBonus;
    [Tooltip("Off screen while feeding: frozen this long (s), then it stands up and the corpse is gone.")]
    public float OffscreenFeedFreezeMax = 300f;

    [Header("Corpse (this body once dead)")]
    [Tooltip("A body that can come back as an infected. A dead infected never turns again.")]
    public bool CanTurn;
    public Vector2 TurnDelay = new(15f, 60f);
    [Tooltip("Turning timer runs this many times faster while infected feed on the body.")]
    public float FeedTurnAcceleration = 5f;
    [Tooltip("Total feeding seconds (all feeders added) before the body is finished.")]
    public float ConsumeTime = 120f;
    public int FeedSlots = 4;
    public float FeedSlotRadius = 0.85f;
    [Tooltip("0 = forever. Otherwise an untouched body is removed after this many seconds.")]
    public float CorpseLifetime = 0f;
    public string[] BellyTurnStates = { "TurnOnBelly", "TurnOnBelly2" };
    public string[] BackTurnStates = { "TurnOnBack" };
    public Vector3 HipsFrontAxis = Vector3.forward;
    [Tooltip("Controller a survivor body is switched to when it turns. Filled from any infected automatically.")]
    public RuntimeAnimatorController InfectedControllerOverride;
    public bool IsCorpse;
    public bool HasTurned;
    public float TurnTimer = -1f;
    public float Consumed;

    [Header("Events")]
    public UnityEvent OnDied;
    public UnityEvent OnTurned;
    public UnityEvent OnConsumed;

    /// <summary> victim, damage, attacker - raised when an attack connects (plug survivor health in here). </summary>
    public static event Action<GameObject, float, InfectedBehavior> AttackLanded;

    public enum ImpactReaction { None, Hit, Stagger, Knockdown, Tripped }

    /// <summary> Interactions sub-state: Animator State 16 + ActionType = this value.
    /// TO ADD ONE: 1) add a value here, 2) in InfectedController > Action Layer > Interactions add the clip state,
    /// tag it "Interact", add a transition from the Interactions "New State" with State Equals 16 + ActionType Equals (value)
    /// and an exit back to Action Layer "New State" (exit time for one-shots, State NotEqual 16 for loops),
    /// 3) if it loops, add it to Looping Interactions below, 4) call Interact(InteractionType.X, point). </summary>
    public enum InteractionType { None = 0, WallHeadBang = 1, WallArmBang = 2, ReactToSound = 3, BustThroughDoor = 4, Scream = 5 }

    [Header("Interactions")]
    public InteractionType[] LoopingInteractions = { InteractionType.WallHeadBang, InteractionType.WallArmBang };
    [Tooltip("Screams only if its Definition is in Screaming Definitions, it has the Screamer trait, or this is ticked.")]
    public bool CanScream;
    [Tooltip("Chance a screaming infected screams when it first spots a target (0 = only when TriggerScream() is called).")]
    [Range(0f, 1f)] public float ScreamOnSpotChance = 1f;
    [Tooltip("Other infected within this range come to check where a scream was.")]
    public float ScreamAlertRadius = 20f;
    [Tooltip("Chance a calm infected plays React To Sound before going to check a noise.")]
    [Range(0f, 1f)] public float ReactToSoundChance = 0.7f;
    public bool BustDoors = true;
    [Tooltip("(Claude 2026-11-27) On: an infected only pounds a door when its target (or where it last knew the target was) is on the other side. Off: any chasing / searching / distracted infected that walks into a door pounds it.")]
    public bool PoundOnlyForTarget = true;
    [Tooltip("A blocking collider with this tag (or on the Door layer if you add one) gets busted through.")]
    public string DoorTag = "Door";
    public string DoorLayerName = "Door";
    public float DoorCheckDistance = 1.2f;
    public float DoorBustCooldown = 4f;
    [Tooltip("Arm Bang on a door: damage per bang (LockSmasher trait x3).")]
    public float DoorDamagePerHit = 5f;
    public float DoorHitInterval = 1.2f;
    [Tooltip("Door health at or below this -> Bust Through Door.")]
    public float DoorBustHealth = 10f;
    [Tooltip("Health for doors without an IInfectedDoor component.")]
    public float DefaultDoorHealth = 100f;
    /// <summary> door, infected - raised when it busts a door (break / open the door here). </summary>
    public static event Action<GameObject, InfectedBehavior> DoorBusted;

    /// <summary> One paired (grab / bite) attack: attacker states in InfectedController and the matching victim states
    /// the attacked person plays (Start -> Loop -> End). Victim state names = victim clip names. </summary>
    [Serializable]
    public class PairedVariant
    {
        public string Name;
        [Tooltip("ActionType sent with Paired = true.")] public int ActionType = 1;
        [Tooltip("Crawling infected only (Base Layer > Crawling > Leg Bite).")] public bool Crawling;
        [Tooltip("Needs the infected behind the victim.")] public bool FromBehind;
        [Tooltip("Victim position relative to the infected (local space).")] public Vector3 VictimOffset = new(0f, 0f, 0.75f);
        [Tooltip("Victim yaw relative to the infected (180 = facing it).")] public float VictimYaw = 180f;
        public string[] AttackerStates;
        public string[] VictimStates;
        [NonSerialized] public int[] AttackerHashes;
    }

    [Header("Paired attacks")]
    // (Claude 2026-11-20) Sean's grab rules: loops keep going until the attacker is hit, either one dies, or the victim
    // breaks away (SurvivorGrabbed roll every 2 s, GrabStats). The old hold timer is no longer used.
    [HideInInspector] public float PairedHoldTime = 3f;
    [Tooltip("Keep the victim pinned at Victim Offset for the whole hold (paired clips stay lined up).")]
    public bool PinVictim = true;
    public float PairedDamagePerSecond = 8f;
    public float PairedAlignTime = 0.25f;
    public PairedVariant[] PairedVariants = DefaultPairedVariants();
    /// <summary> victim, victim state name, attacker - every time the victim should change clip. </summary>
    public static event Action<GameObject, string, InfectedBehavior> PairedVictimCue;
    /// <summary> victim, outcome (1 released, 2 killed, 3 broke free), attacker. </summary>
    public static event Action<GameObject, int, InfectedBehavior> PairedVictimEnd;

    public static PairedVariant[] DefaultPairedVariants()
    {
        const string BN = "Paired_Zombie_BiteAttempt_BiteNeck_", BL = "Paired_Zombie_Crawl_BiteLeg_", ZF = "ZombieFemale_";
        return new[]
        {
            new PairedVariant { Name = "Bite neck (front)", ActionType = 1, VictimOffset = new(0f, 0f, 0.75f), VictimYaw = 180f,
                AttackerStates = new[] { BN + "Start_Att", BN + "Loop_Att", BN + "End_Att" },
                VictimStates   = new[] { BN + "Start_Vic", BN + "Loop_Vic", BN + "End_Vic" } },
            new PairedVariant { Name = "Bite neck (from behind)", ActionType = 2, FromBehind = true, VictimOffset = new(0f, 0f, 0.6f), VictimYaw = 0f,
                AttackerStates = new[] { BN + "FromBehind_Start_Att", BN + "FromBehind_Loop_Att", BN + "FromBehind_End_Att" },
                VictimStates   = new[] { BN + "FromBehind_Start_Vic", BN + "FromBehind_Loop_Vic", BN + "FromBehind_End_Vic" } },
            new PairedVariant { Name = "Grab bite takedown", ActionType = 3, VictimOffset = new(0f, 0f, 0.7f), VictimYaw = 180f,
                AttackerStates = new[] { "Bite Att", "Bite Loop Att", "Bite Kill Att", "Bite End Att", "Bite PushOff Att" },
                VictimStates   = new[] { ZF + "GrabBiteTakeDownStartVictim", ZF + "GrabBiteTakeDownLoopVictim", ZF + "GrabBiteTakeDownKillVictim",
                                         ZF + "GrabBiteTakeDownKillEndVictim", ZF + "GrabTakeDownPushOffEndVictim" } },
            new PairedVariant { Name = "Grab", ActionType = 4, VictimOffset = new(0f, 0f, 0.7f), VictimYaw = 180f,
                AttackerStates = new[] { ZF + "GrabStartAttacker", ZF + "GrabLoopAttacker", ZF + "GrabEndAttacker", ZF + "GrabAndPushedOffAttacker" },
                VictimStates   = new[] { ZF + "GrabStartVictim", ZF + "GrabLoopVictim", ZF + "GrabEndVictim", ZF + "GrabAndPushedOffVictim" } },
            new PairedVariant { Name = "Crawl leg bite (front)", ActionType = 1, Crawling = true, VictimOffset = new(0f, 0f, 0.9f), VictimYaw = 180f,
                AttackerStates = new[] { "BiteFrontAttStart", "BiteLoopAtt", "BiteEndAtt" },
                VictimStates   = new[] { BL + "FromFront_Start_Vic", BL + "Loop_Vic", BL + "End_Vic" } },
            new PairedVariant { Name = "Crawl leg bite (behind)", ActionType = 2, Crawling = true, FromBehind = true, VictimOffset = new(0f, 0f, 0.9f), VictimYaw = 0f,
                AttackerStates = new[] { "Bite1AttStart", "BiteLoopAtt", "BiteEndAtt" },
                VictimStates   = new[] { BL + "Start_Vic", BL + "Loop_Vic", BL + "End_Vic" } },
            new PairedVariant { Name = "Crawl leg grab", ActionType = 3, Crawling = true, VictimOffset = new(0f, 0f, 1f), VictimYaw = 180f,
                AttackerStates = new[] { ZF + "CrawlLegGrabStartAttacker", ZF + "CrawlLegGrabLoopAttacker", ZF + "CrawlLegGrabEndAttacker", ZF + "CrawlLegGrabResistedHitsAttacker" },
                VictimStates   = new[] { ZF + "CrawlLegGrabStartVictim", ZF + "CrawlLegGrabLoopVictim", ZF + "CrawlLegGrabEndVictim", ZF + "CrawlLegGrabResistedHitsVictim" } },
        };
    }

    // ------------------------------------------------------------------ groups / hordes (Claude 2026-11-19, used by InfectedGroupMember)
    /// <summary> Every enabled InfectedBehavior (live infected and corpses). </summary>
    public static IReadOnlyList<InfectedBehavior> AllInfected => s_All;
    public Transform CurrentTarget => target;
    public InfectedEnums.InfectedTraitMods Mods => mods;
    public bool IsTurning => turningInProgress;
    /// <summary> True while it is a live infected that can act (not dead, a corpse or mid-turn). </summary>
    public bool IsActiveInfected => !IsDead && !IsCorpse && !turningInProgress;
    public Vector3 HomePosition { get => homePos; set => homePos = value; }
    /// <summary> Group danger: attack damage x this (size tier x encircle), set by the group. </summary>
    [NonSerialized] public float GroupDamageMultiplier = 1f;
    /// <summary> In a group: hits from the victim's side / back use Momentum Balance's side / back multipliers. </summary>
    [NonSerialized] public bool GroupFlankBonus;
    /// <summary> Following a leader: calm wandering picks spots around Follow Point instead of Home. </summary>
    [NonSerialized] public bool HasFollowPoint;
    [NonSerialized] public Vector3 FollowPoint;
    [NonSerialized] public float FollowSpread = 2.5f;
    // (Claude 2026-11-21) horde mechanics (HordeMechanics / InfectedGroup set these; 1 / false = lone infected, unchanged)
    /// <summary> Encircle / flank: while chasing, go to this slot round the target instead of straight at it. </summary>
    [NonSerialized] public bool HasApproachPoint;
    [NonSerialized] public Vector3 ApproachPoint;
    /// <summary> Hold at the approach point (ring not closed yet) instead of stepping in. </summary>
    [NonSerialized] public bool ApproachHold;
    /// <summary> Surge: move / Animator speed x this while moving. </summary>
    [NonSerialized] public float GroupSpeedMultiplier = 1f;
    /// <summary> Doors and cover: door / barricade damage per bang x this (more of the group pounding = faster). </summary>
    [NonSerialized] public float GroupDoorDamageMultiplier = 1f;
    /// <summary> Raised when a grab / bite starts (grabber, victim). Pile-on uses it. </summary>
    public static event Action<InfectedBehavior, Transform> GrabStarted;
    public bool IsInteracting => CurrentState == State.Interacting;
    /// <summary> Give a door / barricade health if it has none yet (no IInfectedDoor). </summary>
    public static void SeedDoorHealth(Transform door, float health) { if (door != null && !s_DoorHealth.ContainsKey(door)) s_DoorHealth[door] = health; }
    /// <summary> Corpse distraction: drop the chase and go feed on a corpse within radius. False if none / not allowed. </summary>
    public bool TryBreakOffToFeed(float radius)
    {
        if (!FeedsOnCorpses || !IsActiveInfected || pairedActive || concealed || CurrentState == State.Feeding || attackInProgress) return false;
        var food = FindFood(radius);
        if (food == null) return false;
        CalmDown();
        BeginApproachFood(food);
        return CurrentState == State.Feeding;
    }
    /// <summary> Raised when an infected screams (screamer, radius). Groups form from it. </summary>
    public static event Action<InfectedBehavior, float> Screamed;

    /// <summary> Group leader passes its target on: chase it (no scream). </summary>
    public void ShareTarget(Transform t)
    {
        if (t == null || !IsActiveInfected || pairedActive || concealed) return;
        target = t; lastSeenTime = Time.time; lastKnownPos = t.position;
        if (!Alerted) BecomeAlerted(false);
    }

    /// <summary> (Claude 2026-11-30, Sean) Group passes on what a member actually SAW (where + when), not the target's live
    /// position, so a group can't track someone through walls. Older news than its own is ignored. </summary>
    public void ShareTarget(Transform t, Vector3 seenPos, float seenTime)
    {
        if (t == null || !IsActiveInfected || pairedActive || concealed) return;
        if (target == t && seenTime <= lastSeenTime) return;
        target = t; lastSeenTime = seenTime; lastKnownPos = seenPos;
        if (!Alerted) BecomeAlerted(false);
    }
    public float LastSeenTime => lastSeenTime;
    public Vector3 LastKnownPos => lastKnownPos;
    /// <summary> How long a sighting stays worth chasing / searching (memory + search time). </summary>
    public float SightingMemory => LoseSightTime * (mods.Is(InfectedEnums.InfectedTraitType.LongMemory) ? 3f : 1f) + SearchTime;

    /// <summary> Wake from Dormant (bumped by another infected, joined a group). </summary>
    public void WakeFromDormant(State next = State.Idle)
    {
        if (!IsActiveInfected || CurrentState != State.Dormant) return;
        if (calmState == State.Dormant) calmState = next;
        SetState(next);
    }

    /// <summary> The calm state it returns to (Idle / Wandering / Dormant). </summary>
    public State CalmState { get => calmState; set { if (value <= State.Wandering) calmState = value; } }

    float HitDamage(Transform victim)
    {
        float dmg = AttackDamage * (1f + FeedBonus) * GroupDamageMultiplier;
        if (GroupFlankBonus && victim != null)
            dmg *= ParadiZe.Combat.Advantage.DamageBonus.DirectionMultiplier(victim, transform.position, ParadiZe.Combat.Advantage.MomentumBalance.Get());
        return dmg;
    }

    // ------------------------------------------------------------------ type rules (Claude 2026-11-19, Resources/Infected Type Rules)
    /// <summary> This Definition's movement / disguise rule. </summary>
    public InfectedTypeRule TypeRule => typeRule ??= InfectedTypeRules.For(Definition);
    [NonSerialized] InfectedTypeRule typeRule;
    public bool AllowRun => TypeRule.canRun && !TypeRule.stationary && !TypeRule.crawlOnly;
    public bool AllowWalk => TypeRule.canWalk && !TypeRule.stationary && !TypeRule.crawlOnly;
    /// <summary> Faker / Echo still in disguise: not a target, not counted by Momentum. </summary>
    public bool IsConcealed => concealed;
    bool concealed;
    int concealRootLayer = -1;
    float watchTimer, lungeUntil, nextConcealCheck, nextAttackAt;

    /// <summary> Re-read the rule for the current Definition and apply its fixed settings (Character Setup calls this too). </summary>
    public void ApplyTypeRule()
    {
        typeRule = InfectedTypeRules.For(Definition);
        if (typeRule.crawlOnly) CanWalk = false;          // the Animator's Crawl -> Stand transition needs CanWalk
    }

    /// <summary> Movement param allowed by the rule (0 = stand, Walk Param, Run Param). </summary>
    float ClampMoveParam(float param)
    {
        var r = TypeRule;
        if (r.stationary || param <= 0f) return r.stationary ? 0f : param;
        if (CurrentState == State.Crawling) return param;
        if (!r.canWalk && r.canRun) return RunParam;      // never walks: Idle or Run
        if (!r.canRun && param > WalkParam) return WalkParam;
        return param;
    }

    /// <summary> States a crawl-only infected can't stand up for become Crawling. </summary>
    State RestrictState(State s)
    {
        if (!TypeRule.crawlOnly || concealed) return s;
        switch (s)
        {
            case State.Idle: case State.Wandering: case State.Dormant: case State.Searching: case State.Chase:
            case State.Running: case State.Distracted: case State.Interacting: case State.Fence: return State.Crawling;
        }
        return s;
    }

    /// <summary> Animator speed for the rules: half-speed walkers, 2x paired grabs, Echo lunges. Feeding keeps its own speed. </summary>
    void ApplyAnimSpeed()
    {
        if (anim == null || frozen || CurrentState == State.Feeding) return;
        float s = 1f + FeedBonus * FeedSpeedAnimScale;
        var r = TypeRule;
        if (pairedActive) { }   // grab speed comes from StartGrab's GrabSpeed param (both sides), not the Animator speed
        else if (!InActionTag())
        {
            float sp = HasParam(P_Speed) ? anim.GetFloat(P_Speed) : 0f;
            if (Time.time < lungeUntil && sp > 0.05f) s *= r.revealLungeSpeed;
            else if (sp > 0.05f && sp <= WalkParam + 0.1f && CurrentState != State.Crawling) s *= r.walkSpeedScale;
            if (sp > 0.05f) s *= GroupSpeedMultiplier;   // (Claude 2026-11-21) horde surge
        }
        if (!Mathf.Approximately(anim.speed, s)) anim.speed = s;
    }

    bool InActionTag() => InTag(0, T_Impact) || InTag(0, T_Turn) || (actionLayer >= 0 && (InTag(actionLayer, T_Attack) || InTag(actionLayer, T_Interact)));

    /// <summary> Root-motion fallback speed x the same rule factors. </summary>
    float RuleMoveFactor(float sp)
    {
        var r = TypeRule;
        float f = r.stepScale;
        if (Time.time < lungeUntil) f *= r.revealLungeSpeed;
        else if (sp <= WalkParam + 0.1f && CurrentState != State.Crawling) f *= r.walkSpeedScale;
        return f;
    }

    // ---- Faker / Echo disguise
    void EnterConceal()
    {
        var r = TypeRule;
        if (r.conceal == InfectedConceal.None || concealed) return;
        concealed = true; watchTimer = 0f;
        Alerted = false; target = null; SetB(P_Alerted, false);
        string layerName = r.conceal == InfectedConceal.PlayDead ? "Corpse" : "Neutral";   // looks like a body / a survivor to everyone
        int l = LayerMask.NameToLayer(layerName);
        if (l >= 0) SetConcealLayer(l);
        var mo = GetComponent<ParadiZe.Combat.Advantage.Momentum>(); if (mo != null) mo.concealed = true;
        if (r.conceal == InfectedConceal.PlayDead)
        {
            calmState = State.Dormant; SetState(State.Dormant);   // script stays calm
            SetB(P_Dead, true);                                    // Any State -> Dead: lies in the Dead pose
        }
        else
        {
            calmState = State.Idle; SetState(State.Idle);
            if (r.busyStates != null && r.busyStates.Length > 0 && anim != null)
            {
                var s = r.busyStates[UnityEngine.Random.Range(0, r.busyStates.Length)];
                if (!string.IsNullOrEmpty(s) && anim.HasState(0, Animator.StringToHash(s))) anim.CrossFadeInFixedTime(s, 0.3f, 0);
            }
        }
    }

    void SetConcealLayer(int layer)
    {
        concealRootLayer = gameObject.layer;
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t == transform || t.gameObject.layer == concealRootLayer) t.gameObject.layer = layer;
    }

    void ClearConcealLayer()
    {
        if (concealRootLayer < 0) return;
        int now = gameObject.layer;
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t == transform || t.gameObject.layer == now) t.gameObject.layer = concealRootLayer;
        concealRootLayer = -1;
    }

    /// <summary> Drop the disguise and go for who (grab = try the paired grab at once). </summary>
    public void Reveal(Transform who, bool lunge)
    {
        if (!concealed) return;
        concealed = false;
        ClearConcealLayer();
        var mo = GetComponent<ParadiZe.Combat.Advantage.Momentum>(); if (mo != null) mo.concealed = false;
        var r = TypeRule;
        if (r.conceal == InfectedConceal.PlayDead)
        {
            SetB(P_Dead, false);
            if (anim != null && anim.HasState(0, Animator.StringToHash("Crawling"))) anim.CrossFadeInFixedTime("Crawling", 0.25f, 0);
            SetState(State.Crawling);
        }
        if (who == null) return;
        target = who; lastSeenTime = Time.time; lastKnownPos = who.position;
        if (lunge) lungeUntil = Time.time + 4f;
        BecomeAlerted(false);
        if (r.conceal == InfectedConceal.PlayDead) StartGrab(who, "Crawl leg grab", r.pairedAnimSpeed, true);   // leg grab from the floor (2x, both sides)
    }

    void ConcealUpdate(float dt)
    {
        var r = TypeRule;
        Drive(Vector3.zero, 0f, dt, true);
        if (Time.time < nextConcealCheck) { if (r.conceal == InfectedConceal.Echo && backTo != null) FaceAway(backTo, dt); return; }
        nextConcealCheck = Time.time + SenseInterval;
        float dtc = SenseInterval;
        Transform closest = null; float closestD = float.MaxValue; bool watched = false;
        float radius = r.conceal == InfectedConceal.PlayDead ? Mathf.Max(r.revealDistance, 0.5f) : Mathf.Max(SightRange, r.faceSeeDistance);
        int n = Physics.OverlapSphereNonAlloc(transform.position, radius, s_Overlap, TargetLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var root = TargetRoot(s_Overlap[i]);
            if (root == null || root == transform || root.GetComponent<InfectedBehavior>() != null) continue;
            if (ParadiZe.AI.Vision.VisionCone.IsDead(root)) continue;
            float d = FlatDistance(transform.position, root.position);
            if (d < closestD) { closestD = d; closest = root; }
            if (r.conceal != InfectedConceal.Echo) continue;
            Vector3 toEcho = transform.position - root.position; toEcho.y = 0f;
            float look = Vector3.Angle(Flat(root.forward), toEcho);
            if (IsPlayer(root) && Camera.main != null) look = Mathf.Min(look, Vector3.Angle(Flat(Camera.main.transform.forward), toEcho));
            // seeing its face gives it away
            if (d <= r.faceSeeDistance && look < 40f && Vector3.Angle(Flat(transform.forward), -toEcho) < 60f && HasLineOfSight(root)) { Reveal(root, false); return; }
            // watched by someone with nothing else to fight
            if (!watched && d <= SightRange && look < r.watchAngle && NothingElseToFight(root) && HasLineOfSight(root))
            {
                watched = true; watchTimer += dtc;
                if (watchTimer >= r.watchTime) { Reveal(root, false); return; }
            }
        }
        if (closest != null && closestD <= r.revealDistance) { Reveal(closest, r.conceal == InfectedConceal.Echo); return; }
        if (!watched) watchTimer = Mathf.Max(0f, watchTimer - dtc * 0.5f);
        backTo = r.conceal == InfectedConceal.Echo ? closest : null;
        if (backTo != null) FaceAway(backTo, dt);
    }
    Transform backTo;

    void FaceAway(Transform from, float dt)
    {
        Vector3 away = transform.position - from.position; away.y = 0f;
        if (away.sqrMagnitude > 0.0001f) Face(transform.position + away, TurnSpeed * 0.35f, dt);   // slow, natural turn
    }

    static bool IsPlayer(Transform t) { var pi = t.GetComponent<UnityEngine.InputSystem.PlayerInput>(); return pi != null && pi.enabled; }
    static bool NothingElseToFight(Transform survivor)
    {
        var m = survivor.GetComponent<ParadiZe.Combat.Advantage.Momentum>();
        return m == null || m.Threats == 0;
    }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ------------------------------------------------------------------ private
    static readonly List<InfectedBehavior> s_All = new();
    static RuntimeAnimatorController s_InfectedController;
    static readonly Collider[] s_Overlap = new Collider[64];
    static readonly RaycastHit[] s_Hits = new RaycastHit[16];

    Animator anim;
    NavMeshAgent agent;
    Rigidbody body;
    CharacterController cc;
    Renderer[] renderers;
    readonly HashSet<int> animParams = new();
    int actionLayer = -1;
    InfectedEnums.InfectedTraitMods mods = InfectedEnums.InfectedTraitMods.Neutral;

    Transform target;
    Vector3 lastKnownPos;
    float lastSeenTime, nextSense, stateTimer, wanderWaitUntil, crawlSince;
    Vector3 homePos, moveGoal;
    bool hasMoveGoal;
    State calmState;

    // attack bookkeeping
    bool attackPending, attackInProgress, attackLanded, wasAttackTag, cameRunning;
    float attackRequestedAt;

    // feeding
    InfectedBehavior feedCorpse;
    int feedSlot = -1;
    float offscreenTimer;
    bool frozen;
    InfectedBehavior[] slotOwners;
    readonly List<InfectedBehavior> feeders = new();

    int foodCheckOffset;

    // interaction
    InteractionType currentInteraction;
    bool interactWhileAlerted, pendingDistract;
    Vector3 pendingDistractPos;
    float nextDoorCheck, nextDoorHit;
    Transform bangDoor;
    static readonly Dictionary<Transform, float> s_DoorHealth = new();
    float eventWindowUntil;
    readonly HashSet<Transform> hitThisSwing = new();
    static readonly Collider[] s_HitBuf = new Collider[16];
    // paired
    static readonly HashSet<Transform> s_PairedVictims = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_All.Clear(); s_DoorHealth.Clear(); s_PairedVictims.Clear(); s_InfectedController = null; }   // domain reload is off (events are NOT cleared: InfectedGroup re-hooks them)
    bool pairedActive, pairedSawTag, pairedReleased;
    PairedVariant pairedVariant;
    Transform pairedVictim;
    Vector3 pairedVictimStartPos; Quaternion pairedVictimStartRot;
    float pairedStart, pairedLoopStart, pairedDamageTick;
    int pairedLastHash, pairedOutcome;
    float interactUntil;
    bool interactSawTag;

    // corpse
    float corpseAge;
    bool turningInProgress;
    readonly Dictionary<Transform, int> originalLayers = new();

    static readonly int P_X = Animator.StringToHash("XMovement"), P_Y = Animator.StringToHash("YMovement"),
        P_Speed = Animator.StringToHash("Speed"), P_Alerted = Animator.StringToHash("Alerted"),
        P_Attack = Animator.StringToHash("Attack"), P_ActionType = Animator.StringToHash("ActionType"),
        P_InAttackRange = Animator.StringToHash("InAttackRange"), P_Special = Animator.StringToHash("SpecialAttack"),
        P_Feeding = Animator.StringToHash("Feeding"), P_State = Animator.StringToHash("State"),
        P_Hit = Animator.StringToHash("Hit"), P_Stagger = Animator.StringToHash("Stagger"),
        P_Knockdown = Animator.StringToHash("Knockdown"), P_Tripped = Animator.StringToHash("Tripped"),
        P_ImpactDir = Animator.StringToHash("ImpactDirection"), P_ImpactStr = Animator.StringToHash("ImpactStrength"),
        P_HitDir = Animator.StringToHash("HitDirection"), P_Type = Animator.StringToHash("Type"),
        P_InFeedRange = Animator.StringToHash("inFeedingRange"), P_CanWalk = Animator.StringToHash("CanWalk"),
        P_Dead = Animator.StringToHash("Dead"), P_HasTurned = Animator.StringToHash("HasTurned"),
        P_Paired = Animator.StringToHash("Grabbing"), P_GrabSpeed = Animator.StringToHash("GrabSpeed"), P_PairedOutcome = Animator.StringToHash("PairedOutcome"),
        P_HeadShot = Animator.StringToHash("HeadShot"), P_HeadShotDead = Animator.StringToHash("HeadShotDead"), P_HeadShotBehind = Animator.StringToHash("HeadShotFromBehind");   // (Claude 2026-11-19) trigger for the "Head Shot" state
    static readonly int H_ActionEmpty = Animator.StringToHash("Action Layer.New State");
    static readonly int H_ActionEmptyShort = Animator.StringToHash("New State");
    static readonly int T_Attack = Animator.StringToHash("Attack"), T_Feed = Animator.StringToHash("Feed"),
        T_Impact = Animator.StringToHash("Impact"), T_Turn = Animator.StringToHash("Turn"),
        T_Interact = Animator.StringToHash("Interact"), T_Dead = Animator.StringToHash("Dead"),
        T_Paired = Animator.StringToHash("Paired");

    // ================================================================== lifecycle
    void Awake()
    {
        CacheComponents();
        foodCheckOffset = UnityEngine.Random.Range(0, 15);
        if (AutoWireLayers) WireLayers();
        if (!IsCorpse) GenerateStats();
        mods = InfectedEnums.InfectedTraitMods.Gather(null, Traits);
        FindHitboxes();
        Speed *= mods.Speed;
        homePos = transform.position;
        ApplyTypeRule();
    }

    void OnEnable()
    {
        if (!s_All.Contains(this)) s_All.Add(this);
        ParadiZe.Animals.Noise.HookGuns();
        ParadiZe.Animals.Noise.Heard -= OnNoise; ParadiZe.Animals.Noise.Heard += OnNoise;   // (Claude 2026-11-30, Sean) whistle, barks, guns...
    }
    void OnDisable() { s_All.Remove(this); ReleaseFeedSlot(); FinishPaired(); ParadiZe.Animals.Noise.Heard -= OnNoise; }
    void OnDestroy() { s_All.Remove(this); ReleaseFeedSlot(); FinishPaired(); ParadiZe.Animals.Noise.Heard -= OnNoise; }

    /// <summary> Shared noise system (ParadiZe.Animals.Noise): the noise's radius is how far it carries, Hearing traits scale it. </summary>
    void OnNoise(ParadiZe.Animals.NoiseEvent e)
    {
        if (e.Kind == ParadiZe.Animals.NoiseKind.Ambient || HearingRange <= 0f) return;
        HearNoise(e.Position, e.Radius / HearingRange, e.Source);
    }

    void Reset() { Definition = InfectedEnums.InfectedDefintions.Walker; FindHitboxes(); }

    /// <summary> Fills Hitboxes from children named in Hitbox Names (keeps any you assigned by hand). </summary>
    public void FindHitboxes()
    {
        Hitboxes ??= new List<SphereCollider>();
        Hitboxes.RemoveAll(h => h == null);
        foreach (var sc in GetComponentsInChildren<SphereCollider>(true))
            if (Array.IndexOf(HitboxNames, sc.gameObject.name) >= 0 && !Hitboxes.Contains(sc)) Hitboxes.Add(sc);
    }

    void OnValidate()
    {
        if (AutoWireLayers) WireLayers();
        TypeCount = Mathf.Max(1, TypeCount);
    }

    void Start()
    {
        // (Claude 2026-11-19) infected without a Momentum component (prefabs Character Setup hasn't touched yet, e.g.
        // Infected Nurse (test)) were invisible to everyone's Momentum meter: add one at runtime. Not on survivor corpses.
        if (!IsCorpse && GetComponent<ParadiZe.Combat.Advantage.Momentum>() == null) gameObject.AddComponent<ParadiZe.Combat.Advantage.Momentum>();
        if (IsCorpse) return;
        // (Claude 2026-11-19) same for packs / hordes until Character Setup has added Infected Group Member
        if (GetComponent<ParadiZe.Infected.Horde.InfectedGroupMember>() == null) gameObject.AddComponent<ParadiZe.Infected.Horde.InfectedGroupMember>();
        spawnedAsInfected = true;
        if (anim != null && anim.runtimeAnimatorController != null) { s_InfectedController = anim.runtimeAnimatorController; anim.applyRootMotion = true; }
        calmState = RandomStartState ? (State)UnityEngine.Random.Range(0, 3) : StartState;   // Dormant / Idle / Wandering
        if (calmState > State.Wandering) calmState = State.Idle;
        SetType();
        ApplyTypeRule();
        if (calmState == State.Wandering && (!AllowWalk || TypeRule.stationary)) calmState = State.Idle;   // never-walkers stand idle when calm
        SetState(calmState);
        SetB(P_CanWalk, CanWalk);
        SetB(P_Alerted, false);
        if (actionLayer >= 0) anim.SetLayerWeight(actionLayer, 1f);
        StartRuleStance();
    }

    /// <summary> Crawl-only types start in the crawl, Fakers / Echoes start in disguise. </summary>
    void StartRuleStance()
    {
        var r = TypeRule;
        if (r.conceal != InfectedConceal.None) { EnterConceal(); return; }
        if (r.crawlOnly)
        {
            if (anim != null && anim.HasState(0, Animator.StringToHash("Crawling"))) anim.CrossFadeInFixedTime("Crawling", 0.1f, 0);
            else SetT(P_Tripped);
            SetState(State.Crawling);
        }
    }

    void CacheComponents()
    {
        anim = GetComponent<Animator>();
        if (anim == null) anim = GetComponentInChildren<Animator>();   // note: root motion needs the Animator on this object
        agent = GetComponent<NavMeshAgent>();
        body = GetComponent<Rigidbody>();
        cc = GetComponent<CharacterController>();
        renderers = GetComponentsInChildren<Renderer>();
        animParams.Clear();
        actionLayer = -1;
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            foreach (var p in anim.parameters) animParams.Add(p.nameHash);
            actionLayer = anim.GetLayerIndex("Action Layer");
        }
        if (agent != null) { agent.updatePosition = false; agent.updateRotation = false; }
    }

    void WireLayers()
    {
        int bodyPart = LayerMask.NameToLayer("BodyPart");
        TargetLayers = Mask("Neutral", "Ally", "Hostile", "Player", "SquadMember", "Animal");
        CorpseLayers = Mask("Corpse");
        GroundLayers = Mask("Ground", "Road");
        // everything blocks sight except the target layers, Transparent (and Ignore Raycast)
        LineOfSightBlockers = ~(TargetLayers.value | Mask("Transparent", "Ignore Raycast").value | ParadiZe.AI.Vision.LineOfSight.CharacterLayers());   // 2026-11-21: characters (other infected too) never block sight
        int hb = TargetLayers.value; if (bodyPart >= 0) hb |= 1 << bodyPart;
        HitboxTargetLayers = hb;
    }

    static LayerMask Mask(params string[] names)
    {
        int m = 0;
        foreach (var n in names) { int l = LayerMask.NameToLayer(n); if (l >= 0) m |= 1 << l; }
        return m;
    }

    [ContextMenu("Generate Stats")]
    public void GenerateStats()
    {
        Type = UnityEngine.Random.Range(1, TypeCount + 1);       // 1-5
        Speed = UnityEngine.Random.Range(MinSpeed, MaxSpeed);
        Health = UnityEngine.Random.Range(MinHealth, MaxHealth);
        StartingHealth = Health;
    }

    /// <summary> Sends the rolled Type to the Animator float 'Type' as an exact whole number. </summary>
    public void SetType() => SetF(P_Type, Type);

    // ================================================================== update
    void Update()
    {
        if (anim == null) return;
        float dt = Time.deltaTime;

        if (IsCorpse) { CorpseUpdate(dt); return; }
        if (IsDead) return;
        if (turningInProgress) { if (!InTag(0, T_Turn) && Time.time - stateTimer > 0.5f) FinishTurning(); return; }

        ApplyAnimSpeed();   // (Claude 2026-11-19) type rules: half-speed walk, 2x grabs, lunges
        if (pairedActive) { PairedUpdate(dt); return; }
        if (CurrentState == State.Feeding) { FeedUpdate(dt); return; }
        if (concealed) { ConcealUpdate(dt); return; }   // Faker / Echo in disguise

        if (Time.time >= nextSense) { nextSense = Time.time + SenseInterval; Sense(); SyncAnimatorParams(); }

        TrackAttack();
        switch (CurrentState)
        {
            case State.Dormant: Idle(dt); break;
            case State.Idle: Idle(dt); TryFindFood(); break;
            case State.Wandering: Wander(dt); TryFindFood(); break;
            case State.Searching:
            case State.Distracted:
                Search(dt);
                // (Claude 2026-11-27, Sean) searching / distracted infected that spot a corpse go eat it right away
                if (!searchAfterDoor && (CurrentState == State.Searching || CurrentState == State.Distracted) && (Time.frameCount + foodCheckOffset) % 15 == 0) TryBreakOffToFeed(FeedSearchRadius);
                break;
            case State.Chase:
            case State.Running:
            case State.Attack:
            case State.SpecialAttack: Combat(dt); break;
            case State.Crawling: Crawl(dt); break;
            case State.Interacting:
            case State.Fence: InteractUpdate(); break;
            default: Idle(dt); break;
        }
    }

    // ================================================================== senses / targeting
    void Sense()
    {
        if (CurrentState == State.Feeding && InFeedingRange) return;      // feeding ignores everything but damage
        Transform best = null; float bestD = float.MaxValue;
        float sight = SightRange * mods.Sight * (CurrentState == State.Dormant ? 0f : 1f);
        float view = mods.ViewCap > 0f ? Mathf.Min(ViewAngle, mods.ViewCap) : ViewAngle;
        float radius = Mathf.Max(sight, CloseSenseRadius);
        int n = Physics.OverlapSphereNonAlloc(transform.position, radius, s_Overlap, TargetLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var root = TargetRoot(s_Overlap[i]);
            if (root == null || root == transform) continue;
            var other = root.GetComponent<InfectedBehavior>();
            if (other != null && !other.IsCorpse) continue;                      // infected never target infected
            float d = Vector3.Distance(transform.position, root.position);
            float cost = d * ParadiZe.Combat.Advantage.MomentumAI.TargetCostScale(transform, root, target);   // exposed targets count closer (Momentum Balance, Stage 4)
            if (cost >= bestD) continue;
            bool close = d <= CloseSenseRadius;
            if (!close)
            {
                if (mods.Blind || d > sight) continue;
                Vector3 to = root.position - transform.position; to.y = 0f;
                if (Vector3.Angle(transform.forward, to) > view * 0.5f) continue;
                if (!HasLineOfSight(root)) continue;
            }
            else if (CloseSenseNeedsSight && !HasLineOfSight(root)) continue;
            if (other == null && ParadiZe.AI.Vision.VisionCone.IsDead(root)) continue; // dead Malbers character / Corpse layer
            best = root; bestD = cost;
        }

        if (best != null)
        {
            target = best; lastSeenTime = Time.time; lastKnownPos = best.position;
            if (!Alerted) BecomeAlerted();
        }
        else if (target != null && SeesNow(target)) { lastSeenTime = Time.time; lastKnownPos = target.position; }
    }

    bool SeesNow(Transform t)
    {
        float d = Vector3.Distance(transform.position, t.position);
        if (d <= CloseSenseRadius) return !CloseSenseNeedsSight || HasLineOfSight(t);
        if (mods.Blind || d > SightRange * mods.Sight) return false;
        return HasLineOfSight(t);
    }

    Transform TargetRoot(Collider c)
    {
        if (c == null) return null;
        var rb = c.attachedRigidbody;
        Transform t = rb != null ? rb.transform : c.transform;
        var a = t.GetComponentInParent<Animator>();
        return a != null ? a.transform : ParadiZe.CharacterRoot.Of(t);   // 2026-11-21: skip empty group parents
    }

    /// <summary> Two rays like the survivors: eye -> target chest and eye -> target ankle. </summary>
    public bool HasLineOfSight(Transform t)
    {
        if (t == null) return false;
        if (UseBodyPointSight)
        {
            // chest + ankle from the target's bones (crouch / crawl lowers them), eye from this infected's head bone
            var bp = ParadiZe.AI.Vision.LineOfSight.GetBodyPoints(t);
            Vector3 from = ParadiZe.AI.Vision.LineOfSight.FindHead(transform) != null
                ? ParadiZe.AI.Vision.LineOfSight.GetEyePosition(transform, EyeOffset.y)
                : transform.TransformPoint(EyeOffset);
            return Ray(from, bp.Chest, t) || Ray(from, bp.Ankle, t);
        }
        Vector3 eye = transform.TransformPoint(EyeOffset);
        Vector3 chest = t.position + Vector3.up * 1.2f, ankle = t.position + Vector3.up * 0.15f;
        return Ray(eye, chest, t) || Ray(eye, ankle, t);
    }

    bool Ray(Vector3 from, Vector3 to, Transform t)
    {
        Vector3 dir = to - from; float len = dir.magnitude;
        if (len < 0.01f) return true;
        int n = Physics.RaycastNonAlloc(from, dir / len, s_Hits, len, LineOfSightBlockers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = s_Hits[i].transform;
            if (h.IsChildOf(transform) || h.IsChildOf(t)) continue;   // own / target's own colliders don't block
            return false;
        }
        return true;
    }

    void BecomeAlerted(bool allowScream = true)
    {
        if (CurrentState == State.Feeding) StopFeeding(false);
        Alerted = true; SetB(P_Alerted, true);
        if (CurrentState == State.Interacting || CurrentState == State.Fence) { pendingDistract = false; StopInteraction(); }
        if (CurrentState != State.Crawling) SetState(IsRunner ? State.Running : State.Chase);
        if (allowScream && CurrentState != State.Crawling && Screams && UnityEngine.Random.value < ScreamOnSpotChance) Scream();
    }

    /// <summary> True if its Definition screams, it has the Screamer trait, or Can Scream is ticked. </summary>
    public bool Screams => CanScream || mods.Screamer || (ScreamingDefinitions != null && Array.IndexOf(ScreamingDefinitions, Definition) >= 0);

    /// <summary> Event hook: make it scream now (any definition) and call nearby infected. </summary>
    public void TriggerScream() { if (!IsDead && !IsCorpse) Scream(); }

    /// <summary> Scream (Interaction 5) and bring nearby infected to check the spot. </summary>
    public void Scream()
    {
        Vector3 at = target != null ? target.position : transform.position + transform.forward;
        Interact(InteractionType.Scream, at, 0f, true);
        float r = mods.Screamer && mods.ScreamRadius > 0f ? mods.ScreamRadius : ScreamAlertRadius;
        foreach (var o in s_All)
            if (o != null && o != this && !o.IsCorpse && !o.IsDead && !o.Alerted && Vector3.Distance(o.transform.position, transform.position) <= r)
                o.Distract(at);
        Screamed?.Invoke(this, r);   // (Claude 2026-11-19) groups form around a scream
    }

    void CalmDown()
    {
        Alerted = false; target = null; InAttackRange = false;
        SetB(P_Alerted, false); SetB(P_InAttackRange, false);
        ClearAttackTriggers();
        hasMoveGoal = false;
        if (CurrentState != State.Crawling) SetState(calmState);
    }

    bool IsRunner => AllowRun && (!AllowWalk || Speed * (1f + FeedBonus) >= RunSpeedThreshold);   // (Claude 2026-11-19) type rules

    /// <summary> A noise at pos. Allies of the infected are other infected - their noises are ignored. </summary>
    public void HearNoise(Vector3 pos, float loudness = 1f, GameObject source = null)
    {
        if (IsDead || IsCorpse || mods.Deaf || CurrentState == State.Feeding) return;
        if (source != null && source.GetComponentInParent<InfectedBehavior>() != null) return;
        if (Vector3.Distance(pos, transform.position) > HearingRange * mods.Hearing * Mathf.Max(0.1f, loudness)) return;
        if (Alerted && target != null) return;
        bool calm = CurrentState == State.Idle || CurrentState == State.Wandering || CurrentState == State.Dormant;
        if (calm && UnityEngine.Random.value < ReactToSoundChance)
        {
            pendingDistract = true; pendingDistractPos = pos;     // play React To Sound (3), then go and check
            Interact(InteractionType.ReactToSound, pos, 0f);
            return;
        }
        Distract(pos);
    }

    /// <summary> Something drew its attention: go check the spot, then give up. </summary>
    public void Distract(Vector3 pos)
    {
        if (IsDead || IsCorpse || CurrentState == State.Feeding || concealed) return;
        lastKnownPos = pos; target = null; searchArrived = false;
        if (CurrentState != State.Crawling) SetState(State.Distracted);
    }

    // ================================================================== calm behaviour
    void Idle(float dt) { Drive(Vector3.zero, 0f, dt, false); }

    void Wander(float dt)
    {
        // (Claude 2026-11-19) following a group leader: wander around the follow point, re-aim when the leader moved on
        if (HasFollowPoint && hasMoveGoal && FlatDistance(moveGoal, FollowPoint) > FollowSpread * 2f) hasMoveGoal = false;
        if (!hasMoveGoal)
        {
            Drive(Vector3.zero, 0f, dt, false);
            bool farBehind = HasFollowPoint && FlatDistance(transform.position, FollowPoint) > FollowSpread * 1.5f;
            if (Time.time < wanderWaitUntil && !farBehind) return;
            Vector2 r = HasFollowPoint ? UnityEngine.Random.insideUnitCircle * FollowSpread
                : UnityEngine.Random.insideUnitCircle * WanderRadius * (mods.Is(InfectedEnums.InfectedTraitType.Wanderlust) ? 4f : 1f);
            moveGoal = (HasFollowPoint ? FollowPoint : homePos) + new Vector3(r.x, 0f, r.y);
            if (agent != null && agent.isOnNavMesh && NavMesh.SamplePosition(moveGoal, out var hit, 3f, NavMesh.AllAreas)) moveGoal = hit.position;
            hasMoveGoal = true;
        }
        if (MoveTowards(moveGoal, WalkParam, dt, StopDistance + 0.4f))
        {
            hasMoveGoal = false;
            wanderWaitUntil = Time.time + UnityEngine.Random.Range(WanderWait.x, WanderWait.y);
        }
    }

    void Search(float dt)
    {
        if (Alerted && target != null && Time.time - lastSeenTime < LoseSightTime) { SetState(IsRunner ? State.Running : State.Chase); return; }
        float giveUp = SearchTime * (mods.Is(InfectedEnums.InfectedTraitType.LongMemory) ? 2f : 1f);
        if (!searchArrived)
        {
            if (MoveTowards(lastKnownPos, WalkParam, dt, StopDistance + 0.5f)) { searchArrived = true; searchArrivedAt = Time.time; }
            return;
        }
        // at the last known spot: look around, then give up and go back to Wandering / Idle / Dormant
        Drive(Vector3.zero, 0f, dt, true);
        transform.Rotate(0f, Mathf.Sin(Time.time * 0.8f) * 40f * dt, 0f);
        if (Time.time - searchArrivedAt > giveUp) CalmDown();
    }

    bool searchArrived;
    float searchArrivedAt;

    // ================================================================== combat loop
    void Combat(float dt)
    {
        float memory = LoseSightTime * (mods.Is(InfectedEnums.InfectedTraitType.LongMemory) ? 3f : 1f);
        // (Claude 2026-11-18) also let go once the target leaves the target layers (e.g. an Essential knocked unconscious)
        if (target == null || !target.gameObject.activeInHierarchy || IsCorpseTarget(target) || (TargetLayers.value & (1 << target.gameObject.layer)) == 0)
        {
            if (attackInProgress) return;
            // (Claude 2026-11-27, Sean) a target that went down is not searched for: an Essential (knocked out) is dropped and the
            // infected walks off / takes the next target; a real corpse is eaten (Feeding)
            var lost = target; target = null;
            if (lost != null && TargetWentDown(lost))
            {
                if (!IsEssential(lost) && TryBreakOffToFeed(FeedSearchRadius)) return;
                CalmDown(); return;
            }
            StartSearch(); return;
        }
        if (Time.time - lastSeenTime > memory && !attackInProgress) { StartSearch(); return; }

        // (Claude 2026-11-30, Sean) live position only while actually seen (a sense tick or two); once out of sight it heads
        // for where it last saw you instead of homing through the wall for the whole memory window
        Vector3 tp = Time.time - lastSeenTime > SenseInterval * 2.5f ? lastKnownPos : target.position;
        float d = FlatDistance(transform.position, tp);
        InAttackRange = d <= AttackRange;
        SetB(P_InAttackRange, InAttackRange);

        if (attackInProgress || attackPending) { Face(tp, AttackTurnSpeed, dt); Drive(Vector3.zero, 0f, dt, true); return; }

        if (InAttackRange)   // step 3
        {
            Face(tp, AttackTurnSpeed, dt); Drive(Vector3.zero, 0f, dt, true);
            if (Time.time < lungeUntil) { lungeUntil = 0f; if (TryStartPaired(false)) return; }   // (Claude 2026-11-19) Echo lunge ends in a grab
            if (Time.time < nextAttackAt) return;   // (2026-11-21) pause between attacks
            StartAttack(); return;
        }

        // step 2 - move toward target
        bool run = IsRunner;
        cameRunning = run;
        if (CurrentState != State.Chase && CurrentState != State.Running) SetState(run ? State.Running : State.Chase);
        // (Claude 2026-11-21) horde encircle / flank: head for the group's slot round the target first
        if (HasApproachPoint)
        {
            float toSlot = FlatDistance(transform.position, ApproachPoint);
            if (toSlot > 0.6f) { MoveTowards(ApproachPoint, run ? RunParam : WalkParam, dt, 0f); return; }
            if (ApproachHold) { Face(tp, TurnSpeed, dt); Drive(Vector3.zero, 0f, dt, true); return; }
        }
        MoveTowards(tp, run ? RunParam : WalkParam, dt, 0f);
    }

    /// <summary> (Claude 2026-11-27) Dead, a corpse, or an Essential knocked unconscious. </summary>
    static bool TargetWentDown(Transform t)
    {
        if (IsCorpseTarget(t)) return true;
        var cod = t.GetComponentInParent<ParadiZe.Combat.CorpseOnDeath>();
        if (cod != null && (cod.IsCorpse || cod.IsUnconscious)) return true;
        var md = t.GetComponentInParent<MalbersAnimations.Stats>();
        var hp = md != null ? md.Stat_Get("Health") : null;
        return hp != null && hp.Value <= hp.MinValue;
    }

    static bool IsEssential(Transform t)
    {
        var cod = t.GetComponentInParent<ParadiZe.Combat.CorpseOnDeath>();
        return cod != null && cod.essential;
    }

    static bool IsCorpseTarget(Transform t)
    {
        var ib = t.GetComponent<InfectedBehavior>();
        return ib != null && (ib.IsCorpse || ib.IsDead);
    }

    void StartSearch()
    {
        InAttackRange = false; SetB(P_InAttackRange, false); ClearAttackTriggers();
        searchArrived = false;
        if (CurrentState != State.Crawling) SetState(State.Searching);
    }

    /// <summary> 0 normal, 1 special, 2 paired - from the in-range percentages. </summary>
    int RollAttackKind()
    {
        float n = Mathf.Max(0f, NormalAttackPercent), sp = Mathf.Max(0f, SpecialAttackPercent), pa = Mathf.Max(0f, PairedAttackPercent);
        float r = UnityEngine.Random.value * (n + sp + pa);
        if (n + sp + pa <= 0f || r < n) return 0;
        return r < n + sp ? 1 : 2;
    }

    void StartAttack()
    {
        bool running = cameRunning && CurrentState == State.Running && UnityEngine.Random.value < RunningAttackChance;
        int kind = running ? 0 : RollAttackKind();
        if (kind == 2 && TryStartPaired(false)) { cameRunning = false; return; }   // no valid victim -> normal attack
        attackPending = true; attackLanded = false; attackRequestedAt = Time.time; hitThisSwing.Clear();
        if (running)
        {
            SetI(P_ActionType, UnityEngine.Random.Range(1, RunningAttackVariants + 1));
            SetState(State.Running);
            SetT(P_Attack);
        }
        else if (kind == 1)
        {
            SetI(P_ActionType, UnityEngine.Random.Range(1, SpecialAttackVariants + 1));
            SetState(State.SpecialAttack);
            SetT(P_Special);
        }
        else
        {
            SetI(P_ActionType, UnityEngine.Random.Range(1, AttackVariants + 1));   // step 3: 1-6
            SetState(State.Attack);
            SetT(P_Attack);
        }
        cameRunning = false;
    }

    /// <summary> Watches the Action layer (or base layer for crawlers) for the attack starting and ending. </summary>
    void TrackAttack()
    {
        int layer = CurrentState == State.Crawling ? 0 : actionLayer;
        if (layer < 0) { attackPending = attackInProgress = false; return; }
        bool inAttack = InTag(layer, T_Attack);
        if (inAttack)
        {
            attackPending = false; attackInProgress = true;
            var info = anim.GetCurrentAnimatorStateInfo(layer);
            if (HasHitboxes)
            {
                float t = info.normalizedTime % 1f;
                if (Time.time < eventWindowUntil || (!anim.IsInTransition(layer) && t >= HitWindowStart && t <= HitWindowEnd)) SweepHitboxes();
            }
            else if (!attackLanded && !anim.IsInTransition(layer) && info.normalizedTime >= FallbackHitTime) AttackHit();
        }
        else if (wasAttackTag) OnAttackFinished();
        else if (attackPending && Time.time - attackRequestedAt > AttackStartTimeout) { attackPending = false; ClearAttackTriggers(); }
        wasAttackTag = inAttack;
    }

    void OnAttackFinished()   // step 4
    {
        attackInProgress = false; attackPending = false; nextAttackAt = Time.time + UnityEngine.Random.Range(AttackCooldown.x, Mathf.Max(AttackCooldown.x, AttackCooldown.y));
        if (!Alerted) { CalmDown(); return; }                    // -> step 0
        if (CurrentState == State.Crawling) return;
        // in range -> Combat() attacks again (step 3), otherwise Combat() chases (step 2)
        SetState(IsRunner ? State.Running : State.Chase);
    }

    /// <summary> Animation event (or timed fallback): the hit lands on whatever is in front within reach. </summary>
    public void AttackHit()
    {
        if (HasHitboxes) { eventWindowUntil = Time.time + HitEventWindow; SweepHitboxes(); return; }
        if (attackLanded) return;
        attackLanded = true;
        if (target == null) return;
        if (FlatDistance(transform.position, target.position) > AttackReach) return;
        if (!ParadiZe.CameraSystem.ScreenRange.CanBeTargeted(target.position)) return;   // 2026-11-21: no hits off the player's screen
        Vector3 to = target.position - transform.position; to.y = 0f;
        if (Vector3.Angle(transform.forward, to) > 70f) return;
        float dmg = HitDamage(target);
        target.SendMessage("ApplyDamage", dmg, SendMessageOptions.DontRequireReceiver);
        AttackLanded?.Invoke(target.gameObject, dmg, this);
    }

    bool HasHitboxes => Hitboxes != null && Hitboxes.Count > 0;

    /// <summary> Every live hitbox (hands, mouth) hits each target at most once per swing. </summary>
    void SweepHitboxes()
    {
        foreach (var hb in Hitboxes)
        {
            if (hb == null) continue;
            Transform t = hb.transform;
            float scale = Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y), Mathf.Abs(t.lossyScale.z));
            Vector3 c = t.TransformPoint(hb.center);
            int n = Physics.OverlapSphereNonAlloc(c, hb.radius * scale + HitboxPadding, s_HitBuf, HitboxTargetLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var col = s_HitBuf[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;
                if (col.GetComponentInParent<InfectedBehavior>() != null) continue;     // never hurts other infected
                Transform root = TargetRoot(col);
                if (root == null) continue;
                if (!ParadiZe.CameraSystem.ScreenRange.CanBeTargeted(root.position)) continue;   // 2026-11-21: no hits off the player's screen
                if (!hitThisSwing.Add(root)) continue;
                attackLanded = true;
                float dmg = HitDamage(root);
                root.SendMessage("ApplyDamage", dmg, SendMessageOptions.DontRequireReceiver);
                AttackLanded?.Invoke(root.gameObject, dmg, this);
            }
        }
    }

    void ClearAttackTriggers()
    {
        ResetT(P_Attack); ResetT(P_Special);
        attackPending = false;
    }

    // ================================================================== crawling
    void Crawl(float dt)
    {
        if (Alerted && target != null)
        {
            if (Time.time - lastSeenTime > LoseSightTime * 3f) { Alerted = false; SetB(P_Alerted, false); target = null; }
            else
            {
                float d = FlatDistance(transform.position, target.position);
                InAttackRange = d <= AttackRange * 0.8f; SetB(P_InAttackRange, InAttackRange);
                if (attackInProgress || attackPending) { Face(target.position, TurnSpeed, dt); Drive(Vector3.zero, 0f, dt, true); return; }
                if (InAttackRange)
                {
                    Face(target.position, TurnSpeed, dt); Drive(Vector3.zero, 0f, dt, true);
                    int kind = RollAttackKind();
                    if (kind == 2 && TryStartPaired(true)) return;
                    attackPending = true; attackLanded = false; attackRequestedAt = Time.time; hitThisSwing.Clear();
                    SetI(P_ActionType, UnityEngine.Random.Range(1, AttackVariants + 1));
                    if (UnityEngine.Random.value < CrawlPowerAttackChance) SetT(P_Special); else SetT(P_Attack);
                    return;
                }
                MoveTowards(target.position, Speed >= RunSpeedThreshold ? RunParam : WalkParam, dt, 0f);
                return;
            }
        }
        Drive(Vector3.zero, 0f, dt, false);
        // stand back up (Animator: Crawling -> Crawl_1_to_Stand needs State < 5 and CanWalk)
        if (CanWalk && CrawlRecoverTime > 0f && Time.time - crawlSince > CrawlRecoverTime)
        {
            if (Alerted) { searchArrived = false; SetState(State.Searching); } else SetState(calmState);
        }
    }

    /// <summary> Trip it (falls into a crawl). </summary>
    public void Trip(Vector3 sourcePos)
    {
        if (IsDead || IsCorpse) return;
        StopFeeding(false);
        SetImpactParams(sourcePos, 1f);
        CutActionLayer();
        SetT(P_Tripped);
        SetState(State.Crawling);
    }

    // ================================================================== impacts / damage
    /// <summary> Damage from sourcePos. strength 1.x weak, 2.x moderate, 3.x strong, 4.x critical, 5 = death.
    /// strength 0 = work it out from the damage. </summary>
    /// <param name="playReaction">False skips flinch / knockdown so damage-over-time (fire) can keep the infected chasing.</param>
    public void TakeDamage(float amount, Vector3 sourcePos, float strength = 0f, GameObject attacker = null, bool playReaction = true)
    {
        if (IsCorpse || IsDead) return;
        if (concealed) { var ar = attacker != null ? attacker.GetComponentInParent<Animator>() : null; Reveal(ar != null ? ar.transform : null, false); }   // hit = disguise gone
        amount *= DamageTakenMultiplier * (mods.Is(InfectedEnums.InfectedTraitType.BoneSpurs) ? 0.65f : 1f);
        amount *= ParadiZe.Combat.Advantage.DamageBonus.Multiplier(transform, sourcePos, attacker);   // side / back / status bonus (Momentum Balance)
        Health -= amount;
        if (strength <= 0f)
        {
            float f = StartingHealth > 0f ? amount / StartingHealth : 0.2f;
            strength = f < 0.15f ? 1f : f < 0.3f ? 2f : f < 0.5f ? 3f : 4f;
        }
        if (Health <= 0f) strength = 5f;
        int s = Mathf.Clamp(Mathf.FloorToInt(strength), 1, 5);
        if (s >= 5) { Die(); return; }
        if (!playReaction) return;
        SetImpactParams(sourcePos, s);

        if (pairedActive && s < 5) { BreakPaired(3); return; }    // hurt mid-grab: lets go (pushed off / resisted clip)
        bool wasFeeding = CurrentState == State.Feeding;
        if (wasFeeding) StopFeeding(true);                  // only damage stops feeding

        // react / alert toward attacker
        Transform at = attacker != null ? attacker.transform : null;
        if (at != null && at.GetComponentInParent<InfectedBehavior>() == null)
        {
            var a = at.GetComponentInParent<Animator>();
            target = a != null ? a.transform : at;
            lastSeenTime = Time.time; lastKnownPos = target.position;
            if (!Alerted) BecomeAlerted();
        }
        else if (!Alerted) Distract(sourcePos);

        if (CurrentState == State.Crawling && CrawlersIgnoreFlinch) return;
        var r = s switch { 1 => WeakReaction, 2 => ModerateReaction, 3 => StrongReaction, _ => CriticalReaction };
        if (r == ImpactReaction.None) return;
        LastReaction = r; LastReactionTime = Time.time;
        if (r == ImpactReaction.Knockdown || r == ImpactReaction.Tripped) ParadiZe.Combat.Advantage.DamageBonus.RaiseBigHit(transform, attacker);
        CutActionLayer();
        attackPending = attackInProgress = false; ClearAttackTriggers();
        switch (r)
        {
            case ImpactReaction.Hit: SetT(P_Hit); break;
            case ImpactReaction.Stagger: SetT(P_Stagger); break;
            case ImpactReaction.Knockdown: SetT(P_Knockdown); break;
            case ImpactReaction.Tripped: SetT(P_Tripped); SetState(State.Crawling); break;
        }
    }

    /// <summary> (Claude 2026-11-19, Sean) True after the killing hit was a gun headshot. </summary>
    [NonSerialized] public bool DiedFromHeadShot;

    /// <summary> (Claude 2026-11-19) Gun bullet in the head: instant kill, fires the Animator "HeadShot" trigger
    /// (state "Head Shot" in InfectedController). RagdollDeathSwitch waits Head Shot Ragdoll Delay so the clip shows. </summary>
    /// (2026-11-19 Sean) Plays "Head Shot Front" / "Head Shot Back" (InfectedController) by fromBehind. Basic infected (stage 1,
    /// Momentum.infectedStage; no Momentum = basic) always die; stage 2+ take baseDamage x HeadShotDamageMultiplier and only die if
    /// that empties Health (otherwise the clip plays as a knockdown and goes on to the get-up).
    [Tooltip("(Claude 2026-11-19) Gun headshot damage on stage 2+ infected (x the hit's base damage). Stage 1 = instant kill.")]
    public float HeadShotDamageMultiplier = 3f;

    public void HeadShot(Vector3 sourcePos, GameObject attacker = null, float baseDamage = 0f, bool fromBehind = false)
    {
        if (IsCorpse || IsDead) return;
        var mom = GetComponent<ParadiZe.Combat.Advantage.Momentum>();
        bool basic = mom == null || mom.infectedStage <= 1;
        bool lethal = basic;
        if (!basic)
        {
            float amount = baseDamage * HeadShotDamageMultiplier * DamageTakenMultiplier;
            amount *= ParadiZe.Combat.Advantage.DamageBonus.Multiplier(transform, sourcePos, attacker);
            Health -= amount;
            lethal = Health <= 0f;
        }
        CutActionLayer();
        attackPending = attackInProgress = false; ClearAttackTriggers();
        if (pairedActive) { BreakPaired(3); }
        SetImpactParams(sourcePos, 5f);
        SetB(P_HeadShotBehind, fromBehind);
        if (StartingHealth > 0f) ParadiZe.Combat.Advantage.DamageBonus.RaiseBigHit(transform, attacker);
        if (lethal)
        {
            DiedFromHeadShot = true;
            SetB(P_HeadShotDead, true);   // blocks Any State -> Dead so the Head Shot clip keeps playing
            SetT(P_HeadShot);
            Die();
            return;
        }
        SetT(P_HeadShot);                 // non-lethal: the clip is a knockdown, then the get-up state
        LastReaction = ImpactReaction.Knockdown; LastReactionTime = Time.time;
        if (CurrentState == State.Feeding) StopFeeding(true);
        Transform at = attacker != null ? attacker.transform : null;
        if (at != null && at.GetComponentInParent<InfectedBehavior>() == null)
        {
            var a = at.GetComponentInParent<Animator>();
            target = a != null ? a.transform : at;
            lastSeenTime = Time.time; lastKnownPos = target.position;
            if (!Alerted) BecomeAlerted();
        }
    }

    /// <summary> SendMessage-friendly overload. </summary>
    public void ApplyDamage(float amount) => TakeDamage(amount, transform.position + transform.forward, 0f, null);

    void SetImpactParams(Vector3 sourcePos, float strength)
    {
        Vector3 to = sourcePos - transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.0001f) to = transform.forward;
        // world map direction, top-down: 1.x north/up, 2.x upper right ... 5.x down ... 8.x upper left
        float ang = Mathf.Repeat(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + 22.5f, 360f);
        int sector = Mathf.FloorToInt(ang / 45f);
        LastImpactDirection = sector + 1 + Mathf.Min(0.9f, (ang - sector * 45f) / 45f * 0.9f);
        // relative to facing: 1 front, 2 right, 3 back, 4 left
        float rel = Vector3.SignedAngle(transform.forward, to, Vector3.up);
        LastHitDirection = Mathf.Abs(rel) <= 45f ? 1 : Mathf.Abs(rel) >= 135f ? 3 : rel > 0f ? 2 : 4;
        LastImpactStrength = strength;
        SetF(P_ImpactDir, LastImpactDirection);
        SetF(P_HitDir, LastHitDirection);
        SetF(P_ImpactStr, Mathf.Floor(strength));
    }

    void CutActionLayer()
    {
        // (Claude 2026-11-19) HasState may not match the full "Action Layer.New State" path hash, which left the attack playing over
        // the hit reaction. Try the full path, then the short state name.
        if (actionLayer < 0) return;
        if (anim.HasState(actionLayer, H_ActionEmpty)) anim.CrossFadeInFixedTime(H_ActionEmpty, 0.1f, actionLayer);
        else if (anim.HasState(actionLayer, H_ActionEmptyShort)) anim.CrossFadeInFixedTime(H_ActionEmptyShort, 0.1f, actionLayer);
    }

    [ContextMenu("Debug/Kill")]
    void DebugKill() => TakeDamage(9999f, transform.position + transform.forward, 5f);

    // ================================================================== death -> corpse
    void Die()
    {
        IsDead = true; Health = 0f;
        if (pairedActive) { pairedOutcome = 3; FinishPaired(); }
        Alerted = false; target = null;
        ReleaseFeedSlot();
        CutActionLayer();
        SetB(P_Alerted, false); SetB(P_Feeding, false); SetB(P_InAttackRange, false);
        SetF(P_ImpactStr, 5f);
        SetB(P_Dead, true);
        SetState(State.Dead);
        if (agent != null) agent.enabled = false;
        BecomeCorpse(false);          // a dead infected never turns again, but it can be eaten
        OnDied?.Invoke();
    }

    /// <summary> Call from any death code (survivors, animals...). Switches the body to the Corpse layer
    /// and lets infected feed on it; canTurn starts the 15-60 s turning timer. </summary>
    public static InfectedBehavior MakeCorpse(GameObject go, bool canTurn)
    {
        if (go == null) return null;
        var ib = go.GetComponent<InfectedBehavior>();
        if (ib == null)
        {
            ib = go.AddComponent<InfectedBehavior>();   // body of a survivor / animal: corpse mode only
            ib.BecomeCorpse(canTurn);
            return ib;
        }
        if (ib.IsCorpse) return ib;
        if (ib.spawnedAsInfected && !ib.IsDead) ib.Die();             // a live infected: kill it properly
        else ib.BecomeCorpse(canTurn && !ib.HasTurned && !ib.spawnedAsInfected);
        return ib;
    }

    /// <summary> True for an infected (spawned as one or turned) - such a body never turns again. </summary>
    [NonSerialized] public bool spawnedAsInfected;

    void BecomeCorpse(bool canTurn)
    {
        IsCorpse = true; IsDead = true;
        CanTurn = canTurn;
        TurnTimer = canTurn ? UnityEngine.Random.Range(TurnDelay.x, TurnDelay.y) : -1f;
        Consumed = 0f; corpseAge = 0f;
        slotOwners = new InfectedBehavior[Mathf.Max(1, FeedSlots)];
        int corpse = LayerMask.NameToLayer("Corpse");
        if (corpse >= 0)
        {
            originalLayers.Clear();
            int rootLayer = gameObject.layer;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                originalLayers[t] = t.gameObject.layer;
                // body parts on the same layer as the root follow it; hitbox / special child layers are kept
                if (t == transform || t.gameObject.layer == rootLayer) t.gameObject.layer = corpse;
            }
        }
    }

    void CorpseUpdate(float dt)
    {
        corpseAge += dt;
        feeders.RemoveAll(f => f == null || f.feedCorpse != this);
        if (CanTurn && !HasTurned && TurnTimer >= 0f)
        {
            bool beingEaten = feeders.Exists(f => f.InFeedingRange);
            TurnTimer -= dt * (beingEaten ? FeedTurnAcceleration : 1f);
            if (TurnTimer <= 0f && IsOnScreen()) { StartTurning(); return; }
        }
        if (CorpseLifetime > 0f && feeders.Count == 0 && corpseAge > CorpseLifetime && !(CanTurn && !HasTurned)) Consume();
    }

    /// <summary> Feeding tick from one feeder. </summary>
    void AddConsumed(float amount)
    {
        Consumed += amount;
        if (Consumed >= ConsumeTime) Consume();
    }

    void Consume()
    {
        OnConsumed?.Invoke();
        foreach (var f in feeders.ToArray()) if (f != null) f.StopFeeding(false);
        Destroy(gameObject);
    }

    void StartTurning()
    {
        HasTurned = true; CanTurn = false;
        IsCorpse = false; IsDead = false; turningInProgress = true;
        foreach (var f in feeders.ToArray()) if (f != null) f.StopFeeding(true);
        feeders.Clear();

        // layers back: root (and same-layer parts) -> Infected, special child layers restored
        int inf = LayerMask.NameToLayer("Infected");
        int corpse = LayerMask.NameToLayer("Corpse");
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.gameObject.layer == corpse && inf >= 0) t.gameObject.layer = inf;
            else if (originalLayers.TryGetValue(t, out int l) && t.gameObject.layer != corpse) t.gameObject.layer = l;
        }

        // survivor body -> becomes an infected (Claude 2026-11-19, Runtime Turn): survivor-only parts are switched off
        // (not deleted), the Basic Infected set is copied from the Turn Settings template (Infected Nurse), shared parts
        // (Stats, MDamageable, Momentum, Vision Cone, Target Points, Durability, Hit Feedback) stay, and it joins hordes.
        bool human = !spawnedAsInfected && (anim == null || s_InfectedController == null || anim.runtimeAnimatorController != s_InfectedController);
        if (human)
        {
            bool fromTemplate = ParadiZe.Infected.TurnConversion.Apply(this);
            ApplyTypeRule();
            mods = InfectedEnums.InfectedTraitMods.Gather(null, Traits);
            FindHitboxes();
            if (anim == null) anim = GetComponentInChildren<Animator>();
            var ctrl = InfectedControllerOverride != null ? InfectedControllerOverride : s_InfectedController;
            if (anim != null && ctrl != null && (!fromTemplate || InfectedControllerOverride != null)) anim.runtimeAnimatorController = ctrl;
        }

        // ragdoll off
        foreach (var rb in GetComponentsInChildren<Rigidbody>()) if (rb != body) rb.isKinematic = true;
        if (anim != null) anim.enabled = true;
        CacheComponents();
        if (anim != null) anim.applyRootMotion = true;
        if (agent != null) agent.enabled = true;

        bool onBelly = IsOnBelly();
        string st = PickTurnState(onBelly, out int actionType);
        GenerateStats();
        Speed *= mods.Speed;
        SetType();
        SetI(P_ActionType, actionType);
        SetB(P_Dead, false);
        SetB(P_HasTurned, true);
        SetState(State.Idle);
        stateTimer = Time.time;
        // From the Dead state the HasTurned transitions take it; otherwise (ragdoll / survivor rig) play directly
        if (!InTag(0, T_Dead) && st != null) anim.CrossFadeInFixedTime(st, 0.2f, 0);
        OnTurned?.Invoke();
    }

    string PickTurnState(bool belly, out int actionType)
    {
        var list = new List<string>();
        foreach (var s in belly ? BellyTurnStates : BackTurnStates)
            if (!string.IsNullOrEmpty(s) && anim != null && anim.HasState(0, Animator.StringToHash(s))) list.Add(s);
        if (list.Count == 0) { actionType = belly ? 1 : 3; return null; }
        int i = UnityEngine.Random.Range(0, list.Count);
        actionType = belly ? 1 + Mathf.Min(i, 1) : 3;
        return list[i];
    }

    bool IsOnBelly()
    {
        Transform hips = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (hips == null) return false;
        Vector3 front = hips.TransformDirection(HipsFrontAxis);
        return Vector3.Dot(front, Vector3.up) < 0f;
    }

    void FinishTurning()
    {
        turningInProgress = false;
        spawnedAsInfected = true;
        calmState = State.Idle;
        SetB(P_CanWalk, CanWalk);
        if (actionLayer >= 0) anim.SetLayerWeight(actionLayer, 1f);
        homePos = transform.position;
        SetState(State.Idle);
    }

    // ================================================================== feeding
    void TryFindFood()
    {
        if (!FeedsOnCorpses || Alerted) return;
        if ((Time.frameCount + foodCheckOffset) % 15 != 0) return;
        var best = FindFood(FeedSearchRadius);
        if (best != null) BeginApproachFood(best);
    }

    /// <summary> Nearest corpse with a free feeding slot within radius (Corpse layer bodies included). </summary>
    InfectedBehavior FindFood(float radius)
    {
        // bodies that already know they are corpses
        InfectedBehavior best = null; float bestD = radius;
        foreach (var c in s_All)
        {
            if (c == null || c == this || !c.IsCorpse || c.FreeSlot(transform.position) < 0) continue;
            float d = Vector3.Distance(transform.position, c.transform.position);
            if (d < bestD) { best = c; bestD = d; }
        }
        // anything else lying on the Corpse layer is food too
        if (best == null && CorpseLayers.value != 0)
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position, radius, s_Overlap, CorpseLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var root = TargetRoot(s_Overlap[i]);
                if (root == null || root == transform) continue;
                var cod = root.GetComponent<ParadiZe.Combat.CorpseOnDeath>();
                if (cod != null && (cod.essential || cod.IsUnconscious)) continue;   // (Claude 2026-11-27) knocked out, not food
                var c = root.GetComponent<InfectedBehavior>();
                if (c == null) c = MakeCorpse(root.gameObject, false);
                if (c == null || !c.IsCorpse || c.FreeSlot(transform.position) < 0) continue;
                float d = Vector3.Distance(transform.position, root.position);
                if (d < bestD) { best = c; bestD = d; }
            }
        }
        return best;
    }

    Vector3 CorpseCenter
    {
        get
        {
            Transform hips = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            Vector3 p = hips != null ? hips.position : transform.position;
            p.y = transform.position.y;
            return p;
        }
    }

    Vector3 SlotPos(int i)
    {
        float a = i * Mathf.PI * 2f / slotOwners.Length;
        return CorpseCenter + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * FeedSlotRadius;
    }

    int FreeSlot(Vector3 from)
    {
        if (slotOwners == null) return -1;
        int best = -1; float bestD = float.MaxValue;
        for (int i = 0; i < slotOwners.Length; i++)
        {
            if (slotOwners[i] != null && slotOwners[i].feedCorpse == this) continue;
            float d = (SlotPos(i) - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    void BeginApproachFood(InfectedBehavior corpse)
    {
        int slot = corpse.FreeSlot(transform.position);
        if (slot < 0) return;
        corpse.slotOwners[slot] = this;
        feedCorpse = corpse; feedSlot = slot;
        if (!corpse.feeders.Contains(this)) corpse.feeders.Add(this);
        SetB(P_Feeding, true);
        SetState(State.Feeding);
        InFeedingRange = false; SetB(P_InFeedRange, false);
        offscreenTimer = 0f;
    }

    void FeedUpdate(float dt)
    {
        if (feedCorpse == null || !feedCorpse.IsCorpse) { LeaveFeeding(); return; }
        Vector3 slot = feedCorpse.SlotPos(feedSlot);
        if (InFeedingRange)
        {
            // the body moved / was dragged away: stand up at once and get on with it
            Vector3 off = slot - transform.position; off.y = 0f;
            if (off.magnitude > FeedRangeTolerance + FeedLeaveMargin) { LeaveFeeding(); return; }
        }
        if (!InFeedingRange)
        {
            if (Time.time >= nextSense) { nextSense = Time.time + SenseInterval; Sense(); if (Alerted) return; }
            if (MoveTowards(slot, WalkParam, dt, FeedRangeTolerance))
            {
                InFeedingRange = true; SetB(P_InFeedRange, true);
            }
            return;
        }
        Face(feedCorpse.CorpseCenter, TurnSpeed, dt);   // always face the body
        Drive(Vector3.zero, 0f, dt, true);

        // only feeds on screen; off screen it freezes in its pose for up to 5 minutes
        if (!IsOnScreen())
        {
            offscreenTimer += dt;
            if (!frozen) { frozen = true; anim.speed = 0f; }
            if (offscreenTimer >= OffscreenFeedFreezeMax)
            {
                var c = feedCorpse;
                StopFeeding(false, true);
                if (c != null) c.Consume();
            }
            return;
        }
        if (frozen) { frozen = false; anim.speed = 1f + FeedBonus * FeedSpeedAnimScale; }
        offscreenTimer = 0f;

        if (!InFeedingRange || !InTag(actionLayer, T_Feed)) return;   // Animator only kneels when inFeedingRange && Feeding
        if (Health < StartingHealth) Health = Mathf.Min(StartingHealth, Health + HealthRegenPerSecond * dt);
        else FeedBonus = Mathf.Min(MaxFeedBonus, FeedBonus + FeedBonusPerSecond * dt);
        feedCorpse.AddConsumed(dt);
    }

    /// <summary> Leaves the body. damaged = it was hurt (go straight to reacting). snapIdle = stand up instantly. </summary>
    public void StopFeeding(bool damaged, bool snapIdle = false)
    {
        if (CurrentState != State.Feeding && feedCorpse == null) return;
        ReleaseFeedSlot();
        if (frozen) frozen = false;
        if (anim != null) anim.speed = 1f + FeedBonus * FeedSpeedAnimScale;
        InFeedingRange = false; SetB(P_InFeedRange, false); SetB(P_Feeding, false);
        if (snapIdle) { CutActionLayer(); anim.CrossFadeInFixedTime("Idle/Walk/Run", 0.25f, 0); }
        if (IsDead) return;
        if (damaged) CutActionLayer();
        SetState(calmState == State.Dormant ? State.Idle : calmState);
    }

    /// <summary> Corpse gone / out of feed range: stand up instantly, chase a living target if it still sees one,
    /// otherwise wander, idle or go dormant (After Feed States). </summary>
    void LeaveFeeding()
    {
        StopFeeding(false, true);
        if (IsDead || IsCorpse) return;
        Sense();                                                  // anyone in sight? (alerts and chases on its own)
        if (Alerted || (target != null && !ParadiZe.AI.Vision.VisionCone.IsDead(target) && SeesNow(target)))
        {
            if (!Alerted) BecomeAlerted();
            else if (CurrentState != State.Crawling) SetState(IsRunner ? State.Running : State.Chase);
            return;
        }
        if (AfterFeedStates != null && AfterFeedStates.Length > 0 && CurrentState != State.Crawling)
        {
            var s = AfterFeedStates[UnityEngine.Random.Range(0, AfterFeedStates.Length)];
            calmState = s;
            if (s == State.Wandering || s == State.Idle || s == State.Dormant) SetState(s);
        }
    }

    void ReleaseFeedSlot()
    {
        if (feedCorpse != null)
        {
            if (feedCorpse.slotOwners != null && feedSlot >= 0 && feedSlot < feedCorpse.slotOwners.Length && feedCorpse.slotOwners[feedSlot] == this)
                feedCorpse.slotOwners[feedSlot] = null;
            feedCorpse.feeders.Remove(this);
        }
        feedCorpse = null; feedSlot = -1;
    }

    // ================================================================== interactions
    /// <summary> Interaction sub-state: State 16 + ActionType (see InteractionType). Looping ones last 'duration'
    /// seconds (0 = until alerted); one-shots end with their clip. allowWhileAlerted keeps it going when alerted (scream, door). </summary>
    public void Interact(InteractionType type, Vector3 facePoint, float duration = 6f, bool allowWhileAlerted = false)
    {
        if (IsDead || IsCorpse || CurrentState == State.Feeding || CurrentState == State.Crawling || pairedActive) return;
        moveGoal = facePoint; hasMoveGoal = true;
        currentInteraction = type;
        interactWhileAlerted = allowWhileAlerted;
        bool loops = Array.IndexOf(LoopingInteractions, type) >= 0;
        interactUntil = loops ? (duration > 0f ? Time.time + duration : float.MaxValue) : Time.time + 10f;   // one-shot safety cap
        interactSawTag = false;
        stateTimer = Time.time;
        SetI(P_ActionType, (int)type);
        SetState(State.Interacting);
    }

    /// <summary> Old int overload (1 head bang, 2 arm bang, 3 react to sound, 4 bust door, 5 scream). </summary>
    public void Interact(int actionType, Vector3 facePoint, float duration = 6f) => Interact((InteractionType)actionType, facePoint, duration);

    /// <summary> Grab a fence (State 15). </summary>
    public void GrabFence(Vector3 facePoint, float duration = 6f)
    {
        if (IsDead || IsCorpse || CurrentState == State.Feeding) return;
        moveGoal = facePoint; hasMoveGoal = true;
        currentInteraction = InteractionType.None; interactWhileAlerted = false;
        interactUntil = Time.time + duration; interactSawTag = false; stateTimer = Time.time;
        SetState(State.Fence);
    }

    /// <summary> Bust through a door (Interaction 4). Raises DoorBusted and sends "OnInfectedBust" to the door. </summary>
    public void BustDoor(Transform door)
    {
        if (door == null) return;
        nextDoorCheck = Time.time + DoorBustCooldown;
        Interact(InteractionType.BustThroughDoor, door.position, 0f, true);
        door.SendMessageUpwards("OnInfectedBust", this, SendMessageOptions.DontRequireReceiver);
        DoorBusted?.Invoke(door.gameObject, this);
    }

    /// <summary> Start Arm Bang (Interaction 2) on a door until its health is at or below Door Bust Health, then bust it. </summary>
    public void BangOnDoor(Transform door)
    {
        if (door == null || DoorPassable(door)) return;
        if (GetDoorHealth(door) <= DoorBustHealth) { BustDoor(door); return; }
        bangDoor = door; nextDoorHit = Time.time + DoorHitInterval;
        if (CurrentState == State.Chase || CurrentState == State.Running || CurrentState == State.Searching) searchAfterDoor = true;   // (Claude 2026-11-27)
        Interact(InteractionType.WallArmBang, door.position, 0f, true);
    }

    /// <summary> (Claude 2026-11-27) A working door that is open or already broken: walk through, don't pound it. </summary>
    static bool DoorPassable(Transform door)
    {
        var pd = door.GetComponentInParent<ParadiZe.Interact.ParadiZeDoor>();
        return pd != null && (pd.IsOpen || pd.IsBroken || !pd.breakable);
    }

    float GetDoorHealth(Transform door)
    {
        var d = door.GetComponentInParent<IInfectedDoor>();
        if (d != null) return d.DoorHealth;
        return s_DoorHealth.TryGetValue(door, out float h) ? h : DefaultDoorHealth;
    }

    void DamageDoor(Transform door, float amount)
    {
        var d = door.GetComponentInParent<IInfectedDoor>();
        if (d != null) { d.DamageDoor(amount, this); return; }
        s_DoorHealth[door] = GetDoorHealth(door) - amount;
        door.SendMessageUpwards("ApplyDamage", amount, SendMessageOptions.DontRequireReceiver);
    }

    void InteractUpdate()
    {
        float dt = Time.deltaTime;
        if (bangDoor != null && currentInteraction == InteractionType.WallArmBang)
        {
            if (!bangDoor.gameObject.activeInHierarchy || DoorPassable(bangDoor)) { bangDoor = null; StopInteraction(); return; }
            if (Time.time >= nextDoorHit)
            {
                nextDoorHit = Time.time + DoorHitInterval;
                DamageDoor(bangDoor, DoorDamagePerHit * (mods.Is(InfectedEnums.InfectedTraitType.LockSmasher) ? 3f : 1f) * (1f + FeedBonus) * GroupDoorDamageMultiplier);
                if (GetDoorHealth(bangDoor) <= DoorBustHealth) { var d = bangDoor; bangDoor = null; BustDoor(d); return; }
            }
        }
        if (hasMoveGoal) Face(moveGoal, TurnSpeed, dt);
        Drive(Vector3.zero, 0f, dt, true);
        bool inTag = InTag(actionLayer, T_Interact);
        if (inTag) interactSawTag = true;
        bool oneShot = CurrentState == State.Interacting && Array.IndexOf(LoopingInteractions, currentInteraction) < 0;
        // one-shot: release State 16 near the clip's end so the Action layer doesn't start it again
        if (oneShot && inTag && !anim.IsInTransition(actionLayer) &&
            anim.GetCurrentAnimatorStateInfo(actionLayer).tagHash == T_Interact &&
            anim.GetCurrentAnimatorStateInfo(actionLayer).normalizedTime >= 0.8f) { StopInteraction(); return; }
        if (!interactSawTag && Time.time - stateTimer > 1.5f) { StopInteraction(); return; }   // no clip for this ActionType
        if ((Alerted && !interactWhileAlerted) || Time.time > interactUntil || (interactSawTag && !inTag)) StopInteraction();
    }

    bool searchAfterDoor;

    void StopInteraction()
    {
        if (searchAfterDoor)
        {   // (Claude 2026-11-27, Sean) the door is down: walk in to the last known spot and look around, then Search gives up -> wander / idle
            searchAfterDoor = false;
            hasMoveGoal = false; bangDoor = null; currentInteraction = InteractionType.None; interactWhileAlerted = false; pendingDistract = false;
            if (Alerted && target != null && Time.time - lastSeenTime < LoseSightTime) { SetState(IsRunner ? State.Running : State.Chase); return; }
            searchArrived = false; SetState(State.Searching); return;
        }
        hasMoveGoal = false; bangDoor = null;
        currentInteraction = InteractionType.None; interactWhileAlerted = false;
        if (pendingDistract && !Alerted) { pendingDistract = false; Distract(pendingDistractPos); return; }
        pendingDistract = false;
        if (Alerted) SetState(IsRunner ? State.Running : State.Chase); else SetState(calmState);
    }

    void CheckDoor()
    {
        if (!BustDoors || Time.time < nextDoorCheck) return;
        nextDoorCheck = Time.time + 0.25f;
        Vector3 from = transform.position + Vector3.up * 1.1f;
        if (!Physics.Raycast(from, transform.forward, out var hit, DoorCheckDistance, ~0, QueryTriggerInteraction.Ignore)) return;
        if (hit.transform.IsChildOf(transform)) return;
        int doorLayer = LayerMask.NameToLayer(DoorLayerName);
        Transform t = hit.collider.transform;
        for (Transform p = t; p != null; p = p.parent)
            if ((!string.IsNullOrEmpty(DoorTag) && p.CompareTag(DoorTag)) || (doorLayer >= 0 && p.gameObject.layer == doorLayer) || p.GetComponent<IInfectedDoor>() != null)
            {
                if (PoundOnlyForTarget && !KnowsTargetBeyond(hit)) return;
                BangOnDoor(p); return;
            }
    }

    // (Claude 2026-11-27) no NavMesh agent: if a wall is between us and the goal and a working door leads there, walk to the door
    [Tooltip("No NavMesh agent: when a wall blocks the way to the goal, walk through a working door (ParadiZe Door) within this range.")]
    public float DoorRouteRange = 20f;
    ParadiZe.Interact.ParadiZeDoor routeDoor;
    float nextRouteCheck;

    Vector3 RouteThroughDoor(Vector3 goal)
    {
        if (DoorRouteRange <= 0f || ParadiZe.Interact.ParadiZeDoor.All.Count == 0) return goal;
        if (Time.time >= nextRouteCheck)
        {
            nextRouteCheck = Time.time + 0.3f;
            routeDoor = ParadiZe.Interact.ParadiZeDoor.BestBetween(transform.position, goal, DoorRouteRange);
            if (routeDoor != null)
            {   // only detour when something solid (not a body) is in the straight line
                Vector3 a = transform.position + Vector3.up * 1.1f, b = goal + Vector3.up * 1.1f;
                bool blocked = false;
                foreach (var h in Physics.RaycastAll(a, (b - a).normalized, Vector3.Distance(a, b), ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.transform.IsChildOf(transform) || h.collider.GetComponentInParent<InfectedBehavior>() != null || h.collider.GetComponentInParent<MalbersAnimations.MDamageable>() != null) continue;
                    if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;
                    blocked = true; break;
                }
                if (!blocked) routeDoor = null;
            }
        }
        return routeDoor != null ? routeDoor.ApproachPoint(transform.position) : goal;
    }

    /// <summary> (Claude 2026-11-27) The target (chasing) or its last known spot (searching) is behind the surface the ray hit. </summary>
    bool KnowsTargetBeyond(RaycastHit hit)
    {
        Vector3 where;
        if (target != null && (CurrentState == State.Chase || CurrentState == State.Running)) where = target.position;
        else if (CurrentState == State.Searching) where = lastKnownPos;
        else return false;
        Vector3 n = hit.normal; n.y = 0f;
        if (n.sqrMagnitude < 0.01f) n = -transform.forward;
        return Vector3.Dot(where - hit.point, n) < -0.05f;
    }

    // ================================================================== paired attacks
    /// <summary> Grab / bite with a victim. Victim must implement IPairedVictim, or have Animator states named like the
    /// victim clips (then it is cued with CrossFade). </summary>
    public bool TryStartPaired(bool crawling) => TryStartPaired(crawling, null, null, 1f);

    // (Claude 2026-11-20) grab API (Fakers etc). IsGrabbing = Animator "Grabbing" is on / paired attack running.
    public bool IsGrabbing => pairedActive;
    public bool PairedReleased => pairedReleased;
    public Transform GrabbedVictim => pairedActive ? pairedVictim : null;
    public string ActivePairedName => pairedActive && pairedVariant != null ? pairedVariant.Name : null;
    /// <summary> Clip speed for both sides (Animator float "GrabSpeed"), e.g. 2 for Faker leg grabs. </summary>
    public float PairedSpeed { get; private set; } = 1f;
    /// <summary> Attacker clip time 0-1 right now (victim clips start at the same point). </summary>
    public float PairedAttackerNormalizedTime
    {
        get
        {
            if (!pairedActive || anim == null || pairedVariant == null) return 0f;
            int l = pairedVariant.Crawling ? 0 : actionLayer; if (l < 0) return 0f;
            var i = anim.IsInTransition(l) ? anim.GetNextAnimatorStateInfo(l) : anim.GetCurrentAnimatorStateInfo(l);
            return Mathf.Repeat(i.normalizedTime, 1f);
        }
    }

    /// <summary> Start a grab / bite on victim right now. variantName = a Paired Variants Name (null = pick by crawling +
    /// front / behind). speed = clip speed for both sides. Faker leg grab: StartGrab(leg, "Crawl leg grab", 2f) while crawling. </summary>
    public bool StartGrab(Transform victim, string variantName = null, float speed = 1f, bool crawling = false)
    {
        if (victim == null) return false;
        if (!crawling && variantName != null && PairedVariants != null)
            foreach (var v in PairedVariants) if (v != null && v.Name == variantName) { crawling = v.Crawling; break; }
        return TryStartPaired(crawling, victim, variantName, speed);
    }

    bool TryStartPaired(bool crawling, Transform victimOverride, string variantName, float speed)
    {
        if (victimOverride != null && !pairedActive) { target = victimOverride; lastSeenTime = Time.time; lastKnownPos = victimOverride.position; }
        if (pairedActive || target == null || PairedVariants == null || s_PairedVictims.Contains(target)) return false;
        var iv = target.GetComponentInParent<IPairedVictim>();
        if (iv != null && !iv.CanBePaired(this)) return false;
        Vector3 toMe = transform.position - target.position; toMe.y = 0f;
        bool behind = Vector3.Angle(target.forward, toMe) > 110f;
        var options = new List<PairedVariant>();
        foreach (var v in PairedVariants)
            if (v != null && v.Crawling == crawling && (variantName != null ? v.Name == variantName : v.FromBehind == behind) && v.AttackerStates != null && v.AttackerStates.Length > 0
                && (iv != null || VictimHasState(target, v.VictimStates))) options.Add(v);
        if (options.Count == 0) return false;
        var pick = options[UnityEngine.Random.Range(0, options.Count)];
        pick.AttackerHashes = new int[pick.AttackerStates.Length];
        for (int i = 0; i < pick.AttackerStates.Length; i++) pick.AttackerHashes[i] = Animator.StringToHash(pick.AttackerStates[i]);

        pairedActive = true; pairedSawTag = false; pairedReleased = false;
        pairedVariant = pick; pairedVictim = target; pairedOutcome = 0;
        pairedStart = Time.time; pairedLoopStart = -1f; pairedLastHash = 0; pairedDamageTick = 0f;
        pairedVictimStartPos = target.position; pairedVictimStartRot = target.rotation;
        s_PairedVictims.Add(target);
        attackPending = false; attackInProgress = false; ClearAttackTriggers();
        GrabStarted?.Invoke(this, target);   // (Claude 2026-11-21) horde pile-on
        InAttackRange = true; SetB(P_InAttackRange, true);
        SetI(P_PairedOutcome, 0);
        SetI(P_ActionType, pick.ActionType);
        PairedSpeed = speed > 0f ? speed : 1f; SetF(P_GrabSpeed, PairedSpeed);
        SetB(P_Paired, true);
        if (!crawling) SetState(State.Attack);      // Action Layer: New State -> Paired needs Paired && State != 5
        return true;
    }

    static bool VictimHasState(Transform victim, string[] states)
    {
        if (states == null || states.Length == 0) return false;
        var a = victim.GetComponentInChildren<Animator>();
        if (a == null || a.runtimeAnimatorController == null) return false;
        int h = Animator.StringToHash(states[0]);
        for (int l = 0; l < a.layerCount; l++) if (a.HasState(l, h)) return true;
        return false;
    }

    /// <summary> End the hold early. outcome 1 released, 2 victim killed, 3 victim broke free (pushed off / resisted). </summary>
    public void BreakPaired(int outcome = 3)
    {
        if (!pairedActive || pairedReleased) return;
        pairedOutcome = outcome; pairedReleased = true;
        SetI(P_PairedOutcome, outcome);
        SetB(P_Paired, false);
    }

    void PairedUpdate(float dt)
    {
        Drive(Vector3.zero, 0f, dt, true);
        int layer = pairedVariant.Crawling ? 0 : actionLayer;
        if (layer < 0 || pairedVictim == null || !pairedVictim.gameObject.activeInHierarchy) { BreakPaired(1); if (layer < 0 || pairedVictim == null) { FinishPaired(); return; } }

        var info = anim.GetCurrentAnimatorStateInfo(layer);
        bool inTag = info.tagHash == T_Paired || (anim.IsInTransition(layer) && anim.GetNextAnimatorStateInfo(layer).tagHash == T_Paired);
        if (inTag) pairedSawTag = true;
        else if (pairedSawTag) { FinishPaired(); return; }                       // End clip done -> back to the attack loop
        else if (Time.time - pairedStart > 1f) { BreakPaired(1); FinishPaired(); return; }   // never started

        // cue the victim whenever the attacker changes clip (Start -> Loop -> End / Kill / PushOff)
        int h = anim.IsInTransition(layer) ? anim.GetNextAnimatorStateInfo(layer).shortNameHash : info.shortNameHash;
        if (h != pairedLastHash)
        {
            pairedLastHash = h;
            int idx = Array.IndexOf(pairedVariant.AttackerHashes, h);
            if (idx >= 0)
            {
                if (idx == 1 && pairedLoopStart < 0f) pairedLoopStart = Time.time;
                if (pairedVariant.VictimStates != null && idx < pairedVariant.VictimStates.Length) CueVictim(pairedVariant.VictimStates[idx]);
            }
        }

        if (!pairedReleased && pairedVictim != null)
        {
            // damage while held, victim death -> kill ending, hold time -> normal end
            pairedDamageTick += dt;
            if (pairedDamageTick >= 0.5f)
            {
                float dmg = PairedDamagePerSecond * pairedDamageTick * (1f + FeedBonus); pairedDamageTick = 0f;
                pairedVictim.SendMessage("ApplyDamage", dmg, SendMessageOptions.DontRequireReceiver);
                AttackLanded?.Invoke(pairedVictim.gameObject, dmg, this);
            }
            var iv = pairedVictim.GetComponentInParent<IPairedVictim>();
            if (iv != null && iv.IsDead) BreakPaired(2);
        }
    }

    void CueVictim(string state)
    {
        if (pairedVictim == null || string.IsNullOrEmpty(state)) return;
        PairedVictimCue?.Invoke(pairedVictim.gameObject, state, this);
        var iv = pairedVictim.GetComponentInParent<IPairedVictim>();
        if (iv != null) { iv.PlayPairedVictim(state, this); return; }
        var a = pairedVictim.GetComponentInChildren<Animator>();
        if (a == null || a.runtimeAnimatorController == null) return;
        int h = Animator.StringToHash(state);
        for (int l = 0; l < a.layerCount; l++)
            if (a.HasState(l, h)) { a.CrossFadeInFixedTime(h, 0.15f, l); return; }
    }

    void LateUpdate()
    {
        if (!pairedActive || pairedVictim == null || pairedVariant == null) return;
        float t = PairedAlignTime > 0f ? Mathf.Clamp01((Time.time - pairedStart) / PairedAlignTime) : 1f;
        if (t >= 1f && Time.time - pairedStart > PairedAlignTime + Time.deltaTime && (!PinVictim || pairedReleased)) return;   // aligned once (or pinned while held)
        Vector3 pos = transform.TransformPoint(pairedVariant.VictimOffset); pos.y = pairedVictim.position.y;
        Quaternion rot = transform.rotation * Quaternion.Euler(0f, pairedVariant.VictimYaw, 0f);
        pairedVictim.SetPositionAndRotation(Vector3.Lerp(pairedVictimStartPos, pos, t), Quaternion.Slerp(pairedVictimStartRot, rot, t));
    }

    void FinishPaired()
    {
        if (!pairedActive) return;
        pairedActive = false;
        SetB(P_Paired, false);
        if (pairedVictim != null)
        {
            s_PairedVictims.Remove(pairedVictim);
            int outcome = pairedOutcome == 0 ? 1 : pairedOutcome;
            pairedVictim.GetComponentInParent<IPairedVictim>()?.EndPaired(this, outcome);
            PairedVictimEnd?.Invoke(pairedVictim.gameObject, outcome, this);
        }
        pairedVictim = null; pairedVariant = null;
        PairedSpeed = 1f; SetF(P_GrabSpeed, 1f);
        if (IsDead) return;
        attackInProgress = false; attackPending = false;
        if (!Alerted) { CalmDown(); return; }
        if (CurrentState != State.Crawling) SetState(IsRunner ? State.Running : State.Chase);
    }

    // ================================================================== movement core
    /// <summary> Root motion walks it; the script only turns it. Returns true once within stop distance. </summary>
    bool MoveTowards(Vector3 goal, float param, float dt, float stopDist)
    {
        param = ClampMoveParam(param);   // (Claude 2026-11-19) type rules: no walk / no run / stationary
        if (param <= 0f && TypeRule.stationary) { Face(goal, TurnSpeed, dt); Drive(Vector3.zero, 0f, dt, true); return FlatDistance(transform.position, goal) <= Mathf.Max(StopDistance, stopDist); }
        Vector3 steer = goal;
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.nextPosition = transform.position;
            if ((agent.destination - goal).sqrMagnitude > 0.25f) agent.SetDestination(goal);
            if (agent.hasPath && agent.path.corners.Length > 1) steer = agent.steeringTarget;
        }
        else steer = RouteThroughDoor(goal);
        float d = FlatDistance(transform.position, goal);
        if (d <= Mathf.Max(StopDistance, stopDist)) { Drive(Vector3.zero, 0f, dt, true); return true; }
        Vector3 to = steer - transform.position; to.y = 0f;
        Face(steer, TurnSpeed, dt);
        if (CurrentState == State.Chase || CurrentState == State.Running || CurrentState == State.Searching || CurrentState == State.Distracted) CheckDoor();
        float angle = Vector3.Angle(transform.forward, to);
        // only step forward when roughly facing the way - no sideways sliding
        float p = angle <= MoveConeAngle ? param : 0f;
        if (CurrentState == State.Crawling) p = Mathf.Min(param, angle <= MoveConeAngle ? 0.5f : 0f);
        Drive(to, p, dt, true);
        return false;
    }

    void Drive(Vector3 dir, float speedParam, float dt, bool damp)
    {
        if (!HasParam(P_Speed)) return;
        if (damp) anim.SetFloat(P_Speed, speedParam, ParamDamp, dt);
        else anim.SetFloat(P_Speed, Mathf.MoveTowards(anim.GetFloat(P_Speed), speedParam, dt * 2f));
        SetF(P_X, 0f);
        SetF(P_Y, speedParam);
    }

    /// <summary> (Claude 2026-11-27) Knocked down / tripped (or getting up from it): rotation is locked where it fell. </summary>
    bool KnockedDown => InTag(0, T_Impact) && (LastReaction == ImpactReaction.Knockdown || LastReaction == ImpactReaction.Tripped);

    void Face(Vector3 point, float degPerSec, float dt)
    {
        if (KnockedDown) return;
        Vector3 to = point - transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.0004f) return;
        Quaternion want = Quaternion.LookRotation(to);
        Quaternion q = Quaternion.RotateTowards(transform.rotation, want, degPerSec * dt);
        if (body != null && !body.isKinematic) body.MoveRotation(q); else transform.rotation = q;
    }

    void OnAnimatorMove()
    {
        if (anim == null) return;
        if (IsCorpse && !turningInProgress) return;
        Vector3 delta = anim.deltaPosition;
        // the script owns rotation, except while turn / impact clips play their own root rotation
        bool clipRotates = turningInProgress || (InTag(0, T_Impact) && !KnockedDown) || InTag(0, T_Turn);   // knocked down: no spin
        if (!clipRotates) delta.y = 0f;
        delta = ApplyRootMotionFallback(delta);
        // (Claude 2026-11-19) infected and the Player layer don't collide, so attack lunges walked it right inside its target
        // (and the target's punches then landed behind it). Never root-move closer than Personal Space to the target.
        if (PersonalSpace > 0f && target != null && !pairedActive && !IsDead)
        {
            Vector3 toT = target.position - transform.position; toT.y = 0f;
            float dT = toT.magnitude;
            if (dT > 0.001f && dT < PersonalSpace)
            {
                Vector3 nT = toT / dT;
                float into = Vector3.Dot(new Vector3(delta.x, 0f, delta.z), nT);
                if (into > 0f) delta -= nT * into;
                // (Claude 2026-11-19) the TARGET can still walk / lunge into us (no Player-Infected collision): ease back out
                // to Personal Space so strikes have room to land (test: nurse sat 0.3 m inside Fran, 3 katana swings missed)
                if (!IsCorpse && !pairedActive) delta -= nT * Mathf.Min(PersonalSpace - dT, PersonalSpacePushSpeed * Time.deltaTime);
            }
        }
        Vector3 pos = transform.position + delta;
        if (SnapToGround && GroundLayers.value != 0 && (body == null || body.isKinematic) && cc == null)
        {
            if (Physics.Raycast(pos + Vector3.up * 0.6f, Vector3.down, out var hit, 1.6f, GroundLayers, QueryTriggerInteraction.Ignore)) pos.y = hit.point.y;
        }
        if (cc != null && cc.enabled) cc.Move(pos - transform.position + (cc.isGrounded ? Vector3.zero : Physics.gravity * Time.deltaTime));
        else if (body != null && !body.isKinematic)
        {
            // (Claude 2026-11-19, fix: infected sank through the floor) MovePosition teleports a physics body, so any downward
            // root motion (impact / turn clips keep delta.y) pushed the capsule into the floor until it passed the thin
            // ground collider. Gravity owns vertical movement here; clips may only move it up (stumbles, get-ups).
            if (delta.y < 0f) delta.y = 0f;
            Vector3 next = body.position + delta;
            if (KeepAboveGround) next = LiftAboveGround(next);
            body.MovePosition(next);
        }
        else transform.position = transform.position + BlockByWalls(pos - transform.position);
        if (clipRotates) transform.rotation = anim.deltaRotation * transform.rotation;
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.nextPosition = transform.position;
    }

    [Tooltip("(Claude 2026-11-27) Infected moved by transform (no Character Controller, kinematic body) stop at / slide along walls, doors and other solid colliders. Bodies, loose physics props and triggers are ignored.")]
    public bool CollideWithWalls = true;
    public float WallRadius = 0.3f;
    [Tooltip("While a hit / knockdown clip plays, stop this far short of walls so the falling body (head) does not end up inside them.")]
    public float KnockdownWallClearance = 1.1f;
    static readonly RaycastHit[] s_WallHits = new RaycastHit[16];

    /// <summary> (Claude 2026-11-27) Horizontal capsule sweep: cuts the part of the move that goes into a wall (slides along it). </summary>
    Vector3 BlockByWalls(Vector3 delta)
    {
        if (!CollideWithWalls || IsDead || IsCorpse || pairedActive) return delta;
        Vector3 h = new Vector3(delta.x, 0f, delta.z);
        float len = h.magnitude;
        if (len < 0.0001f) return delta;
        Vector3 dir = h / len, p = transform.position;
        float reserve = InTag(0, T_Impact) ? KnockdownWallClearance : 0f;
        Vector3 a = p + Vector3.up * (WallRadius + 0.35f), b = p + Vector3.up * 1.5f;   // above steps / the floor
        for (int pass = 0; pass < 2 && len > 0.0001f; pass++)
        {
            int n = Physics.CapsuleCastNonAlloc(a, b, WallRadius, dir, s_WallHits, len + 0.02f + reserve, ~0, QueryTriggerInteraction.Ignore);
            bool hitWall = false; RaycastHit best = default; float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var hit = s_WallHits[i];
                if (hit.collider == null || hit.transform.IsChildOf(transform)) continue;
                if (hit.distance <= 0f && hit.point == Vector3.zero) continue;   // started inside it: let it walk out
                if (hit.normal.y > 0.6f) continue;   // floor / ramp
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic) continue;
                if (hit.collider.GetComponentInParent<InfectedBehavior>() != null || hit.collider.GetComponentInParent<MalbersAnimations.MDamageable>() != null) continue;
                if (hit.distance < bestD) { bestD = hit.distance; best = hit; hitWall = true; }
            }
            if (!hitWall) break;
            Vector3 nrm = best.normal; nrm.y = 0f;
            if (nrm.sqrMagnitude < 0.0001f) break;
            nrm.Normalize();
            float into = Vector3.Dot(h, nrm);
            if (into >= 0f) break;
            float free = Mathf.Max(0f, bestD - 0.02f - reserve);
            h = dir * Mathf.Min(free, len) + Vector3.ProjectOnPlane(dir * Mathf.Max(0f, len - free), nrm);   // up to the wall, then slide
            len = h.magnitude; if (len > 0.0001f) dir = h / len;
            if (pass == 1) h = dir * Mathf.Min(len, free);
        }
        return new Vector3(h.x, delta.y, h.z);
    }

    /// <summary> (Claude 2026-11-19) If the feet (body position) are below the ground under it, put them back on top and
    /// stop any downward velocity. Ray starts 1.2 m up so it still finds the floor after sinking up to that far. </summary>
    Vector3 LiftAboveGround(Vector3 next)
    {
        if (GroundLayers.value == 0) return next;
        if (!Physics.Raycast(next + Vector3.up * 1.2f, Vector3.down, out var hit, 2.4f, GroundLayers, QueryTriggerInteraction.Ignore)) return next;
        if (next.y < hit.point.y - 0.02f)
        {
            next.y = hit.point.y;
            var v = body.linearVelocity;
            if (v.y < 0f) { v.y = 0f; body.linearVelocity = v; }
        }
        return next;
    }

    /// <summary> (Claude 2026-11-18) Some Idle/Walk/Run Type styles use in-place clips (no root motion, e.g.
    /// Zombie_Walk_F_4_Loop), so the infected walked on the spot and never reached its target. When it is meant to be
    /// moving but the clip moves it less than Min Root Motion Speed, push it forward at Speed x (Speed param / Run Param).
    /// Clips that do have root motion are untouched. </summary>
    Vector3 ApplyRootMotionFallback(Vector3 delta)
    {
        if (!RootMotionFallback || IsDead || IsCorpse || turningInProgress || pairedActive) return delta;
        float dt = Time.deltaTime;
        if (dt <= 0f || !HasParam(P_Speed)) return delta;
        float sp = anim.GetFloat(P_Speed);
        if (sp < 0.05f) return delta;
        if (InTag(0, T_Impact) || InTag(0, T_Turn) || InTag(0, T_Feed) || (actionLayer >= 0 && (InTag(actionLayer, T_Attack) || InTag(actionLayer, T_Interact)))) return delta;
        Vector3 flat = new(delta.x, 0f, delta.z);
        if (flat.magnitude / dt >= MinRootMotionSpeed) return delta;
        float want = Speed * (1f + FeedBonus) * Mathf.Clamp01(sp / Mathf.Max(0.01f, RunParam)) * RuleMoveFactor(sp) * GroupSpeedMultiplier;
        if (CurrentState == State.Crawling) want *= 0.4f;
        Vector3 fwd = transform.forward; fwd.y = 0f;   // a tilted body must not push into the floor
        fwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.zero;
        return delta + fwd * (want * dt) - flat;
    }

    // ================================================================== helpers
    /// <summary> (Claude 2026-11-19, Sean: "anything that changes its State ... the animator parameter is sent at the same time")
    /// SetState is the only place CurrentState changes and it always sends 'State'. But the Animator drops its parameters back to
    /// defaults if it is disabled / re-enabled or rebound (ragdoll, turning, controller swap) while the script keeps its values.
    /// Each sense tick: if the Animator disagrees with the script, send State / CanWalk / Alerted / InAttackRange again. </summary>
    void SyncAnimatorParams()
    {
        if (anim == null || !anim.isActiveAndEnabled || IsDead || IsCorpse) return;
        int st = (int)CurrentState + StateParamOffset;
        if (HasParam(P_State) && anim.GetInteger(P_State) != st) anim.SetInteger(P_State, st);
        if (HasParam(P_CanWalk) && anim.GetBool(P_CanWalk) != CanWalk) anim.SetBool(P_CanWalk, CanWalk);
        if (HasParam(P_Alerted) && anim.GetBool(P_Alerted) != Alerted) anim.SetBool(P_Alerted, Alerted);
        if (HasParam(P_InAttackRange) && anim.GetBool(P_InAttackRange) != InAttackRange) anim.SetBool(P_InAttackRange, InAttackRange);
    }

    public void SetState(State s)
    {
        s = RestrictState(s);   // (Claude 2026-11-19) crawl-only types never stand up
        if (s != CurrentState && s == State.Crawling) crawlSince = Time.time;
        if (s != CurrentState) stateTimer = Time.time;
        CurrentState = s;
        SetI(P_State, (int)s + StateParamOffset);
    }

    bool IsOnScreen()
    {
        var cam = Camera.main;
        if (renderers == null || renderers.Length == 0) return true;
        if (cam == null) { foreach (var r in renderers) if (r != null && r.isVisible) return true; return false; }
        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
        foreach (var r in renderers)
            if (r != null && r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)) return true;
        return false;
    }

    bool InTag(int layer, int tagHash)
    {
        if (anim == null || layer < 0 || layer >= anim.layerCount) return false;
        if (anim.GetCurrentAnimatorStateInfo(layer).tagHash == tagHash) return true;
        return anim.IsInTransition(layer) && anim.GetNextAnimatorStateInfo(layer).tagHash == tagHash;
    }

    static float FlatDistance(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    /// <summary> (Claude 2026-11-19) Animator.parameters can come back EMPTY in Awake (Animator not bound yet). The cache then
    /// stayed empty for the whole session, every SetFloat/SetTrigger was skipped and the infected stood in its idle while its
    /// script thought it was chasing / attacking. Refill the cache the first time it is needed and the Animator has them. </summary>
    bool HasParam(int h)
    {
        if (animParams.Count == 0 && anim != null && anim.runtimeAnimatorController != null && anim.parameterCount > 0)
            foreach (var p in anim.parameters) animParams.Add(p.nameHash);
        return animParams.Contains(h);
    }

    void SetF(int h, float v) { if (anim != null && HasParam(h)) anim.SetFloat(h, v); }
    void SetI(int h, int v) { if (anim != null && HasParam(h)) anim.SetInteger(h, v); }
    void SetB(int h, bool v) { if (anim != null && HasParam(h)) anim.SetBool(h, v); }
    void SetT(int h) { if (anim != null && HasParam(h)) anim.SetTrigger(h); }
    void ResetT(int h) { if (anim != null && HasParam(h)) anim.ResetTrigger(h); }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, SightRange);
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, AttackRange);
        Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, CloseSenseRadius);
        if (target != null) { Gizmos.color = Color.magenta; Gizmos.DrawLine(transform.position + Vector3.up, target.position + Vector3.up); }
        if (IsCorpse && slotOwners != null)
        {
            Gizmos.color = Color.green;
            for (int i = 0; i < slotOwners.Length; i++) Gizmos.DrawWireSphere(SlotPos(i), 0.2f);
        }
    }
}

/// <summary> Put this on a survivor / player so infected paired attacks can drive it.
/// victimState is the victim clip / state name (e.g. "ZombieFemale_GrabStartVictim"). </summary>
public interface IPairedVictim
{
    bool CanBePaired(InfectedBehavior attacker);
    void PlayPairedVictim(string victimState, InfectedBehavior attacker);
    /// <summary> outcome: 1 released, 2 killed, 3 broke free. </summary>
    void EndPaired(InfectedBehavior attacker, int outcome);
    bool IsDead { get; }
}

/// <summary> Optional: put on a door so infected bang on it (Arm Bang) and bust it (Bust Through Door) at 10 health or less.
/// Doors without it still work if tagged "Door" / on the Door layer (health is tracked by the infected, starts at Default Door Health). </summary>
public interface IInfectedDoor
{
    float DoorHealth { get; }
    void DamageDoor(float amount, InfectedBehavior attacker);
}
