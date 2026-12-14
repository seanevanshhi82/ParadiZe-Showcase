// Fear sensor (2026-11-01 Claude, Sean: "Build Fear System"). On every survivor (CharacterStats adds it).
// 2026-12-13 Claude: ported to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip. The Stress maths is unchanged; the detectors now
// read ParadiZe: InfectedBehavior, the ParadiZe Noise bus, SquadManager (MAnimal members), AnimalBrain / DogCompanion, Malbers
// grounding, and a light check from scene lights. Detectors that need systems ParadiZe does not have yet read false (they still fire
// from a FearTriggerZone or FearSensor.Trigger): Nightfall / Specific Dates (no game clock), Sirens / Distant Screams (no such
// noises yet), Vehicles, Captivity, Armed comfort, ladders for Heights (the drop-ahead check still works).
// Every 0.2 s it checks the fears THIS survivor holds (CharacterStats.fears, plus Wounds vulnerabilities) and turns the active ones into Stress:
//   - first hit: Stress On Trigger x severity (then Cooldown seconds before it can hit again)
//   - while it lasts: Stress Per Second x severity
//   - stacking (Sean): the strongest per-second fear counts full, every other one at Stack Share (50%)
//   - comfort (the fear's Comfort Response present: a squad mate near, a light, shelter): gain x Comfort Stress Scale
//   - nothing active for Calm Delay seconds: Stress drains at Calm Rate (x Comfort Calm Boost with a companion near)
// Gunshots: the first shot full, more within Gunshot Window x0.5 each (min 1). Silence: 0.5/s after Silence After seconds without
// a sound, rising to 1/s after Silence Full; the survivor whistles now and then (a real noise - can give them away).
using System.Collections.Generic;
using MalbersAnimations.Controller;
using ParadiZe.Animals;
using ParadiZe.Squad;
using UnityEngine;

namespace ItsNotSoBad
{
    [DisallowMultipleComponent]
    public class FearSensor : MonoBehaviour
    {
        [Tooltip("Seconds between checks.")] [Range(0.05f, 1f)] public float interval = 0.2f;
        [Tooltip("Every per-second fear after the strongest adds only this share (stacking cap).")] [Range(0f, 1f)] public float stackShare = 0.5f;
        [Tooltip("Seconds with no active fear before stress drains.")] [Min(0f)] public float calmDelay = 3f;
        [Tooltip("Stress drained per second when calm.")] [Min(0f)] public float calmRate = 0.5f;
        [Tooltip("Calm rate multiplier while comforted.")] [Min(1f)] public float comfortCalmBoost = 2f;
        [Tooltip("A squad mate this close counts as 'Companion' comfort (m).")] [Min(1f)] public float companionRange = 6f;

        [Header("Gunshots / Silence")]
        [Min(0f)] public float gunshotWindow = 5f;
        [Min(1f)] public float hearRange = 60f;
        [Min(1f)] public float silenceAfter = 60f;
        [Min(1f)] public float silenceFull = 240f;
        [Tooltip("Seconds between whistles while Silence is active (AI and player).")] [Min(1f)] public float whistleEvery = 25f;

        [Header("Debug")]
        public bool showDebug = false;

        private CharacterStats stats; private MAnimal move; private IDamageReceiver health; private Rigidbody body;
        private float next, lastActive = -100f, lastNoiseAt, lastWhistle, lastGunshot = -100f; private int gunshotChain;
        private readonly Dictionary<FearDefinition, float> lastHit = new Dictionary<FearDefinition, float>();
        private readonly Dictionary<FearDefinition, float> forcedUntil = new Dictionary<FearDefinition, float>();
        private readonly HashSet<FearDefinition> wasActive = new HashSet<FearDefinition>();
        private readonly HashSet<Object> seenOnce = new HashSet<Object>();   // dead faces / turned seen already
        private readonly List<FearTrigger> pendingEvents = new List<FearTrigger>();
        private readonly List<string> activeNames = new List<string>();
        private Wounds woundsComp; private bool wasBitten, wasFalling;
        private static readonly Collider[] buf = new Collider[96];

        public IReadOnlyList<string> ActiveFears => activeNames;

        public static FearSensor Of(Component c)
        {
            if (c == null) return null;
            var f = CharacterParts.Get<FearSensor>(c); if (f != null) return f;
            var s = CharacterStats.Of(c); if (s == null) return null; f = s.gameObject.AddComponent<FearSensor>(); CharacterParts.Remember(f); return f;
        }

