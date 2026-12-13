// ParadiZe port (Claude 2026-11-30, Sean: "yes" to porting the full DogCompanion) of the ZTopia DogCompanion from
// Salvage\ZTopia_Salvage_2026-11-24.zip. Same script GUID, so the German Shepherd prefabs keep their saved settings.
// Differences from ZTopia:
//  - The dog keeps its AnimalBrain (+ CharacterHealth). DogCompanion drives it through the brain's Controlled state
//    (ControlMove / ControlStay / ControlLie / ReleaseControl) instead of ZTopia's DogCompanion.Brain.cs.
//  - No 4-button interaction card in ParadiZe yet, so the Interact button (X / Button West) does it all (PlayerWhistle reads it):
//      wild dog : X = calm it (trust up, aggressiveness down) and, once Trust >= Tame Trust, try to pet it (roll) = tamed
//                 double tap X = throw food (trust up fastest)
//      tamed    : X = Stay (sit / lie down) <-> Follow;  double tap X = treat (or a pet when no Treat Object)
//      anywhere : double tap X with nothing interactable and no dog in reach = whistle; a tamed dog comes back and follows,
//                 a wild dog comes over if it trusts you enough.
//    The other ZTopia orders (heel, wander, scout, fetch, quiet, bop, call over) are public methods (Order...) and right-click
//    menu items on the component, ready for a squad command menu.
//  - Owner = a Malbers character (MAnimal.MainAnimal when Tamed is ticked with no Owner). Friends = owner + owner's SquadManager squad.
//  - Health stays on CharacterHealth (ZTopia moved dog health into DogCompanion).
// Original ZTopia header (2026-11-05, from Sean's 2026-11-02 dog notes) in short: tamed dogs follow by default, run back when infected
// get within Infected Too Close, scout and sniff for threats (untrained bark / whine, trained growl and point), fetch raises training,
// a wild dog near a calm uninfected survivor slowly trusts them more.
using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.Animals
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Animals/Dog Companion")]
    public class DogCompanion : MonoBehaviour
    {
        public enum Mode { Wild, Follow, Heel, Sit, Wander, Scout, Fetch, Come, Food }

        public static readonly System.Collections.Generic.List<DogCompanion> All = new System.Collections.Generic.List<DogCompanion>();

        [Header("Bond")]
        [Tooltip("Tamed + owned. Ticked = starts at full trust and follows its Owner (blank Owner = the player). Unticked = a wild dog you have to tame.")]
        public bool tamed = false;
        [Tooltip("Whose dog it is (set when tamed). Their squad mates are friends too.")]
        public Transform owner;
        [Range(0f, 100f)] public float trust = 20f;
        [Range(0f, 100f)] public float aggressiveness = 50f;
        [Tooltip("0-100. Trained (50+) dogs growl and point instead of barking. Fetch and treats raise it.")]
        [Range(0f, 100f)] public float training = 20f;
        [Tooltip("Trust needed before a pet can tame it (plus the pet roll).")]
        public float tameTrust = 35f;
        [Tooltip("Aggressiveness over this = the dog is aggressive (may snap at a failed pet).")]
        public float aggressiveAbove = 60f;

        [Header("Following")]
        public float followDistance = 3f;
        public float heelDistance = 1.3f;
        [Tooltip("Wander mode: stays within this many metres of you.")]
        public float wanderRadius = 8f;
        [Tooltip("Runs back to you when an infected gets this close to it.")]
        public float infectedTooClose = 6f;
        [Tooltip("Infected within this many metres of you = combat (single X then picks Heel while you move).")]
        public float combatRadius = 15f;

        [Header("Scouting")]
        public float scoutAhead = 12f;
        public float sniffRadius = 15f;
        public float scoutTime = 10f;

        [Header("Whistle")]
        [Tooltip("Answers a whistle (PlayerWhistle): tamed = comes back to a friend and follows; wild = comes over if it trusts them.")]
        public bool answersWhistle = true;
        public float whistleHearRange = 45f;

        [Header("Sounds")]
        [Tooltip("Empty = the AnimalBrain's Special / Idle sounds.")] public AudioClip[] barkSounds = new AudioClip[0];
        [Tooltip("Empty = the AnimalBrain's Attack sounds.")] public AudioClip[] growlSounds = new AudioClip[0];
        public AudioClip[] whineSounds = new AudioClip[0];
        [Tooltip("Noise radius of a bark (wakes / scares animals).")]
        public float barkNoise = 22f;
        [Tooltip("Kept from ZTopia (old threat-bark gap). Alerts now use Alert Cooldown.")]
        public Vector2 barkInterval = new Vector2(8f, 16f);
        [Tooltip("Never two dog sounds closer than this (s), and none while one is still playing.")]
        public float minSoundGap = 2f;
        [Range(0f, 1f)] public float soundVolume = 0.25f;
        [Tooltip("With no reason a dog makes a sound only this rarely (random wait in this range, s).")]
        public Vector2 passiveSoundInterval = new Vector2(240f, 360f);
        [Tooltip("Turns to face a newly detected infected this long (s) and growls or barks, then waits a cooldown; the same infected is ignored for Alert Same Target (s).")]
        public float alertFaceSeconds = 2.5f;
        public Vector2 alertCooldown = new Vector2(20f, 40f);
        public float alertSameTarget = 90f;
        public bool debugLog = false;

        [Header("Treat (double tap X on a dog)")]
        [Tooltip("Optional: a disabled child object thrown as the treat (enabled, tossed in an arc, disabled again). Empty = a child named 'Treat Pellet', else a plain pet.")]
        public GameObject treatObject;
        public float treatThrowDistance = 2f;
        public float treatFlightTime = 0.55f, treatArcHeight = 1.1f;
        public float treatEatTime = 1f;
        public float armSwingTime = 0.4f, armSwingAngle = 100f;
        public const string TreatName = "Treat Pellet";

        [Header("Live (read only)")]
        [SerializeField] private Mode mode = Mode.Wild;
        public Mode Current => mode;

        private AnimalBrain brain;
        private CharacterHealth health;
        private AudioSource audioSrc;
        private float modeUntil, quietUntil, nextTrustTick, pointUntil, lastBopAt = -10f, nextSoundAt;
        private float nextPassiveAt, nextAlertAt, alertUntil, lastAlertedAt = -999f; private InfectedBehavior alertTarget, lastAlerted;
        private Transform threat; private Vector3 spot; private Rigidbody stick; private bool carrying, hadOwner;
        private int treatPhase; private float treatT, treatEatUntil, treatGiveUp, swingT = -1f; private Vector3 treatFrom, treatTo; private Transform treatHome, thrower, throwArm;

        public bool IsDead => health != null ? health.IsDead : brain != null && brain.IsDead;
        public bool InCombat => FindInfected(owner != null ? owner.position : transform.position, combatRadius) != null;
        private AnimalBrain.State BrainState => brain != null ? brain.Current : AnimalBrain.State.Idle;
        private bool PausedOffscreen => brain != null && brain.PausedOffscreen;

        private void Reset() => AutoWire();
        private void OnValidate() => AutoWire();
        private void AutoWire() { if (treatObject == null) { var t = transform.Find(TreatName); if (t != null) treatObject = t.gameObject; } }

        private void Awake()
        {
            brain = GetComponent<AnimalBrain>(); health = GetComponent<CharacterHealth>();
            audioSrc = brain != null && brain.audioSource != null ? brain.audioSource : GetComponent<AudioSource>();
            if (tamed) mode = Mode.Follow;
            AutoWire(); ScheduleDogSound();
        }
        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }
        private void Start()
        {
            if (tamed) { trust = 100f; aggressiveness = Mathf.Min(aggressiveness, aggressiveAbove - 1f); if (owner == null) owner = FindPlayerOwner(); hadOwner = owner != null; }
        }

        private static Transform FindPlayerOwner() { var p = MAnimal.MainAnimal; return p != null ? p.transform : null; }

        private void Update()
        {
            if (IsDead) { if (tamed) { tamed = false; owner = null; } return; }
            TickCompanion();
            TickAlert();
            TickPassiveSound();
            TickTreat();
        }

        // ------------------------------------------------------------------ the Interact button (PlayerWhistle calls these)

        /// <summary> Single tap X near the dog. </summary>
        public void Interact(Transform who)
        {
            if (who == null || IsDead) return;
            if (!tamed) { Calm(); TryPet(who); return; }
            if (mode == Mode.Sit) { SetMode(Mode.Follow); Log("follow"); return; }
            if (InCombat && who.GetComponent<MAnimal>() is MAnimal m && m.MovementAxis.sqrMagnitude > 0.01f) { SetMode(Mode.Heel); Log("heel"); return; }
            OrderStay();
        }

        /// <summary> Double tap X near the dog: a treat (tamed) or food thrown in front of you (wild). </summary>
        public void DoubleTap(Transform who)
        {
            if (who == null || IsDead) return;
            if (tamed) { if (treatObject != null && treatPhase == 0) StartTreat(who); else Pet(who, true); return; }
            trust = Mathf.Min(100f, trust + 15f); aggressiveness = Mathf.Max(0f, aggressiveness - 5f);
            if (treatObject != null && treatPhase == 0) StartTreat(who);
            spot = who.position + who.forward * 2f;
            SetMode(Mode.Food, 6f);
            Log($"food thrown by {who.name}: trust {trust:0}, aggressiveness {aggressiveness:0}");
        }

        // ------------------------------------------------------------------ orders (public for a future command menu)

        [ContextMenu("Order/Follow")] public void OrderFollow() { if (tamed) SetMode(Mode.Follow); }
        [ContextMenu("Order/Heel")] public void OrderHeel() { if (tamed) SetMode(Mode.Heel); }
        [ContextMenu("Order/Stay (sit)")] public void OrderStay() { if (tamed) { SetMode(Mode.Sit); Log("stay"); } }
        [ContextMenu("Order/Wander")] public void OrderWander() { if (tamed) SetMode(Mode.Wander); }
        [ContextMenu("Order/Quiet")] public void OrderQuiet() { quietUntil = Time.time + 30f; if (mode == Mode.Scout) SetMode(Mode.Follow); Log("quiet"); }
        [ContextMenu("Order/Scout ahead")] public void OrderScout() { if (tamed && owner != null) StartScout(owner); }
        [ContextMenu("Order/Fetch")] public void OrderFetch() { if (tamed && owner != null) ThrowFetch(owner); }

        /// <summary> Wild: calm it (Aggressiveness down, Trust up). </summary>
        public void Calm()
        {
            aggressiveness = Mathf.Max(0f, aggressiveness - 10f); trust = Mathf.Min(100f, trust + 5f);
            if (brain != null) brain.CalmDown(); Log($"calmed: trust {trust:0}, aggressiveness {aggressiveness:0}");
        }

        /// <summary> Wild: bop its nose (stops an aggressive dog snapping; a calm dog trusts you less). </summary>
        public void Bop()
        {
            bool snapping = aggressiveness >= aggressiveAbove || Time.time - lastBopAt < 3f;
            if (snapping) { aggressiveness = Mathf.Max(0f, aggressiveness - 20f); trust = Mathf.Max(0f, trust - 5f); if (brain != null) brain.CalmDown(); }
            else trust = Mathf.Max(0f, trust - 10f);
            lastBopAt = Time.time; Play(whineSounds);
        }

        /// <summary> Wild: pet attempt (chance from Trust vs Aggressiveness), needs Tame Trust. Success = tamed. </summary>
        public bool TryPet(Transform who)
        {
            if (trust < tameTrust) { Log($"not trusting enough yet: trust {trust:0}/{tameTrust:0}"); return false; }
            float chance = Mathf.Clamp01((trust - aggressiveness * 0.5f + 30f) / 100f);
            bool ok = Random.value < chance;
            if (ok) { trust = Mathf.Min(100f, trust + 10f); Tame(who); }
            else
            {
                aggressiveness = Mathf.Min(100f, aggressiveness + 5f); Play(Growls);
                if (aggressiveness >= aggressiveAbove && Random.value < 0.5f && brain != null) brain.SnapAt(who);
            }
            Log($"pet {(ok ? "worked - tamed" : "refused")} (chance {chance:P0}): trust {trust:0}, aggressiveness {aggressiveness:0}");
            return ok;
        }

        /// <summary> Wild: comes if Trust beats half its Aggressiveness. Tamed: always comes. </summary>
        public void CallOver(Transform who)
        {
            if (who == null) return;
            if (!tamed && trust < aggressiveness * 0.5f) { Play(Growls); Log("won't come (trust too low)"); return; }
            spot = who.position; threat = who;
            SetMode(Mode.Come, 20f);
            Log($"coming to {who.name}");
        }

        public void Tame(Transform who)
        {
            tamed = true; owner = who; hadOwner = who != null; aggressiveness = Mathf.Min(aggressiveness, aggressiveAbove - 1f);
            SetMode(Mode.Follow);
        }

        /// <summary> A whistle (Noise, NoiseKind.Whistle; the AnimalBrain forwards it here). </summary>
        public void HeardWhistle(Transform who)
        {
            if (!answersWhistle || IsDead || who == null || who.IsChildOf(transform)) return;
            if (tamed && !IsFriend(who)) return;                                                      // a stranger's whistle
            if (Vector3.Distance(who.position, transform.position) > whistleHearRange) return;
            if (tamed) { spot = who.position; threat = who; SetMode(Mode.Come, 20f); Log("whistled back"); }
            else CallOver(who);
        }

        /// <summary> The owner, or someone in the owner's squad. </summary>
        public bool IsFriend(Transform t)
        {
            if (!tamed || owner == null || t == null) return false;
            if (t == owner || t.IsChildOf(owner)) return true;
            var m = t.GetComponentInParent<MAnimal>(); var o = owner.GetComponentInParent<MAnimal>();
            if (m == null || o == null) return false;
            foreach (var sq in ParadiZe.Squad.SquadManager.All) if (sq != null && sq.Has(m) && sq.Has(o)) return true;
            return false;
        }

        // ------------------------------------------------------------------ tamed

        private void Pet(Transform who, bool treat)
        {
            trust = Mathf.Min(100f, trust + (treat ? 5f : 2f));
            if (treat) training = Mathf.Min(100f, training + 1f);
            if (brain != null) brain.ControlStay(who.position);
            modeUntil = Time.time + 2f;
            Log((treat ? "treat" : "pet") + $": trust {trust:0}");
        }

        private void StartScout(Transform who)
        {
            spot = who.position + who.forward * scoutAhead;
            threat = null; pointUntil = 0f;
            SetMode(Mode.Scout, scoutTime);
            Log("scouting ahead");
        }

        private void ThrowFetch(Transform who)
        {
            if (stick == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "Fetch Stick";
                go.transform.localScale = new Vector3(0.05f, 0.05f, 0.45f);
                var r = go.GetComponent<Renderer>(); if (r != null) r.material.color = new Color(0.45f, 0.3f, 0.15f);
                stick = go.AddComponent<Rigidbody>(); stick.mass = 0.3f;
            }
            stick.transform.SetParent(null); stick.isKinematic = false; carrying = false;
            foreach (var c in stick.GetComponents<Collider>()) c.enabled = true;
            stick.transform.position = who.position + who.forward * 0.6f + Vector3.up * 1.5f;
            stick.linearVelocity = who.forward * 9f + Vector3.up * 3f;
            SetMode(Mode.Fetch, 20f);
            Log("fetch!");
        }

        // ------------------------------------------------------------------ tick

        private void TickCompanion()
        {
            if (brain == null) return;
            if (!tamed) { TickWild(); return; }
            if (owner == null && !hadOwner) { owner = FindPlayerOwner(); if (owner == null) return; hadOwner = true; SetMode(Mode.Follow); }   // Inspector-tamed: waits for the player
            if (owner == null || (DamageReceivers.Of(owner) is IDamageReceiver oh && oh.IsDead)) { tamed = false; owner = null; SetMode(Mode.Wild); return; }

            var close = FindInfected(transform.position, infectedTooClose);
            if (close != null && mode != Mode.Heel && mode != Mode.Follow && mode != Mode.Come && mode != Mode.Sit) { SetMode(Mode.Follow); Log("infected too close - back to you"); }

            Vector3 o = owner.position;
            switch (mode)
            {
                case Mode.Follow: case Mode.Heel:
                    if (Time.time < modeUntil) break;                                       // a pet / treat holds it a moment
                    float stop = mode == Mode.Heel ? heelDistance : followDistance;
                    if ((transform.position - o).sqrMagnitude > stop * stop * 1.5f) brain.ControlMove(o, (transform.position - o).magnitude > 8f, stop);
                    else brain.ControlStay(null);
                    break;
                case Mode.Sit:                                                              // stays where it was told (lies down if it can)
                    if (Time.time < modeUntil) break;
                    if (BrainState != AnimalBrain.State.Lie) { if (BrainState == AnimalBrain.State.Controlled && brain.ControlArrived) brain.ControlLie(); else brain.ControlStay(null); }
                    break;
                case Mode.Wander:
                    if ((transform.position - o).sqrMagnitude > wanderRadius * wanderRadius) brain.ControlMove(o, false, wanderRadius * 0.5f);
                    else if (BrainState == AnimalBrain.State.Controlled && brain.ControlArrived) brain.ReleaseControl();
                    break;
                case Mode.Come: case Mode.Food: TickCome(); break;
                case Mode.Scout: TickScout(); break;
                case Mode.Fetch: TickFetch(); break;
            }
        }

        private void TickWild()
        {
            if (mode == Mode.Come || mode == Mode.Food) { TickCome(); return; }
            if (Time.time < nextTrustTick) return;
            nextTrustTick = Time.time + 1f;
            if (MAnimal.Animals == null) return;
            // a calm, uninfected person near it: it slowly warms up to them
            foreach (var a in MAnimal.Animals)
            {
                if (a == null || a.GetComponent<AnimalBrain>() != null || a.GetComponentInParent<InfectedBehavior>() != null) continue;
                if ((a.transform.position - transform.position).sqrMagnitude > 10f * 10f) continue;
                if (DamageReceivers.Of(a.transform) is IDamageReceiver h && h.IsDead) continue;
                trust = Mathf.Min(50f, trust + 0.5f); aggressiveness = Mathf.Max(25f, aggressiveness - 0.3f);
                break;
            }
        }

        private void TickCome()
        {
            bool food = mode == Mode.Food;
            Vector3 to = food ? spot : (threat != null ? threat.position : spot);
            if (Time.time >= modeUntil) { SetMode(tamed ? Mode.Follow : Mode.Wild); return; }
            float near = food ? 0.8f : followDistance;
            if ((transform.position - to).sqrMagnitude > near * near)
                brain.ControlMove(to, !food && (tamed || trust > 60f), food ? 0.5f : followDistance);
            else if (food) { if (BrainState != AnimalBrain.State.Graze) brain.PlayCue("Graze"); }
            else SetMode(tamed ? Mode.Follow : Mode.Wild);
        }

        private void TickScout()
        {
            if (Time.time >= modeUntil && Time.time >= pointUntil) { SetMode(Mode.Follow); return; }
            if (threat == null)
            {
                var found = FindInfected(transform.position, sniffRadius);
                if (found != null) { threat = found.transform; pointUntil = Time.time + 4f; React(true); }
            }
            if (threat != null) { brain.ControlStay(threat.position); return; }               // points at it
            if ((transform.position - spot).sqrMagnitude > 1.5f) brain.ControlMove(spot, true, 1f);
            else { brain.ControlStay(null); if (Random.value < 0.01f) brain.PlayCue("Graze"); }   // sniffing around
        }

        private void TickFetch()
        {
            if (stick == null || owner == null || Time.time >= modeUntil) { SetMode(Mode.Follow); return; }
            if (!carrying)
            {
                if ((transform.position - stick.position).sqrMagnitude > 0.8f * 0.8f) { brain.ControlMove(stick.position, true, 0.5f); return; }
                carrying = true; stick.isKinematic = true; foreach (var c in stick.GetComponents<Collider>()) c.enabled = false;
                stick.transform.SetParent(transform, true); stick.transform.localPosition = new Vector3(0f, 0.55f, 0.55f); stick.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                return;
            }
            if ((transform.position - owner.position).sqrMagnitude > followDistance * followDistance) { brain.ControlMove(owner.position, true, followDistance * 0.7f); return; }
            DropStick();
            training = Mathf.Min(100f, training + 2f); trust = Mathf.Min(100f, trust + 1f);
            Log($"fetched: training {training:0}");
            SetMode(Mode.Follow);
        }

        private void TickPassiveSound()
        {
            if (Time.time < nextPassiveAt) return;
            ScheduleDogSound();
            if (IsDead || PausedOffscreen) return;
            Play(Random.value < 0.5f ? whineSounds : Barks);
        }
        private void ScheduleDogSound() { float lo = Mathf.Max(5f, Mathf.Min(passiveSoundInterval.x, passiveSoundInterval.y)), hi = Mathf.Max(lo, Mathf.Max(passiveSoundInterval.x, passiveSoundInterval.y)); nextPassiveAt = Time.time + Random.Range(lo, hi); }

        /// <summary> Pain: the whine (AnimalBrain calls it when the dog is hurt). </summary>
        public void PlayHurtSound() { Play(whineSounds); }

        /// <summary> A dog that detects an infected turns to face it and growls (or barks), then waits a cooldown. </summary>
        private void TickAlert()
        {
            if (brain == null || IsDead || PausedOffscreen) return;
            var st = BrainState;
            bool busy = st == AnimalBrain.State.Chase || st == AnimalBrain.State.Attack || st == AnimalBrain.State.Hit || st == AnimalBrain.State.Flee || st == AnimalBrain.State.Lie || st == AnimalBrain.State.Dead;
            if (alertTarget != null)
            {
                if (Time.time < alertUntil && !alertTarget.IsDead && !busy)
                {
                    brain.ControlStay(alertTarget.transform.position);                             // faces it
                    if (tamed && (mode == Mode.Follow || mode == Mode.Heel || mode == Mode.Sit) && modeUntil < alertUntil) modeUntil = alertUntil;
                    return;
                }
                alertTarget = null; if (!tamed && BrainState == AnimalBrain.State.Controlled && mode == Mode.Wild) brain.ReleaseControl();
            }
            if (busy || Time.time < nextAlertAt) return;
            if (mode == Mode.Scout || mode == Mode.Fetch || mode == Mode.Come || mode == Mode.Food) return;
            var inf = FindInfected(transform.position, sniffRadius); if (inf == null) return;
            if (inf == lastAlerted && Time.time < lastAlertedAt + alertSameTarget) { nextAlertAt = Time.time + 3f; return; }
            lastAlerted = inf; lastAlertedAt = Time.time; nextAlertAt = Time.time + Random.Range(Mathf.Min(alertCooldown.x, alertCooldown.y), Mathf.Max(alertCooldown.x, alertCooldown.y));
            alertTarget = inf; alertUntil = Time.time + Mathf.Max(0.5f, alertFaceSeconds);
            var growls = Growls;
            bool growl = growls != null && growls.Length > 0 && (training >= 50f || Time.time < quietUntil || Random.value < 0.6f);
            if (growl) { Play(growls); Noise.Emit(transform.position, NoiseKind.Animal, 4f, gameObject); }
            else { Play(Barks); Noise.Emit(transform.position, NoiseKind.Animal, barkNoise, gameObject); }
            Log("alert: infected " + inf.name + (growl ? " (growl)" : " (bark)"));
        }

        private void React(bool find)
        {
            if (training >= 50f || Time.time < quietUntil) { Play(Growls); Noise.Emit(transform.position, NoiseKind.Animal, 4f, gameObject); return; }
            if (Random.value < 0.75f) { Play(Barks); Noise.Emit(transform.position, NoiseKind.Animal, barkNoise, gameObject); }
            else Play(whineSounds);
            if (find) Log("found something");
        }

        // ------------------------------------------------------------------ helpers

        private AudioClip[] Barks => barkSounds != null && barkSounds.Length > 0 ? barkSounds : brain == null ? null : brain.specialSounds != null && brain.specialSounds.Length > 0 ? brain.specialSounds : brain.idleSounds;
        private AudioClip[] Growls => growlSounds != null && growlSounds.Length > 0 ? growlSounds : brain != null ? brain.attackSounds : null;

        private void SetMode(Mode m, float seconds = 0f)
        {
            mode = m; modeUntil = seconds > 0f ? Time.time + seconds : 0f;
            if ((m == Mode.Wild || m == Mode.Wander) && brain != null) brain.ReleaseControl();
            if (m != Mode.Fetch && carrying) DropStick();
        }

        private void DropStick()
        {
            if (stick == null) return;
            stick.transform.SetParent(null); stick.isKinematic = false; foreach (var c in stick.GetComponents<Collider>()) c.enabled = true; carrying = false;
        }

        private static InfectedBehavior FindInfected(Vector3 at, float radius)
        {
            InfectedBehavior best = null; float bestD = radius * radius;
            foreach (var i in InfectedBehavior.AllInfected)
            {
                if (i == null || !i.IsActiveInfected) continue;
                float d = (i.transform.position - at).sqrMagnitude;
                if (d < bestD) { best = i; bestD = d; }
            }
            return best;
        }

        private void Play(AudioClip[] set)
        {
            if (set == null || set.Length == 0) return;
            var c = set[Random.Range(0, set.Length)]; if (c == null) return;
            if (audioSrc == null) { audioSrc = gameObject.AddComponent<AudioSource>(); audioSrc.spatialBlend = 1f; audioSrc.playOnAwake = false; }
            if (Time.time < nextSoundAt) return;
            nextSoundAt = Time.time + Mathf.Max(Mathf.Max(0f, minSoundGap), c.length);
            audioSrc.PlayOneShot(c, soundVolume);
        }

        // ------------------------------------------------------------------ treat
        private void StartTreat(Transform who)
        {
            thrower = who; treatPhase = 1; treatT = 0f; swingT = 0f; treatGiveUp = Time.time + 12f;
            var a = who.GetComponentInChildren<Animator>(); throwArm = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            if (treatObject != null && treatHome == null) treatHome = treatObject.transform.parent;
        }

        private void LateUpdate()
        {
            if (swingT < 0f || throwArm == null || thrower == null) return;
            swingT += Time.deltaTime;
            float k = Mathf.Clamp01(swingT / Mathf.Max(0.05f, armSwingTime));
            float ang = Mathf.Sin(k * Mathf.PI) * armSwingAngle * (k < 0.5f ? 0.6f : 1f);
            throwArm.rotation = Quaternion.AngleAxis(-ang, thrower.right) * throwArm.rotation;
            if (swingT >= armSwingTime) swingT = -1f;
        }

        private void TickTreat()
        {
            if (treatPhase == 0 || treatObject == null) return;
            if (thrower == null || Time.time > treatGiveUp) { EndTreat(false); return; }
            var t = treatObject.transform;
            if (treatPhase == 1)
            {
                treatT += Time.deltaTime;
                if (treatT < armSwingTime * 0.5f) return;
                Vector3 hand = throwArm != null ? throwArm.position + thrower.forward * 0.5f : thrower.position + Vector3.up * 1.3f + thrower.forward * 0.4f;
                Vector3 end = thrower.position + thrower.forward * treatThrowDistance;
                if (Physics.Raycast(end + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) end = hit.point + Vector3.up * 0.05f;
                treatFrom = hand; treatTo = end; treatT = 0f; treatPhase = 2;
                if (treatHome == null) treatHome = t.parent;
                t.SetParent(null, true); t.position = hand; treatObject.SetActive(true);
                spot = end; threat = null; SetMode(Mode.Food, 15f);
            }
            else if (treatPhase == 2)
            {
                treatT += Time.deltaTime; float k = Mathf.Clamp01(treatT / Mathf.Max(0.1f, treatFlightTime));
                t.position = Vector3.Lerp(treatFrom, treatTo, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * treatArcHeight;
                if (k >= 1f) treatPhase = 3;
            }
            else if (treatPhase == 3)
            {
                Vector3 d = treatTo - transform.position; d.y = 0f;
                if (d.magnitude > 0.9f) return;
                treatPhase = 4; treatEatUntil = Time.time + Mathf.Max(0.1f, treatEatTime);
                brain.ControlStay(treatTo); brain.PlayCue("Graze");
            }
            else if (Time.time >= treatEatUntil) EndTreat(true);
        }

        private void EndTreat(bool eaten)
        {
            if (treatObject != null) { treatObject.SetActive(false); if (treatHome != null) { treatObject.transform.SetParent(treatHome, false); treatObject.transform.localPosition = Vector3.zero; } }
            treatPhase = 0; swingT = -1f;
            if (eaten && tamed) { trust = Mathf.Min(100f, trust + 5f); training = Mathf.Min(100f, training + 1f); Log($"treat eaten: trust {trust:0}"); }
            if (mode == Mode.Food) SetMode(tamed ? Mode.Follow : Mode.Wild);
        }

        private void Log(string s) { if (debugLog) Debug.Log($"[Dog] {name}: {s}", this); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();
    }
}
