// ParadiZe port (Claude 2026-11-29) of the ZTopia AnimalBrain from Salvage\ZTopia_Salvage_2026-11-24.zip. Logic unchanged; ZTopia-only
// bits swapped for ParadiZe ones (AnimalSupport.cs): people = Malbers characters / InfectedBehavior, animals on the Wildlife layer,
// whistle squad check = only the whistler. Original header below.
// Animal behaviour (Claude 2026-11-01, Sean: "Just basic behaviors like wander around is fine, pecking for the chickens" +
// "a distinction between herbivores and carnivores, so that animals like rabbits and stags try to avoid animals like wolves,
// and rabbits should try to avoid people in general. And create a new layer called animals.").
//  Wander / idle / graze (chickens peck) around a home point; occasional special idles (howl, roar, paw...).
//  Herbivores flee carnivores (Fears Predators). Skittish animals (rabbit, stag, zebra, fox, birds) flee people too.
//  Calm animals flee only when hurt. Defensive ones (goat, boar, elephant, rhino, hippo) fight back whoever hit them.
//  Aggressive carnivores (wolf, bear, lion, crocodile) attack survivors that come close; hungry carnivores hunt smaller herbivores.
//  Birds (Can Fly) take off and land somewhere else when scared.
//  Health / damage / the body afterwards = CharacterHealth (guns + melee hit the Animals layer; infected can feed on the body). DOGS (2026-11-10 Phase 2): their health lives in DogCompanion (IDamageReceiver); this brain only listens to it (Health).
//  Animation: the Animator controller built by Honestly > Setup > Setup Animals. States are named by role: "Locomotion" (Speed
//  blend Idle / Walk / Run), "Idle 2..", "Graze", "Special 1..", "Attack 1..", "Hit", "Death", "Take Off", "Fly", "Glide", "Land".
//  Every field is filled by Setup Animals from its species table (FullSetupSurvivor.Animals.cs); tweak per prefab freely.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

#pragma warning disable 0612, 0618   // the dog-only members below are [Obsolete] (2026-11-10) but this class still uses them itself
namespace ParadiZe.Animals
{
    public enum AnimalDiet { Herbivore, Carnivore }
    public enum AnimalTemperament
    {
        [Tooltip("Flees people and predators.")] Skittish,
        [Tooltip("Ignores people; flees predators, and whoever hurts it.")] Calm,
        [Tooltip("Fights back whoever hurts it.")] Defensive,
        [Tooltip("Attacks survivors that come within Aggro Radius.")] Aggressive
    }

    /// <summary> The clips per role (for lengths; the Animator controller plays them). Filled by Setup Animals. </summary>
    [System.Serializable]
    public class AnimalClips
    {
        public AnimationClip[] idle = new AnimationClip[0], graze = new AnimationClip[0], special = new AnimationClip[0], attack = new AnimationClip[0];
        public AnimationClip walk, run, hit, death, takeOff, fly, glide, land;
        // 2026-11-03: lying down (Domestic Animal Pack: Start To Rest / Lie Down, Rest, Start To Sleeping, Sleeping, End Sleepin, End Rest / Stand Up)
        public AnimationClip lieDown, rest, restToSleep, sleep, sleepToRest, standUp;
    }

    [DisallowMultipleComponent]
    public class AnimalBrain : MonoBehaviour
    {
        public static readonly List<AnimalBrain> All = new List<AnimalBrain>();

        [Header("Species")]
        public string species = "Animal";
        public AnimalDiet diet = AnimalDiet.Herbivore;
        public AnimalTemperament temperament = AnimalTemperament.Calm;
        [Tooltip("Body length in metres (Setup fills it from the mesh). Carnivores hunt animals up to Prey Size Max x their own size.")]
        public float size = 1f;

        [Header("Movement")]
        public float walkSpeed = 1f;
        public float runSpeed = 5f;
        [Tooltip("Degrees per second.")] public float turnSpeed = 240f;
        [Tooltip("Wanders within this many metres of where it started.")] public float wanderRadius = 8f;
        public Vector2 idleTime = new Vector2(3f, 8f);
        [Range(0f, 1f)] [Tooltip("Chance a rest is spent grazing / pecking instead of idling.")] public float grazeChance = 0.5f;
        public Vector2 grazeTime = new Vector2(5f, 12f);
        [Range(0f, 1f)] [Tooltip("Chance a rest starts with a special idle (howl, roar, paw, look around).")] public float specialChance = 0.15f;

        [Header("Fear")]
        [Tooltip("Runs from carnivores within Predator Radius.")] public bool fearsPredators = true;
        public float predatorRadius = 12f;
        [Tooltip("Runs from people (survivors + infected) within People Radius (Skittish animals).")] public bool avoidsPeople = false;
        public float peopleRadius = 8f;
        [Tooltip("Keeps running until this far from the threat.")] public float safeDistance = 18f;

        [Header("Fighting")]
        [Tooltip("Aggressive: attacks survivors this close.")] public float aggroRadius = 8f;
        [Tooltip("Gives up a chase past this distance or after Chase Time.")] public float loseRadius = 25f;
        public float chaseTime = 20f;
        public float attackRange = 1.5f;
        public float attackDamage = 10f;
        public float attackCooldown = 1.5f;
        [Tooltip("Defensive: fights the attacker for this long after being hit.")] public float retaliateTime = 15f;

        [Header("Hunting (carnivores)")]
        public bool hunts = false;
        [Tooltip("Seconds between meals (random in range).")] public Vector2 huntInterval = new Vector2(40f, 90f);
        [Tooltip("Hunts herbivores up to this times its own size.")] public float preySizeMax = 1f;
        public float huntRadius = 20f;
        public Vector2 eatTime = new Vector2(10f, 20f);

        [Header("Flying (birds)")]
        public bool canFly = false;
        public float flySpeed = 6f;
        public Vector2 flyDistance = new Vector2(15f, 30f);
        public float flyHeight = 6f;

        [Header("Audio (Setup Animals fills these)")]
        public AudioSource audioSource;
        [Tooltip("Occasional calls while resting, such as mooing or baaing.")] public AudioClip[] idleSounds = new AudioClip[0];
        [Tooltip("Played when the animal enters its Graze / eating animation.")] public AudioClip[] eatingSounds = new AudioClip[0];
        [Tooltip("Sound per Special animation, in the same order as the special clips.")] public AudioClip[] specialSounds = new AudioClip[0];
        [Tooltip("Played when the animal attacks.")] public AudioClip[] attackSounds = new AudioClip[0];
        [Tooltip("Played when the animal is hurt.")] public AudioClip[] hurtSounds = new AudioClip[0];
        [Tooltip("Played when the animal dies.")] public AudioClip[] deathSounds = new AudioClip[0];
        public Vector2 idleSoundInterval = new Vector2(18f, 45f);
        [Range(0f, 1f)] public float idleSoundChance = 0.45f;