        private Transform meT;
        /// <summary> The character root (position, facing, "is this me" checks, noise source). </summary>
        private Transform Me { get { if (meT == null) meT = CharacterParts.Root(this); return meT; } }

        private void Awake()
        {
            stats = CharacterParts.Get<CharacterStats>(this); move = Me.GetComponent<MAnimal>(); body = Me.GetComponent<Rigidbody>();
            lastNoiseAt = Time.time;
        }
        private void Start() { health = DamageReceivers.Of(Me); }
        private void OnEnable() { Noise.HookGuns(); Noise.Heard += OnNoise; }
        private void OnDisable() { Noise.Heard -= OnNoise; }

        /// <summary> Fire a fear from a zone / script for a while (seconds; 0 = one check). Only if this survivor holds that fear. </summary>
        public void Trigger(FearDefinition fear, float seconds = 0.5f)
        {
            if (fear == null) return;
            float until = Time.time + Mathf.Max(interval * 1.5f, seconds);
            if (!forcedUntil.TryGetValue(fear, out var u) || u < until) forcedUntil[fear] = until;
        }
        /// <summary> Fire every held fear with this trigger (e.g. FearSensor.Of(x).Trigger(FearTrigger.Needles)). </summary>
        public void Trigger(FearTrigger kind, float seconds = 0.5f)
        {
            if (stats == null || stats.fears == null) return;
            foreach (var e in stats.fears) if (e.fear != null && e.fear.trigger == kind) Trigger(e.fear, seconds);
            var w = CharacterParts.Get<Wounds>(this); if (w != null) foreach (var e in w.AsFears()) if (e.fear != null && e.fear.trigger == kind) Trigger(e.fear, seconds);
        }

        private static bool IsBackground(NoiseKind k) => k == NoiseKind.Ambient || k == NoiseKind.Footstep;

        private void OnNoise(NoiseEvent n)
        {
            if (Me == null) return;
            if (n.Source != null && (n.Source == Me.gameObject || n.Source.transform.IsChildOf(Me))) { lastNoiseAt = Time.time; return; }
            float d = Vector3.Distance(n.Position, Me.position);
            if (d > Mathf.Max(n.Radius, 1f) && d > hearRange) return;
            if (!IsBackground(n.Kind) || d < 15f) lastNoiseAt = Time.time;
            if (n.Kind == NoiseKind.Gunshot || n.Kind == NoiseKind.Explosion || n.Kind == NoiseKind.Firecracker) pendingEvents.Add(FearTrigger.Gunshots);
        }

        private void Update()
        {
            if (stats == null) { stats = CharacterParts.Get<CharacterStats>(this); if (stats == null) return; }
            if (health != null && health.IsDead) return;
            if (Time.time < next) return;
            float dt = Time.time - (next - interval); next = Time.time + interval; dt = Mathf.Clamp(dt, 0f, 1f);
            Tick(dt);
        }

        private void Tick(float dt)
        {
            activeNames.Clear();
            var rates = new List<float>(); float onceTotal = 0f; bool anyActive = false;
            var held = new List<FearEntry>(); if (stats.fears != null) held.AddRange(stats.fears);
            if (woundsComp == null) woundsComp = CharacterParts.Get<Wounds>(this); if (woundsComp != null) held.AddRange(woundsComp.AsFears());
            foreach (var e in held)
            {
                var f = e.fear; if (f == null) continue;
                bool active = Detect(f, out bool eventHit);
                if (forcedUntil.TryGetValue(f, out var until) && Time.time < until) active = true;
                bool comforted = Comforted(f);
                float scale = comforted ? f.comfortStressScale : 1f;
                if (active || eventHit)
                {
                    anyActive = true; activeNames.Add(f.DisplayName + (comforted ? " (comforted)" : ""));
                    bool rising = !wasActive.Contains(f) || eventHit;
                    if (rising && (!lastHit.TryGetValue(f, out var lh) || Time.time - lh >= f.cooldown || eventHit))
                    {
                        float hit = f.StressFor(e.severity) * scale;
                        if (f.trigger == FearTrigger.Gunshots) hit = GunshotStress(hit);
                        onceTotal += hit; lastHit[f] = Time.time;
                    }
                    float ps = f.StressFor(e.severity, true);
                    if (f.trigger == FearTrigger.Silence) ps *= Mathf.Lerp(1f, 2f, Mathf.InverseLerp(silenceAfter, silenceFull, Time.time - lastNoiseAt));
                    if (ps > 0f && active) rates.Add(ps * scale);
                    if (active) wasActive.Add(f); else wasActive.Remove(f);
                }
                else wasActive.Remove(f);
                if (f.trigger == FearTrigger.Silence && active) Whistle();
            }
            pendingEvents.Clear();
            rates.Sort((a, b) => b.CompareTo(a));
            float perSecond = 0f; for (int i = 0; i < rates.Count; i++) perSecond += i == 0 ? rates[i] : rates[i] * stackShare;
            // 2026-11-05: Stress Resistance scales what fears add, Stress Recovery scales the calm drain, and a running event can hold the drain.
            if (onceTotal + perSecond * dt > 0f) stats.AddStress((onceTotal + perSecond * dt) * Mathf.Max(0f, stats.stressResistance));
            if (anyActive) lastActive = Time.time;
            else if (!stats.holdStressRecovery && Time.time - lastActive > calmDelay && stats.stress > 0f)
                stats.AddStress(-calmRate * (CompanionNear() ? comfortCalmBoost : 1f) * Mathf.Max(0f, stats.stressRecovery) * dt);
        }

