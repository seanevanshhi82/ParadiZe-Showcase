// SwarmController (Sarge 2026-12-06, Sean: "Yes, build the 150-worm swarm test"; reference YouTube short HJas6mdFDqI).
// A swarm of wet flesh worms that flows like liquid toward the Player (the squad leader), creeps, then lunges.
//  - Drives a PRE-PLACED pool: every child of Worms Parent is one worm head (built by Tools/Sarge/Build Swarm Test).
//    Nothing is created at runtime; segment positions live in plain arrays.
//  - Each worm is a chain of 8-12 segments that follow the head (follow-the-leader) plus a sine-wave slither.
//  - Drawn with Graphics.RenderMeshInstanced (GPU instancing, 1 low-poly segment mesh + 1 instanced URP Lit material).
//  - Boids: seek (target + per-worm spread), separation, cohesion, alignment, wander, cheap raycast wall avoidance.
//    Heads stay on the ground (staggered ground rays) and climb props up to Max Climb Height.
//  - v6: pursuit drives the anchor (never held back), Min Pursuit Speed floor, Always Know Target.
//  - States: Idle (mill about home) / Investigate (a Noise) / Creep / Lunge (x Lunge Multiplier) / Recover.
//  - Hears ParadiZe.Animals.Noise (whistle, gunshots, footsteps, barks) and keeps its own last-seen memory.
//  - Catch stub: Catch Count+ worms on a survivor -> OnCatch(target) once, then damage over time through the existing
//    "ApplyDamage" SendMessage path (InfectedDamageReceiver -> Malbers Health). Release() / Scatter() are the hooks for
//    the later knockdown + pad-mash escape.
// 2026-12-06 v2 (Sean t941u / t942u): worms climb walls and pour over the top (per-worm Climb Chance), the mass gathers into
//    drifting clumps (merge / split) with worms stacked on top of each other and thin streams between, and a hard collision
//    constraint keeps every head and segment out of walls / obstacles (they only pass openings their thickness fits through).
// 2026-12-06 v3 (Sean t943u): smooth, continuous flow (no start-stop pulse, lunge cooldown instead of lunge/recover cycling,
//    eased swarm speed, smoothed per-worm targets and wall avoidance) and tighter, taller, separate mounds.
// 2026-12-06 v4 (Sean t944u): steering is an explicit blend of two goals - Formation (worm -> its lump, lumps -> swarm centre)
//    and Pursuit (toward the target) - with Max Spread (stragglers always rejoin) and a brief pursuit boost on lunges.
//    Segments per worm may now go down to 6 (Swarm Test uses 7).
using System;
using ParadiZe.Animals;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public class SwarmController : MonoBehaviour
{
    public enum SwarmState { Idle, Investigate, Creep, Lunge, Recover }
    [Serializable] public class TargetEvent : UnityEvent<Transform> { }

    [Header("Worm Body (pool pre-placed in the editor)")]
    [Tooltip("Parent of the worms. Every child is one worm head; add or remove children in the editor to change the worm count.")]
    public Transform wormsParent;
    [Tooltip("Points (segments) per worm. Fewer = faster to run but a less smooth body. Change Segment Spacing with it to keep the length.")]
    [Range(6, 12)] public int segmentsPerWorm = 7;
    [Tooltip("Gap between segments (m) for a size-1 worm. Worm length = (Segments - 1) x this. Higher = longer worms.")]
    public float segmentSpacing = 0.1125f;
    [Tooltip("Body thickness (radius, m) for a size-1 worm. Also used for wall push-out.")]
    public float wormRadius = 0.045f;
    [Tooltip("Random size range per worm. Scales length and thickness, and bigger worms crawl up to 10% faster.")]
    public Vector2 wormSizeRange = new Vector2(0.8f, 1.25f);

    [Header("Rendering (GPU instanced)")]
    [Tooltip("Mesh drawn for every segment.")]
    public Mesh segmentMesh;
    [Tooltip("Worm material. Must be URP Lit with Enable GPU Instancing ticked.")]
    public Material fleshMaterial;
    [Tooltip("Worms cast shadows. Off = a bit faster.")]
    public bool castShadows = true;

    [Header("Slither")]
    [Tooltip("Side-to-side wave size (m). Higher = wider wiggle.")]
    public float waveAmplitude = 0.05f;
    [Tooltip("Wave step per segment (radians). Higher = tighter S curves along the body.")]
    public float waveLength = 0.9f;
    [Tooltip("Wiggle speed. Scales with how fast the worm is moving. Higher = faster wiggle.")]
    public float waveFrequency = 9f;

    [Header("Movement (speeds in m/s)")]
    [Tooltip("Crawl speed while idle, milling around its start spot (m/s).")]
    public float idleSpeed = 0.3f;
    [Tooltip("Normal crawl speed while hunting or investigating (m/s). Lunge and Recover speeds are multiples of this.")]
    public float creepSpeed = 0.8f;
    [Tooltip("Lunge speed = Creep Speed x this. Higher = faster bursts.")]
    public float lungeMultiplier = 4f;
    [Tooltip("Speed while regrouping after a lunge = Creep Speed x this.")]
    public float recoverMultiplier = 0.65f;
    [Tooltip("Per-worm crawl-speed wobble (0 = steady, 0.1 = +/-10%). Never drops below 80% speed, and is off during a lunge.")]
    [Range(0f, 1f)] public float surge = 0.1f;
    [Tooltip("How fast the Surge wobble changes. Higher = quicker speed-ups and slow-downs.")]
    public float surgeFrequency = 0.4f;
    [Tooltip("How fast the swarm's speed eases between states (m/s per second). Lower = smoother but slower changes. Lunges still burst in fast.")]
    public float speedBlend = 2f;
    [Tooltip("How quickly each worm's aim point follows its lump (per second). Higher = snappier, lower = smoother. 4x faster during a lunge or catch.")]
    public float targetSmoothing = 2f;
    [Tooltip("How fast a worm head can turn (degrees per second). Higher = sharper turns.")]
    public float turnRate = 300f;
    [Tooltip("How fast a worm reaches its speed (m/s per second). 3x during a lunge.")]
    public float acceleration = 6f;

    [Header("Senses")]
    [Tooltip("Sees the Player within this range (m) if nothing on Sight Blockers is in the way.")]
    public float detectRange = 25f;
    [Tooltip("Always senses the Player this close (m), even without sight.")]
    public float hearAlwaysRange = 6f;
    [Tooltip("Layers that block the swarm's line of sight.")]
    public LayerMask sightBlockers = 1;
    [Tooltip("How long (s) it keeps hunting the last seen or heard spot after losing the target.")]
    public float memorySeconds = 6f;
    [Tooltip("Multiplies every Noise radius. Higher = hears noises from farther away.")]
    public float hearingMultiplier = 1f;
    [Tooltip("How long (s) it checks out a noise before going idle.")]
    public float investigateSeconds = 8f;
    [Tooltip("On = the swarm always knows where the target is (never loses it behind walls or goes idle). Off = it needs to see or hear the target, and forgets it after Memory Seconds.")]
    public bool alwaysKnowTarget = true;

    [Header("Lunges")]
    [Tooltip("Lunges when the nearest worm is this close (m) to the target.")]
    public float lungeDistance = 5f;
    [Tooltip("Also lunges when it can see the target within Sight Lunge Range.")]
    public bool lungeOnSight = true;
    [Tooltip("With Lunge On Sight, lunges at a visible target within this range (m).")]
    public float sightLungeRange = 9f;
    [Tooltip("How long a lunge lasts (s).")]
    public float lungeDuration = 1.2f;
    [Tooltip("How long it regroups at Recover speed after a lunge (s).")]
    public float recoverDuration = 1.5f;
    [Tooltip("Seconds after a recover before it can lunge again. Higher = fewer lunges.")]
    public float lungeCooldown = 4f;
    [Tooltip("Max random delay (s) before each worm joins a lunge; it creeps until then. Lower = the whole mass lunges together.")]
    public float lungeStagger = 0.25f;

    [Header("Flocking")]
    [Tooltip("How tightly worms crowd onto a caught target's feet (m). Lower = tighter pile on the legs.")]
    public float pileSpread = 0.45f;
    [Tooltip("Strength of the combined goal steering (Formation + Pursuit) against the other forces.")]
    public float seekWeight = 1f;
    [Tooltip("Worms from different lumps closer than this (m) push apart. Same-lump worms use this x Clump Separation.")]
    public float separationRadius = 0.22f;
    [Tooltip("How hard worms push away from each other. Higher = more spaced out.")]
    public float separationWeight = 1.6f;
    [Tooltip("Range (m) a worm looks at others for cohesion, alignment and separation. Higher = more coordinated but costs a bit more.")]
    public float neighbourRadius = 1.2f;
    [Tooltip("How strongly each worm pulls toward the middle of nearby worms in its own lump. Higher = denser mass.")]
    public float cohesionWeight = 0.6f;
    [Tooltip("How much worms match their neighbours' heading. Higher = smoother, more stream-like flow.")]
    public float alignmentWeight = 0.25f;
    [Tooltip("Random squirming. Higher = more chaotic and more spread out.")]
    public float wanderWeight = 0.35f;

    [Header("Goals (Formation vs Pursuit)")]
    [Tooltip("Goal 1, keep the shape: how much each worm steers to its spot in the moving mass vs straight at the target. Only its ratio to Pursuit matters. Higher = tighter mass. It never slows the anchor.")]
    [Range(0f, 1f)] public float formationWeight = 0.65f;
    [Tooltip("Goal 2, reach the target: worms and lumps head straight for it. Only its ratio to Formation matters. Higher = faster but more strung out.")]
    [Range(0f, 1f)] public float pursuitWeight = 0.35f;
    [Tooltip("Leash (m): a worm farther than this from its lump centre stops chasing and only rejoins its lump. Lower = fewer stragglers. 0 = off.")]
    public float maxSpread = 2f;
    [Tooltip("Pulls the lump spots in tight around the anchor (scaled by the Formation share). Higher = a tighter mass. It no longer holds the anchor back from the target.")]
    [Range(0f, 1f)] public float lumpToSwarmPull = 0.5f;
    [Tooltip("Pursuit is multiplied by this during a lunge, then eases back over about a second so the formation returns.")]
    public float lungePursuitBoost = 3f;
    [Tooltip("Lowest speed (m/s) the swarm's anchor keeps advancing on a living target, in every state (also while regrouping). Higher = more relentless.")]
    public float minPursuitSpeed = 0.6f;
    [Tooltip("If the anchor gets this far (m) ahead of the worms' centre it slows to Min Pursuit Speed so the mass catches up (it never stops). 0 = never slow down.")]
    public float anchorLeash = 2.5f;

    [Header("Shape (lumps and piling)")]
    [Tooltip("How many separate lumps the mass forms. 1 = one big mound. Lumps are kept apart, so higher = more separate groups.")]
    [Range(1, 8)] public int clumpCount = 3;
    [Tooltip("Size (m) of the spot each worm aims for around its lump centre. Lower = denser core.")]
    public float clumpTightness = 0.2f;
    [Tooltip("How far (m) lump centres wander around the goal. Lumps are also kept 0.7 x this apart. Lower = tighter group.")]
    public float clumpSpread = 3.5f;
    [Tooltip("How fast lump centres drift around. Higher = a more restless mass.")]
    public float clumpDrift = 0.25f;
    [Tooltip("Push-apart distance between worms in the same lump, as a fraction of Separation Radius. Lower = more overlap and stacking.")]
    [Range(0f, 1f)] public float clumpSeparation = 0.15f;
    [Tooltip("Seconds between lump swaps (some worms switch lump, so lumps merge and split). No effect with one lump.")]
    public float clumpSwapInterval = 4f;
    [Tooltip("Fraction of worms that switch lump at each swap. No effect with one lump.")]
    [Range(0f, 0.5f)] public float clumpSwapFraction = 0.03f;
    [Tooltip("Max height (m) worms ride up on top of crowded worms beneath them. Higher = taller mound.")]
    public float stackHeight = 0.55f;
    [Tooltip("Neighbours within this distance (m) count toward the crowding that makes worms stack.")]
    public float stackRadius = 0.25f;
    [Tooltip("Crowding needed to reach the full Stack Height. Lower = piles up sooner; higher = only the densest spots stack.")]
    public float stackDensity = 3f;
    [Tooltip("How tightly (m) worms far from their lump line up while catching up. Lower = a thin single-file trail.")]
    public float streamWidth = 0.08f;

    [Header("Walls & Climbing")]
    [Tooltip("Share of worms that are climbers, picked once at start. Climbers go up walls; the rest always flow around.")]
    [Range(0f, 1f)] public float climbChance = 0.5f;
    [Tooltip("Highest a worm climbs (m) above where it started before it slides back down.")]
    public float maxWallClimbHeight = 2.5f;
    [Tooltip("Climb speed = current crawl speed x this.")]
    public float climbSpeedMultiplier = 0.8f;
    [Tooltip("How far (m) a climbing worm feels for the wall. If it loses the wall it falls.")]
    public float surfaceStick = 0.25f;
    [Tooltip("Fall acceleration (m/s per second) when a worm drops off a wall.")]
    public float fallGravity = 9.8f;
    [Tooltip("Layers the worms walk on.")]
    public LayerMask groundMask = 1;
    [Tooltip("Layers worms avoid, climb and are pushed out of (walls and props).")]
    public LayerMask obstacleMask = 1;
    [Tooltip("Props up to this tall (m) are crawled over like steps; taller ones are climbed or steered around.")]
    public float maxClimbHeight = 0.45f;
    [Tooltip("How far ahead (m) a worm looks for obstacles. Higher = turns away earlier.")]
    public float lookAhead = 0.7f;
    [Tooltip("How hard worms steer away from obstacles ahead.")]
    public float avoidWeight = 3f;
    [Tooltip("Obstacle and ground rays are spread over this many frames. Higher = cheaper but slower to react.")]
    [Range(1, 8)] public int raycastSlices = 4;
    [Tooltip("How fast heads settle onto the ground height. Higher = snappier over bumps.")]
    public float groundFollow = 12f;
    [Tooltip("On = worms and their segments are pushed out of walls every frame, so they never pass through or under them.")]
    public bool hardCollision = true;

    [Header("Catching")]
    [Tooltip("Worms that must be on a survivor to start a catch. The catch ends when fewer than half this many remain.")]
    public int catchCount = 10;
    [Tooltip("A worm counts as on the target within this flat distance (m) of its feet.")]
    public float catchRadius = 0.6f;
    [Tooltip("Damage per second dealt to a caught survivor (sent as ApplyDamage).")]
    public float damagePerSecond = 8f;
    [Tooltip("Seconds between damage ticks. Each tick deals Damage Per Second x this.")]
    public float damageInterval = 0.5f;
    [Tooltip("How high (m) worms pile up a caught target's legs.")]
    public float pileHeight = 0.6f;
    [Tooltip("Fired once when Catch Count worms reach a survivor. Hook the knockdown here.")]
    public TargetEvent OnCatch = new TargetEvent();
    [Tooltip("Fired when the catch ends (worms scattered or Release called).")]
    public TargetEvent OnRelease = new TargetEvent();

    [Header("Debug")]
    [Tooltip("Logs state changes only (no per-frame logs).")]
    public bool logStateChanges = false;

    // ---- read-only runtime info ----
    public SwarmState State { get; private set; }
    public Transform CaughtTarget { get; private set; }
    public bool IsCatching => CaughtTarget != null;
    public int WormsOnTarget { get; private set; }
    public int WormCount => n;
    public float SmoothedFps { get; private set; }
    public Vector3 Centroid { get; private set; }
    public float NearestDistance { get; private set; }

    const int MaxBatch = 1023, MaxClumps = 8;
    const int Ground = 0, Wall = 1, Fall = 2;
    int n, S;
    Transform[] heads;
    Vector3[] seg, vel, avoid, avoidT, tgt, renderPos, up, wallN;
    float speedNow, nextLungeOk, pursuitBoostNow = 1f;
    float[] phase, size, groundY, lungeDelay, seed, climbStartY, stack, vy;
    int[] mode, clump;
    bool[] climber;
    Vector2[] offset;
    Vector3[] clumpCenter = new Vector3[MaxClumps];
    Matrix4x4[] matrices;
    Collider[] overlapBuf = new Collider[8];
    bool canRender;
    Transform player;
    float nextPlayerFind, nextSight, stateTime, lastSeenTime = -999f, investigateUntil = -999f, dmgTimer, nextSwap;
    bool canSee;
    Vector3 lastSeenPos, noisePos;
    int frame;

    /// <summary> Worms currently on a wall (read-only, for tests / debug). </summary>
    public int WormsClimbing { get; private set; }
    /// <summary> Times this frame a head or segment had to be pushed out of a wall (read-only, for tests / debug). </summary>
    public int CollisionPushes { get; private set; }
    /// <summary> Mean head speed this frame (m/s, read-only, for tests / debug). </summary>
    public float AverageSpeed { get; private set; }

    void Awake()
    {
        S = Mathf.Clamp(segmentsPerWorm, 6, 12);
        n = wormsParent != null ? wormsParent.childCount : 0;
        heads = new Transform[n];
        seg = new Vector3[n * S]; renderPos = new Vector3[S];
        vel = new Vector3[n]; avoid = new Vector3[n]; avoidT = new Vector3[n]; tgt = new Vector3[n]; up = new Vector3[n]; wallN = new Vector3[n];
        phase = new float[n]; size = new float[n]; groundY = new float[n]; lungeDelay = new float[n]; seed = new float[n];
        climbStartY = new float[n]; stack = new float[n]; vy = new float[n];
        mode = new int[n]; clump = new int[n]; climber = new bool[n];
        offset = new Vector2[n];
        matrices = new Matrix4x4[n * S];
        var rng = new System.Random(name.GetHashCode() ^ 0x5A17);
        var cSum = new Vector3[MaxClumps]; var cCnt = new int[MaxClumps];
        int K = Mathf.Clamp(clumpCount, 1, MaxClumps);
        for (int i = 0; i < n; i++)
        {
            heads[i] = wormsParent.GetChild(i);
            seed[i] = (float)rng.NextDouble();
            size[i] = Mathf.Lerp(wormSizeRange.x, wormSizeRange.y, (float)rng.NextDouble());
            phase[i] = (float)rng.NextDouble() * 6.283f;
            climber[i] = rng.NextDouble() < climbChance;
            float a = (float)rng.NextDouble() * 6.283f, r = Mathf.Sqrt((float)rng.NextDouble());
            offset[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            Vector3 p = heads[i].position, f = Flat(heads[i].forward);
            if (f == Vector3.zero) f = Vector3.forward;
            groundY[i] = p.y; up[i] = Vector3.up; tgt[i] = p;
            for (int s = 0; s < S; s++) seg[i * S + s] = p - f * (segmentSpacing * size[i] * s);
            clump[i] = rng.Next(MaxClumps);
            int ck = clump[i] % K; cSum[ck] += p; cCnt[ck]++;
        }
        for (int k = 0; k < MaxClumps; k++) clumpCenter[k] = cCnt[k] > 0 ? cSum[k] / cCnt[k] : transform.position;
        canRender = segmentMesh != null && fleshMaterial != null;
        if (!canRender && n > 0) Debug.LogWarning("[SwarmController] Segment Mesh or Flesh Material is missing - worms will move but not draw.", this);
        if (fleshMaterial != null && !fleshMaterial.enableInstancing) fleshMaterial.enableInstancing = true;
        lastSeenPos = noisePos = transform.position;
        speedNow = idleSpeed;
        SetState(SwarmState.Idle);
    }

    void OnEnable() { Noise.Heard += OnNoise; }
    void OnDisable() { Noise.Heard -= OnNoise; }
    void Start() { Noise.HookGuns(); }   // so gunshots become Noise events even with no animals in the scene

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.zero; }

    void SetState(SwarmState s)
    {
        if (logStateChanges && s != State) Debug.Log($"[SwarmController] {name}: {State} -> {s}", this);
        State = s; stateTime = Time.time;
        if (s == SwarmState.Recover) nextLungeOk = Time.time + recoverDuration + lungeCooldown;
        if (s == SwarmState.Lunge)
            for (int i = 0; i < n; i++) lungeDelay[i] = UnityEngine.Random.value * lungeStagger;
    }

    void OnNoise(NoiseEvent e)
    {
        if (n == 0) return;
        if ((e.Position - Centroid).sqrMagnitude > (e.Radius * hearingMultiplier) * (e.Radius * hearingMultiplier)) return;
        if (player != null && e.Source != null && e.Source.transform.root == player.root)
        {   // heard the survivor (footsteps, gunshots...) - same as a sighting of that spot
            lastSeenPos = e.Position; lastSeenTime = Time.time; return;
        }
        noisePos = e.Position; investigateUntil = Time.time + investigateSeconds;
    }

    void Update()
    {
        if (n == 0) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f), t = Time.time;
        if (Time.unscaledDeltaTime > 0f) SmoothedFps = Mathf.Lerp(SmoothedFps <= 0f ? 1f / Time.unscaledDeltaTime : SmoothedFps, 1f / Time.unscaledDeltaTime, 0.05f);
        frame++;

        // ---- target: the Player-tag character (squad leader; follows the leader switch) ----
        if (t >= nextPlayerFind || (player != null && !player.CompareTag("Player")))
        {
            nextPlayerFind = t + 0.5f;
            var go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
        }

        // ---- centroid / nearest ----
        Vector3 c = Vector3.zero;
        for (int i = 0; i < n; i++) c += seg[i * S];
        c /= n; Centroid = c;
        Vector3 pp = player != null ? player.position : c;
        float nearSq = float.MaxValue; int onTarget = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 d = seg[i * S] - pp; float dy = d.y; d.y = 0f; float sq = d.sqrMagnitude;
            if (sq < nearSq) nearSq = sq;
            if (player != null && sq < catchRadius * catchRadius && Mathf.Abs(dy) < 1.6f) onTarget++;
        }
        NearestDistance = player != null ? Mathf.Sqrt(nearSq) : float.MaxValue;
        WormsOnTarget = onTarget;

        // ---- senses ----
        if (t >= nextSight)
        {
            nextSight = t + 0.2f;
            canSee = false;
            if (player != null)
            {
                float dist = Vector3.Distance(c, pp);
                if (dist <= detectRange)
                    canSee = !Physics.Linecast(c + Vector3.up * 0.4f, pp + Vector3.up * 1.0f, sightBlockers, QueryTriggerInteraction.Ignore);
                if (canSee || NearestDistance <= hearAlwaysRange) { lastSeenPos = pp; lastSeenTime = t; }
            }
        }
        if (alwaysKnowTarget && player != null) { lastSeenPos = pp; lastSeenTime = t; }   // relentless: never loses the target
        bool hunting = player != null && t - lastSeenTime < memorySeconds;
        bool fresh = player != null && t - lastSeenTime < 0.5f;

        // ---- states ----
        switch (State)
        {
            case SwarmState.Idle:
            case SwarmState.Investigate:
            case SwarmState.Creep:
                if (hunting)
                {
                    if (State != SwarmState.Creep) SetState(SwarmState.Creep);
                    if (!IsCatching && t >= nextLungeOk && (NearestDistance <= lungeDistance || (lungeOnSight && canSee && NearestDistance <= sightLungeRange)))
                        SetState(SwarmState.Lunge);
                }
                else if (t < investigateUntil) { if (State != SwarmState.Investigate) SetState(SwarmState.Investigate); }
                else if (State != SwarmState.Idle) SetState(SwarmState.Idle);
                break;
            case SwarmState.Lunge:
                if (t - stateTime >= lungeDuration) SetState(IsCatching ? SwarmState.Creep : SwarmState.Recover);   // caught: stay piled on
                break;
            case SwarmState.Recover:
                if (t - stateTime >= recoverDuration) SetState(hunting ? SwarmState.Creep : SwarmState.Idle);
                break;
        }

        Vector3 goal; float baseSpeed, cSpread;
        switch (State)
        {
            case SwarmState.Creep: goal = fresh ? pp : lastSeenPos; baseSpeed = creepSpeed; cSpread = clumpSpread; break;
            case SwarmState.Lunge: goal = fresh ? pp : lastSeenPos; baseSpeed = creepSpeed * lungeMultiplier; cSpread = clumpSpread * 0.4f; break;
            case SwarmState.Recover: goal = fresh ? pp : lastSeenPos; baseSpeed = creepSpeed * recoverMultiplier; cSpread = clumpSpread; break;
            case SwarmState.Investigate: goal = noisePos; baseSpeed = creepSpeed; cSpread = clumpSpread * 1.2f; break;
            default: goal = transform.position; baseSpeed = idleSpeed; cSpread = clumpSpread * 1.5f; break;
        }
        if (IsCatching) cSpread = 0f;
        // ease the swarm speed between states (no sudden stop); a lunge still bursts in quickly
        speedNow = Mathf.MoveTowards(speedNow, baseSpeed, (baseSpeed > speedNow && State == SwarmState.Lunge ? 12f : Mathf.Max(0.1f, speedBlend)) * dt);
        baseSpeed = speedNow;
        if (hunting) baseSpeed = Mathf.Max(baseSpeed, minPursuitSpeed);   // keep crawling on a living target, even while regrouping

        // ---- goals: formation share vs pursuit share (pursuit boosted briefly on a lunge) ----
        pursuitBoostNow = Mathf.MoveTowards(pursuitBoostNow, State == SwarmState.Lunge ? Mathf.Max(1f, lungePursuitBoost) : 1f,
                                            (State == SwarmState.Lunge ? 8f : 1.5f) * dt);
        float fW = Mathf.Max(0f, formationWeight), pW = Mathf.Max(0f, pursuitWeight) * pursuitBoostNow;
        float formShare = fW + pW > 1e-4f ? fW / (fW + pW) : 0.5f;

        // ---- clumps: drifting centres around the goal; some worms swap lump now and then (merge / split) ----
        int K = Mathf.Clamp(clumpCount, 1, MaxClumps);
        for (int k = 0; k < K; k++)
        {
            float a = Mathf.PerlinNoise(k * 13.1f, t * clumpDrift) * 12.566f;
            float rr = Mathf.PerlinNoise(k * 7.7f + 3f, t * clumpDrift * 0.7f);
            Vector3 lumpOff = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (cSpread * rr);
            // pursuit drives the anchor: the lump always heads for its spot around the target; formation only tightens that spot
            Vector3 tgt = goal + lumpOff * (1f - formShare * lumpToSwarmPull);
            Vector3 cc = clumpCenter[k]; cc.y = 0f; tgt.y = 0f;
            // lumps travel a bit slower than the worms, so the worms catch up and heap into a mound instead of trailing a stream
            float lumpSpeed = Mathf.Max(0.2f, baseSpeed) * 0.85f;
            if (hunting)
            {
                Vector3 lead = cc - c; lead.y = 0f;
                if (anchorLeash > 0f && lead.magnitude > anchorLeash && Vector3.Dot(lead, tgt - cc) > 0f) lumpSpeed = Mathf.Min(lumpSpeed, minPursuitSpeed);
                lumpSpeed = Mathf.Max(lumpSpeed, minPursuitSpeed);   // never stalls while it has a target
            }
            clumpCenter[k] = Vector3.MoveTowards(cc, tgt, lumpSpeed * dt);
        }
        // keep lump centres apart so they read as separate mounds (unless catching: then they all pile onto the target)
        if (!IsCatching)
        {
            float minSep = clumpSpread * 0.7f;
            for (int k = 0; k < K; k++)
                for (int l = k + 1; l < K; l++)
                {
                    Vector3 d = clumpCenter[k] - clumpCenter[l]; d.y = 0f; float m = d.magnitude;
                    if (m >= minSep) continue;
                    Vector3 dir = m > 1e-3f ? d / m : new Vector3(Mathf.Cos(k * 2.1f + l), 0f, Mathf.Sin(k * 2.1f + l));
                    Vector3 push = dir * Mathf.Min(minSep - m, 1.5f * dt);
                    clumpCenter[k] += push; clumpCenter[l] -= push;
                }
        }
        if (t >= nextSwap)
        {
            nextSwap = t + Mathf.Max(0.2f, clumpSwapInterval);
            for (int i = 0; i < n; i++)
                if (UnityEngine.Random.value < clumpSwapFraction) clump[i] = UnityEngine.Random.Range(0, K);
        }

        // ---- worms ----
        float sepSq = separationRadius * separationRadius, nbSq = neighbourRadius * neighbourRadius;
        float sepC = separationRadius * clumpSeparation, sepCSq = sepC * sepC, stR = Mathf.Max(0.01f, stackRadius), stSq = stR * stR;
        int slices = Mathf.Max(1, raycastSlices), slice = frame % slices;
        float maxTurn = turnRate * Mathf.Deg2Rad * dt;
        int climbing = 0, pushes = 0;
        for (int i = 0; i < n; i++)
        {
            int k = i * S;
            Vector3 head = seg[k], prevHead = head;
            float rad = wormRadius * size[i];
            int ck = clump[i] % K;
            Vector3 cc = clumpCenter[ck];
            Vector3 toC = cc - head; toC.y = 0f; float dc = toC.magnitude;
            float aim = IsCatching ? pileSpread : Mathf.Lerp(clumpTightness, streamWidth, Mathf.Clamp01((dc - clumpTightness * 2f) / 3f));
            Vector3 g = (IsCatching ? pp : cc) + new Vector3(offset[i].x, 0f, offset[i].y) * aim;
            float ts = targetSmoothing * (State == SwarmState.Lunge || IsCatching ? 4f : 1f);
            tgt[i] = Vector3.Lerp(tgt[i], g, 1f - Mathf.Exp(-ts * dt)); g = tgt[i];   // lump swaps / moves blend in, no snaps
            Vector3 to = g - head; to.y = 0f; float dl = to.magnitude;
            Vector3 seekF = dl > 0.05f ? to / dl * Mathf.Clamp01(dl / 0.5f) : Vector3.zero;   // formation: to my lump
            Vector3 seekP = Flat((IsCatching ? pp : goal) - head);                             // pursuit: to the target
            float pWi = (maxSpread > 0f && dc > maxSpread) ? 0f : pW;                          // stragglers rejoin first
            Vector3 seek = fW + pWi > 1e-4f ? (seekF * fW + seekP * pWi) / (fW + pWi) : seekF;

            Vector3 sep = Vector3.zero, coh = Vector3.zero, ali = Vector3.zero; int cnt = 0, cohCnt = 0; float dens = 0f;
            for (int j = 0; j < n; j++)
            {
                if (j == i) continue;
                Vector3 d = head - seg[j * S]; float ddy = d.y; d.y = 0f; float sq = d.sqrMagnitude;
                if (sq > nbSq) continue;
                ali += vel[j]; cnt++;
                bool same = clump[j] % K == ck;
                if (same) { coh += seg[j * S]; cohCnt++; }   // cohesion only inside the own lump, so lumps stay apart
                float lim = same ? sepCSq : sepSq;
                if (sq < lim && sq > 1e-6f) sep += d * ((same ? sepC : separationRadius) / sq);
                if (sq < stSq && mode[j] == Ground && Mathf.Abs(ddy) < 0.6f) dens += 1f - Mathf.Sqrt(sq) / stR;
            }

            float surgeF = State == SwarmState.Lunge ? 1f : Mathf.Max(0.8f, 1f + surge * (Mathf.PerlinNoise(seed[i] * 11f, t * surgeFrequency) * 2f - 1f));
            float sp = baseSpeed;
            if (State == SwarmState.Lunge && t - stateTime < lungeDelay[i]) sp = creepSpeed;
            sp *= surgeF * (0.85f + 0.3f * seed[i]) * Mathf.Lerp(0.9f, 1.1f, Mathf.InverseLerp(wormSizeRange.x, wormSizeRange.y, size[i]));
            if (dl < 0.2f && !IsCatching) sp *= Mathf.Max(0.6f, dl / 0.2f);   // keep writhing inside the lump
            float accel = acceleration * (State == SwarmState.Lunge ? 3f : 1f);
            Vector3 cur = vel[i].sqrMagnitude > 1e-6f ? vel[i].normalized : Flat(seg[k] - seg[k + 1]);
            if (cur == Vector3.zero) cur = Vector3.forward;

            avoid[i] = Vector3.Lerp(avoid[i], avoidT[i], 1f - Mathf.Exp(-8f * dt));   // batched rays -> smooth steering
            if (mode[i] == Ground)
            {
                Vector3 steer = seek * seekWeight + sep * separationWeight + avoid[i] * avoidWeight;
                if (cohCnt > 0) steer += Flat(coh / cohCnt - head) * cohesionWeight;
                if (cnt > 0) steer += (ali / cnt) * (alignmentWeight / Mathf.Max(0.1f, creepSpeed));
                float wa = (Mathf.PerlinNoise(seed[i] * 37f, t * 0.6f) - 0.5f) * 6.283f;
                steer += new Vector3(Mathf.Cos(wa), 0f, Mathf.Sin(wa)) * wanderWeight;
                steer.y = 0f;
                Vector3 curF = Flat(cur); if (curF == Vector3.zero) curF = Vector3.forward;
                Vector3 want = steer.sqrMagnitude > 1e-6f ? steer.normalized : curF;
                Vector3 dir = Vector3.RotateTowards(curF, want, maxTurn, 0f);
                Vector3 hv = vel[i]; hv.y = 0f;
                vel[i] = Vector3.MoveTowards(hv, dir * sp, accel * dt);

                // move with a short wall check (no tunnelling at lunge speed); a climber that wants past the wall starts climbing
                Vector3 step = vel[i] * dt; float stepLen = step.magnitude;
                if (stepLen > 1e-5f)
                {
                    Vector3 sd = step / stepLen;
                    if (Physics.Raycast(head + Vector3.up * 0.12f, sd, out RaycastHit wh, stepLen + rad * 2f, obstacleMask, QueryTriggerInteraction.Ignore)
                        && !Climbable(wh, sd, head.y))
                    {
                        if (!TryStartClimb(i, wh, to, ref head))
                        {
                            Vector3 nrm = Flat(wh.normal);
                            step -= nrm * Vector3.Dot(step, nrm);
                            vel[i] -= nrm * Vector3.Dot(vel[i], nrm);
                        }
                        else step = Vector3.zero;
                    }
                    head += step;
                }

                if (mode[i] == Ground && i % slices == slice)
                {
                    Vector3 fwd = vel[i].sqrMagnitude > 1e-4f ? vel[i].normalized : curF;
                    if (Physics.Raycast(head + Vector3.up * 0.12f, fwd, out RaycastHit hit, lookAhead, obstacleMask, QueryTriggerInteraction.Ignore)
                        && !Climbable(hit, fwd, head.y))
                    {
                        if (hit.distance > rad * 3f || !TryStartClimb(i, hit, to, ref head))
                        {
                            Vector3 nrm = Flat(hit.normal);
                            Vector3 along = Flat(Vector3.ProjectOnPlane(fwd, nrm));
                            if (along == Vector3.zero) along = Vector3.Cross(Vector3.up, nrm);
                            avoidT[i] = (climber[i] && Vector3.Dot(Flat(to), -nrm) > 0.3f ? Vector3.zero : (along + nrm * 0.6f)) * (1f - hit.distance / lookAhead);
                        }
                    }
                    else avoidT[i] = Vector3.zero;
                    if (mode[i] == Ground)
                    {
                        // ground snap only onto a surface at or below the head's step height (never under a floor / wall base)
                        if (Physics.Raycast(head + Vector3.up * (maxClimbHeight + 0.1f), Vector3.down, out RaycastHit gh, maxClimbHeight + 1.5f, groundMask, QueryTriggerInteraction.Ignore))
                            groundY[i] = gh.point.y;
                        else { mode[i] = Fall; vy[i] = 0f; }
                    }
                }

                if (mode[i] == Ground)
                {
                    // ride on top of the worms beneath (stacking), plus the catch pile
                    float stackT = stackHeight * Mathf.Clamp01(dens / Mathf.Max(0.1f, stackDensity)) * (0.3f + 0.7f * seed[i]) * (0.75f + 0.25f * Mathf.Sin(t * 2f + seed[i] * 6.283f));
                    if (IsCatching)
                    {
                        Vector3 d = head - pp; d.y = 0f; float pd = d.magnitude;
                        if (pd < 0.9f) stackT += pileHeight * (1f - pd / 0.9f) * (0.6f + 0.4f * Mathf.Sin(t * 3f + seed[i] * 6.283f));
                    }
                    stack[i] = Mathf.MoveTowards(stack[i], stackT, 1.5f * dt);
                    head.y = Mathf.MoveTowards(head.y, groundY[i] + stack[i], groundFollow * dt);
                    up[i] = Vector3.up;
                }
            }
            else if (mode[i] == Wall)
            {
                climbing++;
                Vector3 nW = wallN[i];
                Vector3 upW = Vector3.ProjectOnPlane(Vector3.up, nW).normalized;
                Vector3 lat = Vector3.ProjectOnPlane(Flat(to), nW); lat -= upW * Vector3.Dot(lat, upW);
                float wig = Mathf.Sin(t * 2.3f + seed[i] * 6.283f) * 0.35f;
                Vector3 dir = (upW + lat * 0.4f + Vector3.Cross(nW, upW) * wig).normalized;
                vel[i] = Vector3.MoveTowards(vel[i], dir * Mathf.Max(sp, creepSpeed * 0.5f) * climbSpeedMultiplier, accel * dt);
                head += vel[i] * dt;
                if ((i + frame) % 2 == 0)
                {
                    int mask = obstacleMask | groundMask;
                    if (Physics.Raycast(head + nW * 0.15f, -nW, out RaycastHit sh, surfaceStick + 0.15f, mask, QueryTriggerInteraction.Ignore))
                    {
                        if (sh.normal.y > 0.7f) { mode[i] = Ground; groundY[i] = sh.point.y; head = sh.point; }          // reached a flat top
                        else { wallN[i] = sh.normal; head = sh.point + sh.normal * 0.005f; }
                    }
                    else if (Physics.Raycast(head - nW * 0.12f + Vector3.up * 0.3f, Vector3.down, out RaycastHit th, 0.8f, mask, QueryTriggerInteraction.Ignore)
                             && th.normal.y > 0.6f)
                    {   // over the top edge: pour onto the top
                        mode[i] = Ground; groundY[i] = th.point.y; head = th.point; vel[i] = Flat(-nW) * sp;
                    }
                    else { mode[i] = Fall; vy[i] = 0f; vel[i] = nW * 0.3f; }                                       // lost the wall
                }
                if (mode[i] == Wall && head.y - climbStartY[i] > maxWallClimbHeight) { mode[i] = Fall; vy[i] = 0f; vel[i] = nW * 0.2f; }
                up[i] = mode[i] == Wall ? wallN[i] : Vector3.up;
            }
            else // Fall: slide back down / drop off a ledge
            {
                vy[i] -= fallGravity * dt;
                Vector3 hv = vel[i]; hv.y = 0f; hv *= 0.95f; vel[i] = hv;
                Vector3 step = (hv + Vector3.up * vy[i]) * dt;
                float down = Mathf.Max(0.05f, -step.y);
                if (Physics.Raycast(head + Vector3.up * 0.1f, Vector3.down, out RaycastHit fh, down + 0.15f, groundMask | obstacleMask, QueryTriggerInteraction.Ignore))
                { head = fh.point; groundY[i] = fh.point.y; mode[i] = Ground; vy[i] = 0f; }
                else head += step;
                if (head.y < transform.position.y - 50f) { head = transform.position; groundY[i] = head.y; mode[i] = Ground; vy[i] = 0f; }
                up[i] = Vector3.up;
            }

            // ---- hard collision: push the head out of any wall / obstacle it overlaps ----
            if (hardCollision)
            {
                Vector3 ctr = head + up[i] * rad, prevCtr = prevHead + up[i] * rad;
                if (Depenetrate(ref ctr, rad * 0.9f, prevCtr)) { head = ctr - up[i] * rad; pushes++; }
            }
            seg[k] = head;

            float spacing = segmentSpacing * size[i];
            for (int s = 1; s < S; s++)
            {
                Vector3 p = seg[k + s - 1], d = seg[k + s] - p; float m = d.magnitude;
                if (m > spacing) seg[k + s] = p + d * (spacing / m);
                if (hardCollision)
                {
                    float sr = rad * 0.85f;
                    Vector3 ctr = seg[k + s] + up[i] * sr;
                    if (Physics.CheckSphere(ctr, sr, obstacleMask, QueryTriggerInteraction.Ignore))
                    {
                        if (Depenetrate(ref ctr, sr, p + up[i] * sr)) { seg[k + s] = ctr - up[i] * sr; pushes++; }
                    }
                }
            }
            heads[i].SetPositionAndRotation(head, Quaternion.LookRotation(cur, up[i]));
            phase[i] += dt * waveFrequency * Mathf.Clamp(vel[i].magnitude / Mathf.Max(0.05f, creepSpeed), 0.3f, 2.5f);
        }
        WormsClimbing = climbing; CollisionPushes = pushes;
        float vs = 0f; for (int i = 0; i < n; i++) vs += vel[i].magnitude; AverageSpeed = vs / n;

        // ---- catch stub ----
        if (player != null && onTarget >= catchCount)
        {
            if (CaughtTarget != player)
            {
                CaughtTarget = player; dmgTimer = 0f;
                if (logStateChanges) Debug.Log($"[SwarmController] {name}: caught {player.name} ({onTarget} worms)", this);
                OnCatch?.Invoke(player);
            }
            dmgTimer += dt;
            while (dmgTimer >= damageInterval)
            {
                dmgTimer -= damageInterval;
                player.SendMessage("ApplyDamage", damagePerSecond * damageInterval, SendMessageOptions.DontRequireReceiver);
            }
        }
        else if (IsCatching && onTarget < Mathf.Max(1, catchCount / 2)) Release();

        if (canRender) Draw();
    }

    /// <summary> A climber that wants past this wall sticks to it and starts climbing. </summary>
    bool TryStartClimb(int i, RaycastHit hit, Vector3 toGoal, ref Vector3 head)
    {
        if (!climber[i] || hit.normal.y > 0.5f || Mathf.Abs(hit.normal.y) > 0.5f) return false;
        if (Vector3.Dot(Flat(toGoal), -Flat(hit.normal)) < 0.3f) return false;   // goal is not beyond this wall
        mode[i] = Wall; wallN[i] = hit.normal; climbStartY[i] = head.y; stack[i] = 0f;
        head = hit.point + hit.normal * 0.005f; head.y = Mathf.Max(head.y, climbStartY[i]);
        vel[i] = Vector3.zero; avoid[i] = Vector3.zero; avoidT[i] = Vector3.zero;
        return true;
    }

    /// <summary> Pushes a sphere out of every Obstacle Mask collider it overlaps. Deep inside (or a non-convex mesh) = back to the safe point. </summary>
    bool Depenetrate(ref Vector3 center, float radius, Vector3 safe)
    {
        int count = Physics.OverlapSphereNonAlloc(center, radius, overlapBuf, obstacleMask, QueryTriggerInteraction.Ignore);
        bool moved = false;
        for (int c = 0; c < count; c++)
        {
            var col = overlapBuf[c];
            if (col == null) continue;
            if ((col is MeshCollider mc && !mc.convex) || col is TerrainCollider)
            {
                Vector3 d0 = center - safe; float l0 = d0.magnitude;
                if (l0 > 1e-5f && Physics.SphereCast(safe, radius * 0.95f, d0 / l0, out RaycastHit h, l0, obstacleMask, QueryTriggerInteraction.Ignore))
                { center = safe + d0 / l0 * h.distance; moved = true; }
                continue;
            }
            Vector3 cp = col.ClosestPoint(center);
            Vector3 d = center - cp; float m = d.magnitude;
            if (m < 1e-4f) { center = safe; return true; }
            if (m < radius) { center += d / m * (radius - m + 0.002f); moved = true; }
        }
        return moved;
    }

    /// <summary> True when the obstacle in front is a low step (its top is within Max Climb Height). A probe that starts inside
    /// the obstacle means it is taller than that - a wall, never a step (v1 bug: that probe hit the floor through the wall). </summary>
    bool Climbable(RaycastHit hit, Vector3 dir, float footY)
    {
        Vector3 o = hit.point + dir * 0.05f; o.y = footY + maxClimbHeight + 0.12f;
        if (Physics.CheckSphere(o, 0.02f, obstacleMask, QueryTriggerInteraction.Ignore)) return false;
        return Physics.Raycast(o, Vector3.down, out RaycastHit h, maxClimbHeight + 0.3f, groundMask, QueryTriggerInteraction.Ignore)
               && h.collider == hit.collider && h.point.y - footY <= maxClimbHeight;
    }

    void Draw()
    {
        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), max = -min;
        for (int i = 0; i < n; i++)
        {
            int k = i * S; float sz = size[i]; Vector3 u = up[i];
            for (int s = 0; s < S; s++)
            {
                Vector3 a = s == 0 ? seg[k] - seg[k + 1] : seg[k + s - 1] - seg[k + s];
                Vector3 f = a.sqrMagnitude > 1e-10f ? a.normalized : heads[i].forward;
                Vector3 right = Vector3.Cross(u, f); if (right.sqrMagnitude < 1e-6f) right = Vector3.Cross(Vector3.up, f);
                right.Normalize();
                float amp = waveAmplitude * sz * (0.3f + 0.7f * s / (S - 1f));
                float t01 = s / (S - 1f);
                float taper = s == 0 ? 0.85f : Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((t01 - 0.25f) / 0.75f));
                float r = wormRadius * sz * taper;
                renderPos[s] = seg[k + s] + right * (Mathf.Sin(phase[i] - s * waveLength) * amp) + u * (r * 0.85f);
            }
            for (int s = 0; s < S; s++)
            {
                Vector3 a = s == 0 ? renderPos[0] - renderPos[1] : renderPos[s - 1] - renderPos[s];
                if (a.sqrMagnitude < 1e-10f) a = heads[i].forward;
                float t01 = s / (S - 1f);
                float taper = s == 0 ? 0.85f : Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((t01 - 0.25f) / 0.75f));
                float r = wormRadius * sz * taper;
                Vector3 uu = Mathf.Abs(Vector3.Dot(a.normalized, u)) > 0.98f ? Vector3.Cross(a, Vector3.right) : u;
                matrices[k + s] = Matrix4x4.TRS(renderPos[s], Quaternion.LookRotation(a, uu),
                                                new Vector3(r * 2f, r * 1.7f, segmentSpacing * sz * 1.7f));
            }
            min = Vector3.Min(min, seg[k]); max = Vector3.Max(max, seg[k]);
        }
        var rp = new RenderParams(fleshMaterial)
        {
            worldBounds = new Bounds((min + max) * 0.5f, (max - min) + Vector3.one * 3f),
            shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
            receiveShadows = true,
            layer = gameObject.layer
        };
        int total = n * S;
        for (int start = 0; start < total; start += MaxBatch)
            Graphics.RenderMeshInstanced(rp, segmentMesh, 0, matrices, Mathf.Min(MaxBatch, total - start), start);
    }

    /// <summary> Ends the catch (hook for the later pad-mash escape). Worms back off for Recover Duration. </summary>
    public void Release()
    {
        var t = CaughtTarget; CaughtTarget = null; dmgTimer = 0f;
        if (t != null) OnRelease?.Invoke(t);
        SetState(SwarmState.Recover);
    }

    /// <summary> Throws nearby worms away from a point (hook for the escape / a stomp / fire). </summary>
    public void Scatter(Vector3 from, float radius, float speed)
    {
        for (int i = 0; i < n; i++)
        {
            Vector3 d = seg[i * S] - from; d.y = 0f;
            if (d.sqrMagnitude > radius * radius) continue;
            Vector3 f = Flat(d); if (f == Vector3.zero) f = Vector3.forward;
            vel[i] = f * speed;
        }
        if (IsCatching) Release();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.8f, 0.1f, 0.15f, 0.6f);
        if (wormsParent != null)
            foreach (Transform w in wormsParent) Gizmos.DrawLine(w.position, w.position - w.forward * segmentSpacing * Mathf.Clamp(segmentsPerWorm, 6, 12));
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, lungeDistance);
    }
}