        [Header("Wiring (Setup Animals fills these)")]
        public Animator animator;
        public CharacterHealth health; public IDamageReceiver Health { get; private set; } // 2026-11-10: the receiver this brain listens to (its CharacterHealth, or the DogCompanion's own dog health)
        public AnimalClips clips = new AnimalClips();
        public LayerMask groundMask = 0;
        public LayerMask obstacleMask = 0;

        // 2026-11-03 (Sarge, Sean): a PigFeeder (on the feeder prefab) gives this animal feed spots, a wander zone and rest times.
        // This brain still does all the moving / animating / sound; the feeder only holds data.
        [Header("Feeder (PigFeeder)")]
        [Tooltip("Feeder this animal visits now and then, and whose Wander Zone + Rest Time it uses. Empty = the nearest PigFeeder serving this species (Auto Find Feeder).")]
        public PigFeeder feeder;
        [Tooltip("Feeder empty: use the nearest PigFeeder whose For Species matches this species (within its Animal Search Radius).")]
        public bool autoFindFeeder = true;

        // 2026-11-03 (Sarge, Sean): wander zone, lying down / sleeping, waking on noise, herd, off-screen audio. Per species (Setup fills them).
        [Header("Wander zone")]
        [Tooltip("BoxCollider this animal wanders inside. Empty = a BoxCollider named Wander Zone Name anywhere in the scene, else its feeder's zone, else Wander Radius round where it started.")]
        public BoxCollider wanderZone;
        [Tooltip("Name of the zone to look for. Empty = \"<species> Wander Zone\" (e.g. Chicken Wander Zone).")]
        public string wanderZoneName = "";

        [Header("Lying down / sleeping")]
        [Range(0f, 1f)] [Tooltip("Chance a rest is spent lying down (Rest / Sleep) instead of standing. Pigs high, cows / goats / bull low, 0 = never. Needs the Lie Down / Rest / Stand Up states.")]
        public float lieDownChance = 0f;
        [Range(0f, 1f)] [Tooltip("Once lying, chance it dozes off (needs the Rest To Sleep / Sleep / Sleep To Rest states; else it only rests).")]
        public float sleepChance = 0.5f;
        [Tooltip("Seconds spent lying (resting + sleeping) before it gets up by itself.")]
        public Vector2 lyingTime = new Vector2(120f, 300f);
        [Tooltip("Seconds of resting before it falls asleep.")]
        public Vector2 restBeforeSleep = new Vector2(8f, 25f);
        [Tooltip("Lying: a heard noise this loud (Noise.AlertFor max x distance falloff, 0-60) gets it straight to its feet (and running from a gunshot / explosion). Quieter ones only wake a sleeper to Rest.")]
        public float loudNoise = 20f;
        [Tooltip("Lying: noises quieter than this are ignored.")]
        public float quietNoise = 1.5f;

        [Header("Herd")]
        [Tooltip("Stays near others of the same species (wanders toward the herd's middle).")]
        public bool herd = false;
        [Tooltip("Herd mates = same species within this many metres.")]
        public float herdRange = 20f;
        [Tooltip("Standing: wanders within this many metres of the herd's middle.")]
        public float herdRadius = 4f;
        [Tooltip("A herd mate lay down: the others go and lie near it too (pigs).")]
        public bool herdLiesTogether = false;
        [Tooltip("Seconds (+ up to 3 s) after a mate lies down before the others come over.")]
        public float herdJoinDelay = 4f;
        [Tooltip("Feeder: when one goes to eat, the rest of the herd comes to eat too.")]
        public bool herdFeedsTogether = true;

        // 2026-11-05 Claude (Sean: "whistling will be used to call the dog over"). SurvivorWhistle emits NoiseKind.Whistle; an animal
        // with Answers Whistle that hears one within Whistle Hear Range gets up and comes to the whistler, stopping Whistle Stop Distance away.
        [Header("Whistle (dogs)")]
        [Tooltip("Comes to whoever whistles (Survivor Whistle) within Whistle Hear Range. Full Setup turns it on for dogs (German Shepherd).")]
        public bool answersWhistle = false;
        public float whistleHearRange = 45f;
        [Tooltip("Stops this many metres from the whistler.")]
        public float whistleStopDistance = 2.5f;
        [Tooltip("Gives up coming after this many seconds (blocked, lost).")]
        public float whistleGiveUp = 25f;
        [Tooltip("Never attacks someone whose whistle it answered, or their squad (the German Shepherd is Aggressive to other survivors).")]
        public bool friendlyToWhistler = true;

        [Header("Audio on screen")]
        [Tooltip("Mute this animal's AudioSource while it is outside the main camera's view.")]
        public bool muteWhenOffscreen = true;

        [Header("Pause off screen (2026-11-05)")]
        [Tooltip("While calm (idle, grazing, wandering, eating, lying, walking to a feeder) and outside the main camera's view, this brain and its Animator pause. Busy animals (fleeing, chasing, attacking, hurt, flying, called by a whistle, driven by DogCompanion) and tamed dogs keep running. Damage, a whistle or a DogCompanion order wakes it at once.")]
        public bool pauseWhenOffscreen = true;
        /// <summary> True while paused off screen (brain + Animator stopped). </summary>
        public bool PausedOffscreen => pausedOff;
        private bool pausedOff, onScreenNow = true;

        public enum State { Idle, Graze, Special, Wander, Flee, Chase, Attack, Eat, Hit, Fly, Dead, ToFeeder, Lie, Called, Controlled }   // Called = coming to a whistle; Controlled = DogCompanion drives it (2026-11-05, new ones at the END)
        private enum Posture { Standing, GettingDown, Resting, ToSleep, Sleeping, ToRest, StandingUp }
        private enum AfterStand { Wander, Feed, Alert, Flee }
        [Header("Live (read only)")]
        [SerializeField] private State state;
        [SerializeField] private Transform threat, target;
        public State Current => state;
        public bool IsDead => state == State.Dead;

        private Vector3 home, dest;
        private float stateUntil, nextScan, nextAttack, hungryAt, retaliateUntil, chaseStart, speedNow, flyPhaseAt, nextIdleSound;
        private int flyPhase; private Vector3 flyFrom, flyTo;
        private Transform feedSpot; private bool feeding; private float nextFeedAt = float.MaxValue, nextEatSound;
        private Posture posture; private AfterStand afterStand; private float postureUntil, sleepAt = float.MaxValue, joinLieAt = -1f, nextVis;
        private Vector3 joinLieNear; private bool lieOnArrive, afterFeed, calledToFeed; private Transform noiseThreat;
        private Renderer[] rends = new Renderer[0];
        private Transform calledBy; private float calledUntil; private readonly HashSet<Transform> whistleFriends = new HashSet<Transform>();
        private Vector3 ctrlTo; private Vector3? ctrlFace; private bool ctrlRun, ctrlStill; private float ctrlStop = 1f; private DogCompanion companion;
        private static readonly Plane[] camPlanes = new Plane[6];
        private static readonly Collider[] buf = new Collider[48];
        private static readonly int HSpeed = Animator.StringToHash("Speed");
        private int scanMask;