        private float GunshotStress(float full)
        {
            if (Time.time - lastGunshot > gunshotWindow) gunshotChain = 0;
            lastGunshot = Time.time;
            float s = full * Mathf.Pow(0.5f, gunshotChain); gunshotChain++;
            return Mathf.Max(Mathf.Min(1f, full), s);
        }

        private void Whistle()
        {
            if (Time.time - lastWhistle < whistleEvery) return;
            lastWhistle = Time.time;
            Noise.Emit(Me.position, NoiseKind.Whistle, 12f, Me.gameObject);   // breaks stealth on purpose (Sean)
        }

        // ------------------------------------------------------------------ comfort
        private bool Comforted(FearDefinition f)
        {
            var c = f.comfort;
            if (c == FearComfort.None) return false;
            if ((c & FearComfort.Companion) != 0 && CompanionNear()) return true;
            if ((c & FearComfort.LightSource) != 0 && LightHere() > 0.4f) return true;
            if ((c & FearComfort.Shelter) != 0 && Roof(6f)) return true;
            return false;   // Armed / Radio Contact / Barricade / Distance / Time: no ParadiZe hook yet
        }
        private bool CompanionNear()
        {
            if (move == null) return false;
            Vector3 p = Me.position;
            foreach (var sq in SquadManager.All)
            {
                if (sq == null || !sq.Has(move)) continue;
                foreach (var m in sq.members) if (m != null && m != move && Vector3.Distance(m.transform.position, p) <= companionRange) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ detectors
        private bool Detect(FearDefinition f, out bool eventHit)
        {
            eventHit = false;
            switch (f.trigger)
            {
                case FearTrigger.Gunshots: case FearTrigger.Sirens: case FearTrigger.DistantScreams:
                    eventHit = pendingEvents.Contains(f.trigger); return false;
                case FearTrigger.Infection:
                    { var ch = Me.GetComponent<CharacterHealth>(); bool b = ch != null && ch.IsBitten; eventHit = b && !wasBitten; wasBitten = b; return false; }
                case FearTrigger.Falling:
                    { bool fall = body != null && move != null && !move.Grounded && body.linearVelocity.y < -6f; eventHit = fall && !wasFalling; wasFalling = fall; return false; }
                case FearTrigger.Nightfall: case FearTrigger.SpecificDates:
                    return false;   // no game clock in ParadiZe yet
                default: break;
            }
            if (!f.autoDetect) return false;
            switch (f.trigger)
            {
                case FearTrigger.Heights: return DropAhead(4f);
                case FearTrigger.Darkness: return LightHere() < 0.15f;
                case FearTrigger.Fog: return RenderSettings.fog && (RenderSettings.fogMode == FogMode.Linear ? RenderSettings.fogEndDistance < 40f : RenderSettings.fogDensity > 0.03f);
                case FearTrigger.ConfinedSpaces: return Roof(2.6f) && Blocked(1.6f) >= 3;
                case FearTrigger.OpenSpaces: return !Roof(30f) && Blocked(25f) == 0;
                case FearTrigger.Fire: return Count(8f, c => IsFire(c)) > 0;
                case FearTrigger.Cornered: return InfectedNear(4f) >= 2 && Blocked(2f) >= 3 || InfectedNear(3f) >= 4;
                case FearTrigger.Hordes: return InfectedSeen(20f, 5f) >= 8;
                case FearTrigger.SpecificInfectedType: return SeesType(f.triggerParam, 20f);
                case FearTrigger.RecentlyTurned: return SeeOnce(15f, i => i.IsActiveInfected && !i.spawnedAsInfected, ref eventHit);
                case FearTrigger.DeadFaces: return SeeOnce(4f, i => (i.IsDead || i.IsCorpse) && !i.spawnedAsInfected, ref eventHit);
                case FearTrigger.Corpses: return CorpsesNear(10f);
                case FearTrigger.BeingWatched: return WatchedFromAfar();
                case FearTrigger.Silence: return Time.time - lastNoiseAt > silenceAfter;
                case FearTrigger.Abandonment: return InASquad() && !CompanionWithin(30f);
                case FearTrigger.Crowds: return PeopleNear(6f) >= 8;
                case FearTrigger.Animals: return AnimalNear(10f);
            }
            return false;   // no detector: zone / script only
        }

        private bool Roof(float h) => Physics.Raycast(Me.position + Vector3.up * 1.6f, Vector3.up, h, ~0, QueryTriggerInteraction.Ignore);
        private int Blocked(float dist)
        {
            int n = 0; Vector3 o = Me.position + Vector3.up * 1.2f;
            foreach (var d in new[] { Me.forward, -Me.forward, Me.right, -Me.right })
                if (Physics.Raycast(o, d, out var hit, dist, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(Me)) n++;
            return n;
        }
        private bool DropAhead(float minDrop)
        {
            Vector3 o = Me.position + Me.forward * 0.7f + Vector3.up * 0.5f;
            return !Physics.Raycast(o, Vector3.down, minDrop + 0.5f, ~0, QueryTriggerInteraction.Ignore) && (move == null || move.Grounded);
        }
        private int Count(float r, System.Func<Collider, bool> ok)
        {
            int n = Physics.OverlapSphereNonAlloc(Me.position, r, buf, ~0, QueryTriggerInteraction.Collide), c = 0;
            var seen = new HashSet<Transform>();
            for (int i = 0; i < n; i++)
            {
                var col = buf[i]; if (col == null || col.transform.IsChildOf(Me)) continue;
                var key = col.attachedRigidbody != null ? col.attachedRigidbody.transform : col.transform;
                if (!seen.Add(key)) continue;
                if (ok(col)) c++;
            }
            return c;
        }
        private static bool IsFire(Collider c)
        {
            if (!c.CompareTag("Untagged") && c.tag.IndexOf("Fire", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            var ps = c.GetComponentInParent<ParticleSystem>(); string n = c.name.ToLowerInvariant();
            return n.Contains("fire") || n.Contains("flame") || n.Contains("campfire") || n.Contains("burning") || (ps != null && ps.name.ToLowerInvariant().Contains("fire"));
        }

        // ---- light (ZTopia had CharacterAwareness.LightAt; ParadiZe: the sun when outside, else lamps in reach)
        private static int Walls => Physics.DefaultRaycastLayers & ~ParadiZe.AI.Vision.LineOfSight.CharacterLayers();
        private bool Enclosed() => Roof(6f) && Blocked(8f) >= 3;
        private float LightHere()
        {
            Vector3 p = Me.position + Vector3.up;
            float lamps = LampLightAt(p);
            if (Enclosed()) return lamps;
            var sun = RenderSettings.sun; float day = 0f;
            if (sun != null && sun.isActiveAndEnabled)
            {
                float up = Vector3.Dot(-sun.transform.forward, Vector3.up);   // sun above the horizon
                if (up > 0f && !Physics.Raycast(p, -sun.transform.forward, 200f, Walls, QueryTriggerInteraction.Ignore)) day = Mathf.Clamp01(up * 2f) * Mathf.Clamp01(sun.intensity);
                else if (up > 0f) day = 0.3f * Mathf.Clamp01(up * 2f);   // in shade outside on a sunny day
            }
            float ambient = Mathf.Clamp01(RenderSettings.ambientIntensity * RenderSettings.ambientLight.grayscale);
            return Mathf.Max(lamps, day, ambient);
        }
        private static readonly List<Light> lampCache = new List<Light>(); private static float nextLampScan;
        private static float LampLightAt(Vector3 p)
        {
            if (Time.time >= nextLampScan) { nextLampScan = Time.time + 3f; lampCache.Clear(); foreach (var l in Object.FindObjectsByType<Light>()) if (l.type == LightType.Point || l.type == LightType.Spot) lampCache.Add(l); }
            int walls = Walls; float best = 0f;
            foreach (var l in lampCache)
            {
                if (l == null || !l.isActiveAndEnabled) continue;
                float d = Vector3.Distance(l.transform.position, p); if (d >= l.range) continue;
                if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, p - l.transform.position) > l.spotAngle * 0.5f) continue;
                float lit = Mathf.Clamp01(l.intensity) * (1f - d / l.range);
                if (lit > best && !Physics.Linecast(l.transform.position, p, walls, QueryTriggerInteraction.Ignore)) best = lit;
            }
            return best;
        }

        // ---- infected (only ones in plain sight or very close count - a horde behind a wall does not)
        private int InfectedSeen(float r, float close)
        {
            int n = 0; Vector3 eye = Me.position + Vector3.up * 1.6f;
            foreach (var inf in InfectedBehavior.AllInfected)
            {
                if (inf == null || !inf.IsActiveInfected) continue;
                float d = Vector3.Distance(inf.transform.position, Me.position); if (d > r) continue;
                if (d <= close) { n++; continue; }
                Vector3 chest = inf.transform.position + Vector3.up * 1.2f;
                if (!Physics.Linecast(eye, chest, out var hit, Walls, QueryTriggerInteraction.Ignore)) n++;
            }
            return n;
        }
        private int InfectedNear(float r)
        {
            int n = 0; foreach (var inf in InfectedBehavior.AllInfected) if (inf != null && inf.IsActiveInfected && Vector3.Distance(inf.transform.position, Me.position) <= r) n++; return n;
        }
        private bool SeesType(string type, float r)
        {
            if (string.IsNullOrEmpty(type)) return false;
            foreach (var inf in InfectedBehavior.AllInfected)
                if (inf != null && inf.IsActiveInfected && inf.name.IndexOf(type, System.StringComparison.OrdinalIgnoreCase) >= 0 && Vector3.Distance(inf.transform.position, Me.position) <= r && Visible(inf.transform)) return true;
            return false;
        }
        private bool SeeOnce(float r, System.Func<InfectedBehavior, bool> ok, ref bool eventHit)
        {
            bool any = false;
            foreach (var i in InfectedBehavior.AllInfected)
            {
                if (i == null || i.transform == Me || Vector3.Distance(i.transform.position, Me.position) > r || !ok(i) || !Visible(i.transform)) continue;
                any = true; if (seenOnce.Add(i)) eventHit = true;
            }
            return any && eventHit;
        }
        private bool CorpsesNear(float r)
        {
            foreach (var i in InfectedBehavior.AllInfected) if (i != null && (i.IsDead || i.IsCorpse) && Vector3.Distance(i.transform.position, Me.position) <= r) return true;
            return false;
        }
        private bool Visible(Transform t)
        {
            Vector3 to = t.position - Me.position;
            if (to.magnitude < 3f) return true;
            return Vector3.Angle(Me.forward, to) < 70f && !Physics.Linecast(Me.position + Vector3.up * 1.6f, t.position + Vector3.up * 1.2f, Walls, QueryTriggerInteraction.Ignore);
        }
        private bool WatchedFromAfar()
        {
            foreach (var inf in InfectedBehavior.AllInfected) if (inf != null && inf.IsActiveInfected && inf.CurrentTarget == Me && Vector3.Distance(inf.transform.position, Me.position) > 20f) return true;
            return false;
        }

        // ---- people / animals
        private bool InASquad() { if (move == null) return false; foreach (var sq in SquadManager.All) if (sq != null && sq.Has(move)) return true; return false; }
        private bool CompanionWithin(float r)
        {
            float keep = companionRange; companionRange = r; bool near = CompanionNear(); companionRange = keep; return near;
        }
        private int PeopleNear(float r)
        {
            int n = 0;
            foreach (var a in Object.FindObjectsByType<MAnimal>()) if (a != null && a != move && a.GetComponent<InfectedBehavior>() == null && Vector3.Distance(a.transform.position, Me.position) <= r) n++;
            n += InfectedNear(r);
            return n;
        }
        private bool AnimalNear(float r)
        {
            foreach (var a in AnimalBrain.All) if (a != null && !a.IsDead && Vector3.Distance(a.transform.position, Me.position) <= r) return true;
            foreach (var d in DogCompanion.All) if (d != null && !d.IsDead && Vector3.Distance(d.transform.position, Me.position) <= r) return true;
            return false;
        }

        private void OnGUI()
        {
            if (!showDebug || stats == null) return;
            var cam = Camera.main; if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(Me.position + Vector3.up * 2.2f); if (sp.z < 0f) return;
            string txt = $"Stress {stats.stress:0} ({stats.StressNow})" + (activeNames.Count > 0 ? "\n" + string.Join("\n", activeNames) : "");
            GUI.Label(new Rect(sp.x - 80f, Screen.height - sp.y - 20f, 220f, 120f), txt);
        }
    }
}