        private void OnEnable() { Noise.HookGuns(); if (!All.Contains(this)) All.Add(this); Noise.Heard -= OnNoise; Noise.Heard += OnNoise; }
        private void OnDisable() { All.Remove(this); LeaveFeeder(); Noise.Heard -= OnNoise; }

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (health == null) health = GetComponent<CharacterHealth>(); Health = health;
            if (animator != null) animator.applyRootMotion = false;
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (groundMask.value == 0) groundMask = LayerMask.GetMask("Ground", "Road", "Default");
            if (obstacleMask.value == 0) obstacleMask = LayerMask.GetMask("Default");
            scanMask = LayerMask.GetMask("Player", "Animal", "SquadMember", "Ally", "Infected", "Wildlife");   // ParadiZe: Malbers characters are on Animal, animals on Wildlife
            rends = GetComponentsInChildren<Renderer>(true);
            companion = GetComponent<DogCompanion>();
            if (wanderZone == null) wanderZone = FindZone(string.IsNullOrEmpty(wanderZoneName) ? species + " Wander Zone" : wanderZoneName);
            if (wanderZone != null && wanderZone.GetComponentInParent<AnimalBrain>() == null) { wanderZone.isTrigger = true; wanderZone.gameObject.layer = 2; }   // never solid / never hit by rays
        }

        /// <summary> A BoxCollider with this exact name (any case) in the loaded scenes, or null. </summary>
        private static BoxCollider FindZone(string zoneName)
        {
            if (string.IsNullOrEmpty(zoneName)) return null;
            foreach (var b in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
                if (b != null && string.Equals(b.name, zoneName, System.StringComparison.OrdinalIgnoreCase)) return b;
            return null;
        }

        private void Start()
        {
            home = transform.position;
            if (feeder == null && autoFindFeeder) feeder = PigFeeder.Nearest(transform.position, species);
            if (feeder != null) nextFeedAt = Time.time + feeder.RandomFeedInterval() * Random.Range(0.3f, 1f);   // first visit staggered per animal
            hungryAt = Time.time + Random.Range(huntInterval.x, huntInterval.y);
            if (Health != null) { Health.OnDamaged += Hurt; Health.OnDied += Died; }
            nextScan = Time.time + Random.value * 0.3f;
            ScheduleIdleSound();
            Rest();
        }

        private void OnDestroy() { if (Health != null) { Health.OnDamaged -= Hurt; Health.OnDied -= Died; } }

        // ------------------------------------------------------------------ main loop

        private void Update()
        {
            TickAudioVisibility();
            if (state == State.Dead) return;
            TickIdleSound();
            if (Health != null && Health.IsDead) { Died(); return; }
            // 2026-11-05 (Sean): calm animals off screen pause (brain + Animator)
            bool pause = pauseWhenOffscreen && !onScreenNow && calledBy == null && IsCalmState(state) && (companion == null || !companion.tamed);
            if (pause != pausedOff) SetPaused(pause);
            if (pausedOff) return;
            if (Time.time >= nextScan) { nextScan = Time.time + 0.25f; Think(); }
            if (state == State.Eat && feeding) TickFeeding();
            bool standingAround = state == State.Idle || state == State.Graze || state == State.Special || (state == State.Wander && !lieOnArrive);
            if (standingAround && joinLieAt >= 0f && Time.time >= joinLieAt) { GoLieNear(joinLieNear); return; }   // herd: a mate lay down a moment ago
            if (state != State.Controlled && calledBy != null && (state == State.Idle || state == State.Graze || state == State.Special || state == State.Wander || state == State.Eat || state == State.ToFeeder)) { Go(State.Called, whistleGiveUp); return; }   // a whistle (2026-11-05)
            if ((state == State.Idle || state == State.Graze || state == State.Wander) && feeder != null && Time.time >= nextFeedAt) { StartWander(); return; }   // feeding time (or called by the herd)

            switch (state)
            {
                case State.Idle: case State.Graze: case State.Special: case State.Eat:
                    Move(0f); if (Time.time >= stateUntil) { if (state == State.Special) Rest(false); else StartWander(); } break;
                case State.Hit:
                    Move(0f); if (Time.time >= stateUntil) Rest(); break;
                case State.Wander:
                    if (Reached(dest, 0.6f) || Time.time >= stateUntil) { if (lieOnArrive) { lieOnArrive = false; LieDown(); } else Rest(); } else Steer(dest, walkSpeed); break;
                case State.Flee:
                    if (threat == null || Flat(threat.position - transform.position).magnitude >= safeDistance || Time.time >= stateUntil) { threat = null; Rest(); }
                    else Steer(transform.position + Flat(transform.position - threat.position).normalized * 6f, runSpeed);
                    break;
                case State.Chase: TickChase(); break;
                case State.Attack:
                    Move(0f); Face(target != null ? target.position : transform.position + transform.forward);
                    if (Time.time >= stateUntil) { if (target != null && Alive(target)) Go(State.Chase); else Rest(); }
                    break;
                case State.Fly: TickFly(); break;
                case State.ToFeeder: TickToFeeder(); break;
                case State.Lie: Move(0f); TickLie(); break;
                case State.Called: TickCalled(); break;
                case State.Controlled: TickControlled(); break;
            }
        }

        /// <summary> 4 times a second: who is around, what to do about it. </summary>
        private void Think()
        {
            if (state == State.Fly || state == State.Attack || state == State.Hit || state == State.Controlled) return;   // Controlled: DogCompanion decides (2026-11-05)
            Transform scary = null, prey = null, person = null; float dScary = float.MaxValue, dPrey = float.MaxValue, dPerson = float.MaxValue;
            float r = Mathf.Max(predatorRadius, peopleRadius, aggroRadius, hunts ? huntRadius : 0f);
            int n = Physics.OverlapSphereNonAlloc(transform.position, r, buf, scanMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = buf[i]; if (c == null || c.transform.IsChildOf(transform)) continue;
                var dog = c.GetComponentInParent<DogCompanion>();   // 2026-11-10: dogs have no AnimalBrain - still a predator to prey animals, never a person
                if (dog != null) { if (!dog.IsDead && diet == AnimalDiet.Herbivore && fearsPredators) { float dd = Flat(dog.transform.position - transform.position).magnitude; if (dd < predatorRadius && dd < dScary) { scary = dog.transform; dScary = dd; } } continue; }
                var other = c.GetComponentInParent<AnimalBrain>();
                if (other != null)
                {
                    if (other == this || other.IsDead) continue;
                    float d = Flat(other.transform.position - transform.position).magnitude;
                    if (other.diet == AnimalDiet.Carnivore && diet == AnimalDiet.Herbivore && fearsPredators && d < predatorRadius && d < dScary) { scary = other.transform; dScary = d; }
                    if (hunts && Hungry && other.diet == AnimalDiet.Herbivore && !other.canFly && other.size <= size * preySizeMax && d < huntRadius && d < dPrey) { prey = other.transform; dPrey = d; }
                    continue;
                }
                var h = DamageReceivers.Of(c); if (h == null || h.IsDead || h.GetComponent<AnimalBrain>() != null) continue;
                float dp = Flat(h.transform.position - transform.position).magnitude;
                if (dp < dPerson) { person = h.transform; dPerson = dp; }
            }

            if (state == State.Chase) return;                                   // committed (TickChase decides)
            if (Time.time < retaliateUntil && threat != null && Alive(threat)) { StartChase(threat); return; }
            if (scary != null) { Scared(scary); return; }
            if (person != null)
            {
                if (temperament == AnimalTemperament.Aggressive && dPerson < aggroRadius && person.GetComponentInParent<InfectedBehavior>() == null && !IsWhistleFriend(person) && (companion == null || !companion.IsFriend(person))) { StartChase(person); return; }
                if (avoidsPeople && dPerson < peopleRadius) { Scared(person); return; }
            }
            if (state == State.Flee) return;
            if (prey != null && state != State.Eat) StartChase(prey);
        }

        private bool Hungry => hunts && Time.time >= hungryAt;

        // ------------------------------------------------------------------ states

        private void Go(State s, float until = 0f)
        {
            if (s != State.ToFeeder && s != State.Eat) LeaveFeeder();   // anything else (wander, flee, hit...) gives the feed spot back
            if (s != State.Lie) posture = Posture.Standing;
            if (s != State.Wander) lieOnArrive = false;
            state = s; stateUntil = until > 0f ? Time.time + until : float.MaxValue;
            switch (s)
            {
                case State.Idle: case State.Wander: case State.Flee: case State.Chase: case State.ToFeeder: case State.Called: case State.Controlled: Play("Locomotion"); break;
            }
        }

        /// <summary> Stops for a while: idle, graze (chickens peck) or a special idle first. </summary>
        private void Rest(bool allowSpecial = true)
        {
            if (lieDownChance > 0f && CanLie && Random.value < lieDownChance) { LieDown(); return; }   // 2026-11-03: pigs mostly lie, cows / goats now and then
            if (feeder != null) { Go(State.Idle, feeder.RandomRest()); PlayIdleVariant(); return; }   // feeder animals: a long idle (Sean: at least a minute)
            if (allowSpecial && clips.special.Length > 0 && Random.value < specialChance)
            {
                int i = Random.Range(0, clips.special.Length);
                Go(State.Special, Len(clips.special[i], 2f)); Play("Special " + (i + 1)); return;
            }
            if (clips.graze.Length > 0 && Random.value < grazeChance)
            {
                Go(State.Graze, Random.Range(grazeTime.x, grazeTime.y)); Play(GrazeState()); return;
            }
            Go(State.Idle, Random.Range(idleTime.x, idleTime.y));
            PlayIdleVariant();
        }

        /// <summary> The plain idle or one of the extra idles (Idle 2..), at random. </summary>
        private void PlayIdleVariant()
        {
            int v = clips.idle.Length > 1 ? Random.Range(0, clips.idle.Length) : 0;
            Play(v == 0 ? "Locomotion" : "Idle " + (v + 1));
        }

        /// <summary> "Graze" or (when the controller has it) "Graze 2", at random. </summary>
        private string GrazeState() => clips.graze.Length > 1 && Random.value < 0.5f && HasAnimState("Graze 2") ? "Graze 2" : "Graze";
        private bool HasAnimState(string n) => animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(n));

        /// <summary> Walk somewhere: to the feeder when it's time, else a point in the wander zone / round home, pulled toward the herd.
        /// Straight after eating: near a lying herd mate, else somewhere away from the feeder, then lie down (pigs). </summary>
        private void StartWander()
        {
            if (TryGoFeed()) return;
            bool after = afterFeed; afterFeed = false;
            if (after && herd && herdLiesTogether) { var lying = NearestMate(true); if (lying != null) { GoLieNear(lying.transform.position); return; } }
            bool zoned = wanderZone != null || (feeder != null && feeder.HasZone);
            Vector3 center = transform.position;
            bool pulled = herd && HerdCenter(out center);
            for (int tries = 0; tries < 16; tries++)
            {
                Vector3 p;
                if (pulled && tries < 10) { var o = Random.insideUnitCircle * Mathf.Max(1f, herdRadius); p = center + new Vector3(o.x, 0f, o.y); if (zoned && !InZone(p)) continue; }
                else if (zoned) { if (!ZonePoint(out p)) break; }
                else { var off = Random.insideUnitCircle * wanderRadius; p = home + new Vector3(off.x, 0f, off.y); }
                if (after && feeder != null && Flat(p - feeder.transform.position).magnitude < 5f) continue;   // eaten: move away from the trough
                p.y = GroundY(p, transform.position.y);
                var dir = Flat(p - transform.position);
                if (dir.magnitude < 1.5f) continue;
                if (Physics.Raycast(transform.position + Vector3.up * 0.4f, dir.normalized, Mathf.Min(dir.magnitude, 4f), obstacleMask, QueryTriggerInteraction.Ignore)) continue;
                dest = p; Go(State.Wander, dir.magnitude / Mathf.Max(0.1f, walkSpeed) + 4f);
                if (after && lieDownChance > 0f && CanLie) lieOnArrive = true;
                return;
            }
            if (after && lieDownChance > 0f && CanLie) { LieDown(); return; }
            Go(State.Idle, 2f);
        }

        private bool ZonePoint(out Vector3 p)
        {
            if (wanderZone != null)
            {
                var local = wanderZone.center + Vector3.Scale(wanderZone.size, new Vector3(Random.value - 0.5f, 0f, Random.value - 0.5f));
                p = wanderZone.transform.TransformPoint(local); return true;
            }
            if (feeder != null && feeder.RandomZonePoint(out p)) return true;
            p = transform.position; return false;
        }

        private bool InZone(Vector3 p)
        {
            if (wanderZone != null)
            {
                var l = wanderZone.transform.InverseTransformPoint(p) - wanderZone.center;
                return Mathf.Abs(l.x) <= wanderZone.size.x * 0.5f && Mathf.Abs(l.z) <= wanderZone.size.z * 0.5f;
            }
            return feeder == null || feeder.InZone(p);
        }
        private void Scared(Transform from)
        {
            threat = from;
            if (canFly) { StartFly(from); return; }
            if (state != State.Flee) Go(State.Flee, 10f); else stateUntil = Time.time + 10f;
        }

        private void StartChase(Transform t)
        {
            if (state != State.Chase || target != t) chaseStart = Time.time;
            target = t; Go(State.Chase);
        }

        private void TickChase()
        {
            if (target == null || !Alive(target)) { if (target != null && Hungry && target.GetComponent<AnimalBrain>() != null) { Eat(); return; } target = null; Rest(); return; }
            float d = Flat(target.position - transform.position).magnitude;
            bool retaliating = Time.time < retaliateUntil && target == threat;
            if (d > loseRadius || (!retaliating && Time.time - chaseStart > chaseTime)) { target = null; retaliateUntil = 0f; Rest(); return; }
            if (d <= attackRange + 0.3f * size) { if (Time.time >= nextAttack) Attack(); else { Move(0f); Face(target.position); } return; }
            Steer(target.position, runSpeed);
        }

        private void Attack()
        {
            nextAttack = Time.time + attackCooldown;
            int i = clips.attack.Length > 0 ? Random.Range(0, clips.attack.Length) : 0;
            float len = clips.attack.Length > 0 ? Len(clips.attack[i], 1f) : 1f;
            Go(State.Attack, len);
            if (clips.attack.Length > 0) Play("Attack " + (i + 1));
            Invoke(nameof(Land_Hit), len * 0.4f);
        }

        private void Land_Hit()
        {
            if (state != State.Attack || target == null) return;
            if (Flat(target.position - transform.position).magnitude > attackRange + 0.5f * size + 0.5f) return;
            var h = DamageReceivers.Of(target); if (h == null || h.IsDead) return;
            h.TakeDamage(attackDamage, target.position + Vector3.up * 0.8f, transform, 1f);
            Noise.Emit(transform.position, NoiseKind.Animal, 15f, gameObject);   // placeholder for a growl / bite sound
        }

        private void Eat()
        {
            hungryAt = Time.time + Random.Range(huntInterval.x, huntInterval.y);
            target = null;
            Go(State.Eat, Random.Range(eatTime.x, eatTime.y));
            Play(clips.graze.Length > 0 ? "Graze" : "Locomotion");
        }

        // ------------------------------------------------------------------ feeder (PigFeeder, 2026-11-03)

        /// <summary> Feeding time and a spot is available: walk to it. </summary>
        private bool TryGoFeed()
        {
            if (feeder == null || !feeder.isActiveAndEnabled || Time.time < nextFeedAt) return false;
            bool called = calledToFeed; calledToFeed = false;
            var spot = feeder.ClaimSpot(this);
            if (spot == null) { nextFeedAt = Time.time + 30f; return false; }
            feedSpot = spot;
            Go(State.ToFeeder, Flat(spot.position - transform.position).magnitude / Mathf.Max(0.1f, walkSpeed) + 20f);
            if (!called && herd && herdFeedsTogether) foreach (var m in All) if (IsMate(m) && m.feeder == feeder) m.CallToFeed();   // the herd follows
            return true;
        }

        private void TickToFeeder()
        {
            if (feedSpot == null || feeder == null) { Rest(); return; }
            Vector3 to = feedSpot.position; float d = Flat(to - transform.position).magnitude;
            if (d <= 0.35f) { ArriveAtFeeder(); return; }
            if (Time.time >= stateUntil) { nextFeedAt = Time.time + 30f; Rest(); return; }   // could not get there: try again later
            if (d < 2.5f) { Face(to); Move(walkSpeed * Mathf.Clamp(d, 0.3f, 1f)); }            // last steps: straight in (the trough would turn Steer away)
            else Steer(to, walkSpeed);
        }

        private void ArriveAtFeeder()
        {
            feeding = true;
            nextFeedAt = Time.time + feeder.RandomFeedInterval();
            Go(State.Eat, feeder.RandomFeedTime());                     // Eat ends in StartWander: away from the trough, then lie down (pigs) / Rest
            afterFeed = true;
            Play(clips.graze.Length > 0 ? GrazeState() : "Locomotion", 0.2f, false);
            PlayFeedSound();
        }

        private void TickFeeding()
        {
            if (feeder != null) Face(feeder.transform.position);
            if (Time.time >= nextEatSound && (audioSource == null || !audioSource.isPlaying)) PlayFeedSound();
        }

        private void PlayFeedSound()
        {
            var c = feeder != null ? feeder.eatSound : null;
            if (c != null) { PlayRandom(c); nextEatSound = Time.time + c.length + feeder.eatSoundGap; }
            else { PlayRandom(eatingSounds); nextEatSound = Time.time + 6f; }
        }

        private void LeaveFeeder()
        {
            if (feeder != null && feedSpot != null) feeder.Release(this);
            if (feeding && audioSource != null && audioSource.isPlaying) audioSource.Stop();   // the eating clip is long (~40 s): stop it on leaving
            feedSpot = null; feeding = false;
        }

        /// <summary> A herd mate went to eat: come too (a lying one gets up first). </summary>
        private void CallToFeed()
        {
            if (IsDead || feeder == null || feedSpot != null || state == State.ToFeeder || state == State.Eat || state == State.Flee || state == State.Chase) return;
            calledToFeed = true;
            nextFeedAt = state == State.Lie ? Time.time : Mathf.Min(nextFeedAt, Time.time + Random.Range(1f, 4f));   // lying: due once it is up
            if (state == State.Lie) { afterStand = AfterStand.Feed; GetUp(false); }
        }

        // ------------------------------------------------------------------ lying down / sleeping / waking (2026-11-03)

        private bool CanLie => clips.lieDown != null && HasAnimState("Lie Down") && HasAnimState("Stand Up");
        private bool CanSleep => clips.sleep != null && HasAnimState("Rest To Sleep") && HasAnimState("Sleep To Rest");
        /// <summary> Lying (resting or asleep). </summary>
        public bool IsLying => state == State.Lie;
        public bool IsAsleep => state == State.Lie && (posture == Posture.Sleeping || posture == Posture.ToSleep);

        /// <summary> Lie down here for Lying Time (Lie Down -> Rest; maybe Rest To Sleep -> Sleep later). The herd comes over. </summary>
        private void LieDown()
        {
            if (!CanLie) { Rest(false); return; }
            joinLieAt = -1f;
            Go(State.Lie, Random.Range(Mathf.Min(lyingTime.x, lyingTime.y), Mathf.Max(lyingTime.x, lyingTime.y)));
            posture = Posture.GettingDown; postureUntil = Time.time + Len(clips.lieDown, 1.5f);
            sleepAt = CanSleep && Random.value < sleepChance ? postureUntil + Random.Range(restBeforeSleep.x, restBeforeSleep.y) : float.MaxValue;
            Play("Lie Down");
            if (herd && herdLiesTogether)
                foreach (var m in All)
                    if (IsMate(m) && m.joinLieAt < 0f && (m.state == State.Idle || m.state == State.Graze || m.state == State.Special || (m.state == State.Wander && !m.lieOnArrive)))
                    { m.joinLieAt = Time.time + Mathf.Max(0f, herdJoinDelay) + Random.Range(0f, 3f); m.joinLieNear = transform.position; }
        }

        /// <summary> Walk to a spot 1-2 m from p and lie down there. </summary>
        private void GoLieNear(Vector3 p)
        {
            joinLieAt = -1f;
            var o = Random.insideUnitCircle; if (o.sqrMagnitude < 0.01f) o = Vector2.right;
            var spot = p + new Vector3(o.x, 0f, o.y).normalized * Random.Range(1f, 2f);
            spot.y = GroundY(spot, transform.position.y);
            float d = Flat(spot - transform.position).magnitude;
            if (d < 0.8f || !CanLie) { LieDown(); return; }
            dest = spot; Go(State.Wander, d / Mathf.Max(0.1f, walkSpeed) + 6f); lieOnArrive = true;
        }

        private void TickLie()
        {
            if (Time.time < postureUntil) return;
            switch (posture)
            {
                case Posture.GettingDown: case Posture.ToRest: posture = Posture.Resting; break;   // the controller runs on into Rest
                case Posture.ToSleep: posture = Posture.Sleeping; break;
                case Posture.StandingUp: FinishStanding(); return;
            }
            if (Time.time >= stateUntil) { GetUp(false); return; }
            if (posture == Posture.Resting && Time.time >= sleepAt)
            {
                sleepAt = float.MaxValue; posture = Posture.ToSleep; postureUntil = Time.time + Len(clips.restToSleep, 0.7f); Play("Rest To Sleep");
            }
        }

        /// <summary> Get up. Gentle: a sleeper goes to Rest first. Quick (loud noise): straight to its feet. </summary>
        private void GetUp(bool quick)
        {
            if (state != State.Lie) return;
            if (!quick && (posture == Posture.Sleeping || posture == Posture.ToSleep))
            {
                posture = Posture.ToRest; postureUntil = Time.time + Len(clips.sleepToRest, 0.7f); stateUntil = Time.time; Play("Sleep To Rest"); return;
            }
            if (posture == Posture.StandingUp) return;
            posture = Posture.StandingUp; postureUntil = Time.time + Len(clips.standUp, 1.2f) * (quick ? 0.7f : 1f);
            Play("Stand Up", quick ? 0.1f : 0.25f);
        }

        private void FinishStanding()
        {
            var next = afterStand; afterStand = AfterStand.Wander;
            var from = noiseThreat; noiseThreat = null;
            switch (next)
            {
                case AfterStand.Flee: if (from != null) { Scared(from); return; } Go(State.Idle, Random.Range(8f, 15f)); return;
                case AfterStand.Alert: Go(State.Idle, Random.Range(8f, 15f)); return;           // up and listening, then Rest (lies again by chance)
                default: StartWander(); return;                                                   // Feed: nextFeedAt is due, so this walks to the trough
            }
        }

        /// <summary> Noise.Heard: wakes a lying animal. Quiet = a sleeper goes to Rest (and stays down); loud = up at once (fleeing a gunshot / explosion). </summary>
        private void OnNoise(NoiseEvent e)
        {
            if (e.Kind == NoiseKind.Whistle && companion != null && e.Source != null) companion.HeardWhistle(e.Source.transform);   // a DogCompanion decides (trust / owner)
            else if (e.Kind == NoiseKind.Whistle && answersWhistle) HeardWhistle(e);   // 2026-11-05 (a lying dog also gets up below / in HeardWhistle)
            if (state != State.Lie || e.Kind == NoiseKind.Ambient || e.Radius <= 0f) return;
            if (e.Source != null && (e.Source.transform.IsChildOf(transform) || e.Source.GetComponentInParent<AnimalBrain>() != null)) return;   // animals' own calls
            float d = Vector3.Distance(e.Position, transform.position);
            if (d > e.Radius) return;
            float loud = Noise.AlertFor(e.Kind).max * (1f - d / e.Radius);
            if (loud < quietNoise) return;
            if (loud >= loudNoise)
            {
                bool bang = e.Kind == NoiseKind.Gunshot || e.Kind == NoiseKind.Explosion || e.Kind == NoiseKind.Firecracker || e.Kind == NoiseKind.Fireworks;
                noiseThreat = bang && e.Source != null ? e.Source.transform : null;
                afterStand = noiseThreat != null ? AfterStand.Flee : AfterStand.Alert;
                GetUp(true);
                return;
            }
            if (posture == Posture.Sleeping || posture == Posture.ToSleep)
            {
                posture = Posture.ToRest; postureUntil = Time.time + Len(clips.sleepToRest, 0.7f); Play("Sleep To Rest");
                sleepAt = CanSleep && sleepChance > 0f ? Time.time + Random.Range(30f, 90f) : float.MaxValue;   // may doze off again
                stateUntil = Mathf.Max(stateUntil, Time.time + Random.Range(20f, 60f));
            }
        }

        // ------------------------------------------------------------------ whistle (2026-11-05)

        private void HeardWhistle(NoiseEvent e)
        {
            if (state == State.Dead || e.Source == null || e.Source.transform.IsChildOf(transform)) return;
            if (Vector3.Distance(e.Position, transform.position) > whistleHearRange) return;
            Wake();
            if (state == State.Chase && target != null && target != e.Source.transform && !IsWhistleFriend(target)) return;   // busy fighting someone else
            calledBy = e.Source.transform;
            calledUntil = Time.time + whistleGiveUp;
            if (friendlyToWhistler) whistleFriends.Add(calledBy);
            if (state == State.Chase && target == calledBy) { target = null; Rest(); }
            if (state == State.Lie) { afterStand = AfterStand.Alert; GetUp(true); }                  // up, then Update sends it over
        }

        private void TickCalled()
        {
            if (calledBy == null || !Alive(calledBy) || Time.time >= calledUntil) { calledBy = null; Rest(); return; }
            float d = Flat(calledBy.position - transform.position).magnitude;
            if (d <= whistleStopDistance) { Face(calledBy.position); calledBy = null; Go(State.Idle, Random.Range(6f, 12f)); return; }
            Steer(calledBy.position, d > 8f ? runSpeed : walkSpeed);
        }

        // ------------------------------------------------------------------ outside control (DogCompanion, 2026-11-05)

        /// <summary> Walk / run to a point and stop Stop At metres short (DogCompanion: heel, scout, fetch, come). </summary>
        public void ControlMove(Vector3 to, bool run, float stopAt = 1f)
        {
            if (state == State.Dead) return;
            Wake();
            ctrlTo = to; ctrlRun = run; ctrlStop = Mathf.Max(0.3f, stopAt); ctrlStill = false; ctrlFace = null;
            if (state == State.Lie) { afterStand = AfterStand.Alert; GetUp(true); return; }
            if (state != State.Controlled) Go(State.Controlled);
        }

        /// <summary> Stand still (sit / stay), optionally facing a point (a threat it points at). </summary>
        public void ControlStay(Vector3? face = null)
        {
            if (state == State.Dead || state == State.Lie) return;
            Wake();
            ctrlStill = true; ctrlFace = face;
            if (state != State.Controlled) Go(State.Controlled);
        }

        /// <summary> Lie down when the controller has the states (sit / rest), else stand still. </summary>
        public void ControlLie() { if (state == State.Dead || state == State.Lie) return; Wake(); if (CanLie) LieDown(); else ControlStay(); }

        /// <summary> Back to its own brain (wild again, or wander mode). </summary>
        public void ReleaseControl() { if (state == State.Controlled) Rest(); }

        /// <summary> Plays an Animator state by name when the controller has it ("Graze", "Special 1" howl...). </summary>
        public bool PlayCue(string stateName) { if (state == State.Dead || !HasAnimState(stateName)) return false; Wake(); Play(stateName); return true; }

        /// <summary> Stops a chase / retaliation (bopped on the nose, calmed). </summary>
        public void CalmDown() { retaliateUntil = 0f; threat = null; if (state == State.Chase || state == State.Attack) { target = null; Rest(); } }

        /// <summary> Bite whoever this is now (a wild dog snapping at a failed pet). </summary>
        public void SnapAt(Transform t) { if (state != State.Dead && t != null) StartChase(t); }

        public bool ControlArrived => state == State.Controlled && (ctrlStill || Reached(ctrlTo, ctrlStop + 0.2f));

        private void TickControlled()
        {
            if (ctrlStill) { Move(0f); if (ctrlFace.HasValue) Face(ctrlFace.Value); return; }
            if (Reached(ctrlTo, ctrlStop)) { Move(0f); if (ctrlFace.HasValue) Face(ctrlFace.Value); return; }
            float d = Flat(ctrlTo - transform.position).magnitude;
            Steer(ctrlTo, ctrlRun || d > 8f ? runSpeed : walkSpeed);
        }

        /// <summary> Someone whose whistle it answered, or a member of their squad. </summary>
        private bool IsWhistleFriend(Transform t)
        {
            if (t == null || whistleFriends.Count == 0) return false;
            whistleFriends.RemoveWhere(f => f == null);
            if (whistleFriends.Contains(t)) return true;
            return false;
        }

        // ------------------------------------------------------------------ herd

        private bool IsMate(AnimalBrain m) => m != null && m != this && herd && m.herd && !m.IsDead && m.species == species
                                              && (m.transform.position - transform.position).sqrMagnitude <= herdRange * herdRange;

        /// <summary> Middle of the herd mates in range (not counting this one). False = none. </summary>
        private bool HerdCenter(out Vector3 c)
        {
            c = Vector3.zero; int n = 0;
            foreach (var m in All) if (IsMate(m)) { c += m.transform.position; n++; }
            if (n == 0) { c = transform.position; return false; }
            c /= n; return true;
        }

        private AnimalBrain NearestMate(bool lyingOnly)
        {
            AnimalBrain best = null; float bd = float.MaxValue;
            foreach (var m in All)
            {
                if (!IsMate(m) || (lyingOnly && !m.IsLying)) continue;
                float d = (m.transform.position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = m; }
            }
            return best;
        }

        // ------------------------------------------------------------------ audio only on screen

        private void TickAudioVisibility()
        {
            if ((!muteWhenOffscreen && !pauseWhenOffscreen) || Time.time < nextVis) return;   // 2026-11-05: the check also feeds the off-screen pause
            nextVis = Time.time + 0.25f;
            onScreenNow = OnScreen();
            if (!muteWhenOffscreen || audioSource == null) return;
            bool mute = !onScreenNow;
            if (audioSource.mute != mute) audioSource.mute = mute;
        }

        private static bool IsCalmState(State s) =>
            s == State.Idle || s == State.Graze || s == State.Special || s == State.Wander || s == State.Eat || s == State.Lie || s == State.ToFeeder;

        private void SetPaused(bool p) { pausedOff = p; if (animator != null) animator.enabled = !p; }

        /// <summary> Back from the off-screen pause right away (something happened to it). </summary>
        private void Wake() { if (pausedOff) SetPaused(false); }

        /// <summary> Any renderer inside the main camera's view (fallback: Renderer.isVisible). No renderers = treated as on screen. </summary>
        private bool OnScreen()
        {
            if (rends == null || rends.Length == 0) return true;
            var cam = Camera.main;
            if (cam != null)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, camPlanes);
                foreach (var r in rends) if (r != null && r.enabled && r.gameObject.activeInHierarchy && GeometryUtility.TestPlanesAABB(camPlanes, r.bounds)) return true;
                return false;
            }
            foreach (var r in rends) if (r != null && r.isVisible) return true;
            return false;
        }

        // ------------------------------------------------------------------ flying (birds)

        private void StartFly(Transform from)
        {
            var away = Flat(transform.position - from.position); if (away.sqrMagnitude < 0.01f) away = transform.forward;
            away = Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * away.normalized;
            flyFrom = transform.position; flyTo = transform.position + away * Random.Range(flyDistance.x, flyDistance.y);
            flyTo.y = GroundY(flyTo, flyFrom.y);
            flyPhase = 0; flyPhaseAt = Time.time + Len(clips.takeOff, 1f) * 0.5f;
            Go(State.Fly, 30f); Play("Take Off");
        }

        private void TickFly()
        {
            Vector3 p = transform.position;
            Vector3 flat = Flat(flyTo - p); float dist = flat.magnitude;
            if (flyPhase == 0) { if (Time.time >= flyPhaseAt) { flyPhase = 1; Play("Fly"); } else return; }
            float cruise = Mathf.Max(flyFrom.y, flyTo.y) + flyHeight;
            if (flyPhase == 1 && dist < flyHeight * 1.5f) { flyPhase = 2; Play("Glide"); }
            float wantY = flyPhase == 1 ? cruise : Mathf.Lerp(flyTo.y, cruise, Mathf.Clamp01(dist / (flyHeight * 1.5f)));
            Vector3 step = flat.normalized * flySpeed * Time.deltaTime;
            if (step.magnitude > dist) step = flat;
            p += step; p.y = Mathf.MoveTowards(p.y, wantY, flySpeed * 0.7f * Time.deltaTime);
            transform.position = p; if (flat.sqrMagnitude > 0.01f) Face(flyTo);
            if (flyPhase == 2 && dist < 0.3f && p.y - flyTo.y < 0.15f)
            {
                transform.position = flyTo; home = flyTo; threat = null;
                Go(State.Hit, Len(clips.land, 0.7f)); Play("Land");   // Hit = "busy, then rest"
            }
            if (Time.time >= stateUntil) { transform.position = new Vector3(p.x, GroundY(p, p.y), p.z); Rest(); }
        }

        // ------------------------------------------------------------------ hurt / death

        private void Hurt(float amount, HitInfo hit)
        {
            if (state == State.Dead) return;
            Wake();
            if (companion != null) companion.PlayHurtSound(); else PlayRandom(hurtSounds);
            var byH = hit.Attacker != null ? DamageReceivers.Of(hit.Attacker) : null; var by = hit.Attacker != null ? (byH != null ? byH.transform : hit.Attacker) : null;
            bool fight = by != null && (temperament == AnimalTemperament.Defensive || temperament == AnimalTemperament.Aggressive);
            if (fight) { threat = by; retaliateUntil = Time.time + retaliateTime; StartChase(by); return; }
            if (by != null) { Scared(by); if (state == State.Fly) return; }
            if (clips.hit != null && state != State.Flee) { Go(State.Hit, Len(clips.hit, 0.6f)); Play("Hit"); }
        }

        private void Died()
        {
            if (state == State.Dead) return;
            Wake();
            CancelInvoke(); LeaveFeeder(); state = State.Dead; speedNow = 0f; posture = Posture.Standing; joinLieAt = -1f;
            if (animator != null) { animator.SetFloat(HSpeed, 0f); Play("Death", 0.1f); }
            if (canFly) transform.position = new Vector3(transform.position.x, GroundY(transform.position, transform.position.y), transform.position.z);
        }

        // ------------------------------------------------------------------ movement helpers

        /// <summary> Walks / runs towards a point, steering round walls (Default layer). </summary>
        private void Steer(Vector3 to, float speed)
        {
            Vector3 dir = Flat(to - transform.position);
            if (dir.sqrMagnitude < 0.0001f) { Move(0f); return; }
            dir.Normalize();
            Vector3 eye = transform.position + Vector3.up * Mathf.Clamp(size * 0.3f, 0.2f, 0.8f);
            float look = Mathf.Max(1.2f, size * 0.8f + speed * 0.4f);
            if (Physics.Raycast(eye, dir, look, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 l = Quaternion.Euler(0f, -70f, 0f) * dir, r = Quaternion.Euler(0f, 70f, 0f) * dir;
                bool lb = Physics.Raycast(eye, l, look, obstacleMask, QueryTriggerInteraction.Ignore), rb = Physics.Raycast(eye, r, look, obstacleMask, QueryTriggerInteraction.Ignore);
                dir = !lb ? l : !rb ? r : -transform.forward;
                if (lb && rb && state == State.Wander) { Rest(); return; }
            }
            Face(transform.position + dir);
            float align = Mathf.Clamp01(Vector3.Dot(transform.forward, dir) * 0.5f + 0.5f);
            Move(speed * Mathf.Lerp(0.2f, 1f, align));
        }

        private void Move(float speed)
        {
            speedNow = Mathf.MoveTowards(speedNow, speed, Mathf.Max(walkSpeed, runSpeed) * 2.5f * Time.deltaTime);
            Vector3 p = transform.position + transform.forward * speedNow * Time.deltaTime;
            p.y = GroundY(p, p.y);
            transform.position = p;
            if (animator != null) animator.SetFloat(HSpeed, speedNow);
        }

        private void Face(Vector3 at)
        {
            Vector3 d = Flat(at - transform.position); if (d.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), turnSpeed * Time.deltaTime);
        }

        private float GroundY(Vector3 p, float fallback)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 1.5f, p.z), Vector3.down, out var g, 6f, groundMask, QueryTriggerInteraction.Ignore)) return g.point.y;
            return fallback;
        }

        private bool Reached(Vector3 p, float r) => Flat(p - transform.position).sqrMagnitude < r * r;
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        private static float Len(AnimationClip c, float fallback) => c != null && c.length > 0.05f ? c.length : fallback;
        private static bool Alive(Transform t) { var h = DamageReceivers.Of(t); return h != null && !h.IsDead; }

        private void Play(string stateName, float fade = 0.2f, bool sounds = true)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash(stateName);
            if (!animator.HasState(0, hash)) return;
            animator.CrossFadeInFixedTime(hash, fade, 0);
            if (!sounds || companion != null) return;                                         // the feeder plays its own eating sound

            if (stateName == "Graze" || stateName == "Graze 2") PlayRandom(eatingSounds);
            else if (stateName == "Death") PlayRandom(deathSounds);
            else if (stateName.StartsWith("Attack ", System.StringComparison.Ordinal)) PlayRandom(attackSounds);
            else if (stateName.StartsWith("Special ", System.StringComparison.Ordinal))
            {
                if (int.TryParse(stateName.Substring("Special ".Length), out int index) && index > 0 && specialSounds != null && index <= specialSounds.Length)
                    PlayRandom(specialSounds[index - 1]);
            }
        }

        private void ScheduleIdleSound()
        {
            float lo = Mathf.Min(idleSoundInterval.x, idleSoundInterval.y);
            float hi = Mathf.Max(idleSoundInterval.x, idleSoundInterval.y);
            nextIdleSound = Time.time + Random.Range(Mathf.Max(1f, lo), Mathf.Max(1f, hi));
        }

        private void TickIdleSound()
        {
            if (companion != null) return;   // 2026-11-10 Sarge (Sean): a dog's sounds come only from DogCompanion (rare passive call, alert growl, hurt)
        if (idleSounds == null || idleSounds.Length == 0 || Time.time < nextIdleSound) return;
            ScheduleIdleSound();
            if ((state == State.Idle || state == State.Graze || state == State.Special) && Random.value <= idleSoundChance && (audioSource == null || !audioSource.isPlaying))
                PlayRandom(idleSounds);
        }

        private void PlayRandom(AudioClip[] choices)
        {
            if (audioSource == null || choices == null || choices.Length == 0) return;
            var valid = choices.Where(c => c != null).ToArray();
            if (valid.Length > 0) audioSource.PlayOneShot(valid[Random.Range(0, valid.Length)]);
        }

        private void PlayRandom(AudioClip clip)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 h = Application.isPlaying ? home : transform.position;
            Gizmos.color = Color.green; Gizmos.DrawWireSphere(h, wanderRadius);
            if (fearsPredators && diet == AnimalDiet.Herbivore) { Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, predatorRadius); }
            if (avoidsPeople) { Gizmos.color = new Color(1f, 0.5f, 0f); Gizmos.DrawWireSphere(transform.position, peopleRadius); }
            if (temperament == AnimalTemperament.Aggressive) { Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, aggroRadius); }
        }
    }
}
