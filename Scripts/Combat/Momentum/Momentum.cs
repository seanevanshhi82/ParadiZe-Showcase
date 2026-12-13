// ParadiZe Momentum - the fight-advantage meter (Claude 2026-11-19, Sean's design). One score per character, -100..+100.
// Stage 1: enemies in the engagement zone (a ray fan shapes it to the terrain: hallway vs open field), allies in close
// support, flank angle on your target (+ pincer with an ally), enemies behind you. Recalculated every 0.5 s, and at once when
// someone joins / leaves / dies in range or on a heavy hit / knockdown. Meter (shown for the player) moves smoothly.
// Also scales hits on Malbers characters by DamageBonus (side / back / status). Numbers: Momentum Balance asset.
// Stage 2: ranged threats (gun out + line of sight), long-range support, suppression, ally-arrival / kill / ally-down boosts.
// Stage 3: crit + status chance (DamageBonus), combo input window grows with Momentum. Stage 4: MomentumAI (infected retarget,
// squad Flank goes for the back).
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Scriptables;
using MalbersAnimations.Weapons;
using ParadiZe.Combat.Feel;
using UnityEngine;

namespace ParadiZe.Combat.Advantage
{
    public enum MomentumTeam { Auto, Survivors, Infected, Hostile }

    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Momentum")]
    public class Momentum : MonoBehaviour
    {
        [Tooltip("Auto: InfectedBehavior = Infected, a Hostile squad = Hostile, everyone else = Survivors. Different teams are enemies.")]
        public MomentumTeam team = MomentumTeam.Auto;
        [Tooltip("Show the meter bar. Auto-on for the character with an active PlayerInput.")]
        public bool showMeter = false;
        [Tooltip("Scale hits on this character by side / back / status bonuses (Malbers characters; infected use InfectedBehavior).")]
        public bool applyDamageBonus = true;
        [Header("Weight (how much this character counts on others' meters)")]
        [Tooltip("Infected stage 1-3 (scaled by Momentum Balance stage weights). Set from the prefab's -Stage N folder by the setup tools.")]
        [Range(1, 3)] public int infectedStage = 1;
        [Tooltip("Enemies (infected, hostiles): how dangerous this one is. 1 = average. Infected multiply it by their stage weight.")]
        [Min(0f)] public float threatLevel = 1f;
        [Tooltip("Players and allies: how good a fighter this one is. 1 = average.")]
        [Min(0f)] public float combatProwess = 1f;
        [Tooltip("Trait slots (Loner, Born Leader, Team Player, Opportunist ... one asset each). Change weight, support given / received, crit + status chance with a buddy.")]
        public List<MomentumTrait> traits = new List<MomentumTrait>();
        [Tooltip("0 = automatic (Threat Level / Combat Prowess x traits). Above 0 = use exactly this weight.")]
        [Min(0f)] public float weightOverride = 0f;
        public bool debugLabel;

        /// <summary> How much this character counts as a threat / ally (1 = average). Future skill stat + traits plug in here. </summary>
        public float Weight
        {
            get
            {
                if (weightOverride > 0f) return weightOverride;
                float w = infected != null ? MomentumBalance.Get().StageWeight(infectedStage) * threatLevel
                        : Team == MomentumTeam.Survivors ? combatProwess : threatLevel;
                return w * TraitProduct(t => t.weightMultiplier) * groupWeightMultiplier;
            }
        }

        /// <summary> Horde size tier: Threat Level x this while in a group (set by InfectedGroupMember, Claude 2026-11-19). </summary>
        [System.NonSerialized] public float groupWeightMultiplier = 1f;

        /// <summary> Faker / Echo in disguise (set by InfectedBehavior, Claude 2026-11-19): nobody counts it as a threat or ally. </summary>
        [System.NonSerialized] public bool concealed;
        /// <summary> Down or disguised: left out of everyone else's meter. </summary>
        public bool Hidden => concealed || IsDown;

        /// <summary> Runtime Turn (Claude 2026-11-19): a survivor body became an infected. Re-reads the InfectedBehavior,
        /// drops the survivor side (Combat Prowess, meter, squad team) and takes the infected template's Threat Level / stage / traits.
        /// Call while the object is inactive; OnEnable then resolves the Infected team. </summary>
        public void BecomeInfected(Momentum template)
        {
            if (damageable != null) damageable.events.OnDamager.RemoveListener(OnDamager);
            RestoreMultipliers();
            SetComboExtension(0f);
            infected = GetComponent<InfectedBehavior>();
            animal = null; weaponManager = null; combo = null; comboBaseMax.Clear();
            team = MomentumTeam.Auto; showMeter = false;
            if (template != null)
            {
                infectedStage = template.infectedStage; threatLevel = template.threatLevel; weightOverride = template.weightOverride;
                traits = new List<MomentumTrait>(template.traits);
            }
            else { infectedStage = 1; threatLevel = 1f; weightOverride = 0f; traits = new List<MomentumTrait>(); }
            Team = ResolveTeam();
        }

        /// <summary> How much this character adds to a nearby ally's meter (weight x support-given traits). </summary>
        public float SupportGiven => Weight * TraitProduct(t => t.supportGivenMultiplier);
        public float SupportReceivedMultiplier => TraitProduct(t => t.supportReceivedMultiplier);
        public bool HasBuddy => Support > 0;
        /// <summary> Crit chance added by traits (e.g. Opportunist) - for the crit stage. </summary>
        public float CritChanceBonus => HasBuddy ? TraitSum(t => t.critChanceWithBuddy) : 0f;
        /// <summary> Status-effect chance added by traits (e.g. Opportunist) - for the status / stun stage. </summary>
        public float StatusChanceBonus => HasBuddy ? TraitSum(t => t.statusChanceWithBuddy) : 0f;
        public bool HasTrait(string traitName) { foreach (var t in traits) if (t != null && (t.name == traitName || t.Name == traitName)) return true; return false; }

        float TraitProduct(System.Func<MomentumTrait, float> f) { float v = 1f; if (traits != null) foreach (var t in traits) if (t != null) v *= f(t); return v; }
        float TraitSum(System.Func<MomentumTrait, float> f) { float v = 0f; if (traits != null) foreach (var t in traits) if (t != null) v += f(t); return v; }

        /// <summary> Real score, -100..+100. </summary>
        public float Score { get; private set; }
        /// <summary> Smoothed score for display. </summary>
        public float Displayed { get; private set; }
        public int Threats { get; private set; }
        public int ThreatsBehind { get; private set; }
        public int Support { get; private set; }
        public float FlankAngle { get; private set; }
        public Transform Target { get; private set; }
        public int RangedThreats { get; private set; }
        public int LongSupport { get; private set; }
        public float Boost { get; private set; }
        /// <summary> Root of whoever landed the last hit on this character (set by DamageBonus). </summary>
        public Transform LastAttacker { get; set; }
        public bool IsSuppressed => Time.time < suppressedUntil;
        /// <summary> Has a gun (Malbers shootable) drawn. </summary>
        public bool IsRanged => weaponManager != null && weaponManager.Weapon is MShootable;
        public MomentumTeam Team { get; private set; }
        public CombatStatus Status => statusUntil > Time.time ? status : CombatStatus.None;

        public static readonly List<Momentum> All = new List<Momentum>();
        public static event System.Action<Momentum> Recalculated;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Recalculated = null; }   // domain reload is off

        MomentumBalance b;
        InfectedBehavior infected; MAnimal animal; MDamageable damageable; HitFeedback feedback;
        float nextRecalc, nextCheck; int lastThreats = -1, lastSupport = -1;
        float[] reach = new float[16];
        CombatStatus status; float statusUntil;
        MWeaponManager weaponManager; ComboManager combo; readonly List<float> comboBaseMax = new List<float>();
        float suppressedUntil; bool wasDown; int prevSupport = -1;
        struct BoostEntry { public float amount, start, duration; }
        readonly List<BoostEntry> boosts = new List<BoostEntry>();
        readonly List<Momentum> longAllies = new List<Momentum>();
        readonly Dictionary<FloatReference, float> touched = new Dictionary<FloatReference, float>();

        void Awake()
        {
            b = MomentumBalance.Get();
            infected = GetComponent<InfectedBehavior>();
            animal = GetComponent<MAnimal>();
            damageable = GetComponent<MDamageable>();
            feedback = GetComponent<HitFeedback>();
            weaponManager = GetComponent<MWeaponManager>();
            combo = GetComponentInChildren<ComboManager>();
            if (combo != null) foreach (var c in combo.combos) if (c != null) foreach (var q in c.Sequence) comboBaseMax.Add(q.Activation.maxValue);
            if (!showMeter)
            {
                var pi = GetComponent<UnityEngine.InputSystem.PlayerInput>();
                showMeter = pi != null && pi.enabled;
            }
        }

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            Team = ResolveTeam();
            nextRecalc = Time.time + Random.value * b.recalcInterval;   // spread the work over frames
            if (damageable != null && infected == null) damageable.events.OnDamager.AddListener(OnDamager);
            HitFeedback.AnyHit += OnAnyHit;
            DamageBonus.BigHit += OnBigHit;
        }

        void OnDisable()
        {
            All.Remove(this);
            if (damageable != null) damageable.events.OnDamager.RemoveListener(OnDamager);
            HitFeedback.AnyHit -= OnAnyHit;
            DamageBonus.BigHit -= OnBigHit;
            RestoreMultipliers();
            SetComboExtension(0f);
            if (b != null && b.instantUpdates) PokeNear(transform.position);   // left the fight
        }

        // ================================================================== state
        public bool IsDown
        {
            get
            {
                if (infected != null) return infected.IsDead || infected.IsCorpse;
                if (animal != null) return Squad.SquadManager.IsDead(animal);
                return false;
            }
        }

        public bool IsEnemy(Momentum o) => o != null && o != this && o.Team != Team;
        public bool IsAlly(Momentum o) => o != null && o != this && o.Team == Team;

        MomentumTeam ResolveTeam()
        {
            if (team != MomentumTeam.Auto) return team;
            if (infected != null) return MomentumTeam.Infected;
            if (animal != null)
                foreach (var sq in Squad.SquadManager.All)
                    if (sq != null && sq.Has(animal) && sq.side == Squad.SquadSide.Hostile) return MomentumTeam.Hostile;
            return MomentumTeam.Survivors;
        }

        /// <summary> Give this character a status for some seconds (e.g. a future stun weapon). Stronger status wins. </summary>
        public void SetStatus(CombatStatus s, float seconds)
        {
            if (s == CombatStatus.None) return;
            if (Status != CombatStatus.None && DamageBonus.Rank(s) < DamageBonus.Rank(Status)) return;
            status = s; statusUntil = Time.time + seconds;
        }

        /// <summary> Recalculate now (instant update). </summary>
        public void Poke() { nextRecalc = 0f; }

        public static void PokeNear(Vector3 pos)
        {
            var bal = MomentumBalance.Get();
            float r = bal.zoneRadius + bal.supportRadius;
            foreach (var m in All) if (m != null && (m.transform.position - pos).sqrMagnitude <= r * r) m.Poke();
        }

        // ================================================================== update
        void Update()
        {
            float t = Time.time;
            if (b.instantUpdates && t >= nextCheck)
            {
                nextCheck = t + b.membershipCheckInterval;
                CountQuick(out int th, out int sp);
                if (th != lastThreats || sp != lastSupport) nextRecalc = 0f;
                bool down = IsDown;
                if (down && !wasDown) OnDied();
                wasDown = down;
            }
            if (t >= nextRecalc) { nextRecalc = t + b.recalcInterval; Recalculate(); }
            Displayed = Mathf.MoveTowards(Displayed, Score, b.meterSmoothSpeed * Time.deltaTime);
        }

        void LateUpdate() => RestoreMultipliers();

        // cheap: just distances, no rays (catches someone arriving, leaving or dying)
        void CountQuick(out int threats, out int support)
        {
            threats = support = 0;
            if (IsDown) return;
            Vector3 p = transform.position;
            float z2 = b.zoneRadius * b.zoneRadius, s2 = b.supportRadius * b.supportRadius;
            foreach (var o in All)
            {
                if (o == null || o == this || o.Hidden) continue;
                float d2 = (o.transform.position - p).sqrMagnitude;
                if (o.Team != Team) { if (d2 <= z2) threats++; }
                else if (d2 <= s2) support++;
            }
        }

        public void Recalculate()
        {
            CountQuick(out lastThreats, out lastSupport);
            if (IsDown) { Score = 0f; Threats = Support = ThreatsBehind = 0; Target = null; Recalculated?.Invoke(this); return; }

            Vector3 p = transform.position, fwd = Flat(transform.forward);
            BuildFan(p);

            int threats = 0, behind = 0, support = 0;
            float threatW = 0f, behindW = 0f, supportW = 0f, rangedW = 0f;
            int rangedThreats = 0; float r2 = b.rangedRadius * b.rangedRadius;
            Transform nearest = null; float nearestD = float.MaxValue;
            float z2 = b.zoneRadius * b.zoneRadius, s2 = b.supportRadius * b.supportRadius;
            foreach (var o in All)
            {
                if (o == null || o == this || o.Hidden) continue;
                Vector3 to = o.transform.position - p; to.y = 0f;
                float d2 = to.sqrMagnitude;
                if (o.Team != Team)
                {
                    if (d2 > z2 || !InZone(to))
                    {
                        if (d2 <= r2 && o.IsRanged && SightClear(o.transform, transform)) { rangedThreats++; rangedW += o.Weight; }
                        continue;
                    }
                    threats++; threatW += o.Weight;
                    if (Vector3.Angle(fwd, to) > b.frontArc) { behind++; behindW += o.Weight; }
                    if (d2 < nearestD) { nearestD = d2; nearest = o.transform; }
                }
                else if (d2 <= s2) { support++; supportW += o.SupportGiven; }
                else if (d2 <= r2 && o.IsRanged) longAllies.Add(o);
            }
            float longW = 0f; int longN = 0;
            foreach (var a in longAllies)
                if (SightClear(a.transform, nearest != null ? nearest : transform)) { longN++; longW += a.SupportGiven; }
            longAllies.Clear();

            Threats = threats; ThreatsBehind = behind; Support = support; Target = nearest;
            RangedThreats = rangedThreats; LongSupport = longN;
            if (prevSupport >= 0 && support > prevSupport) AddBoost(b.allyArrivalBoost * (support - prevSupport), b.allyArrivalTime);
            prevSupport = support;
            Boost = BoostTotal();
            float score = 0f;
            if (threats > 0 || rangedThreats > 0 || !b.zeroWhenNoThreats)
            {
                score -= Mathf.Min(rangedW, b.maxRangedCounted) * b.rangedThreatWeight;
                score += Mathf.Min(longW, b.maxRangedCounted) * b.longSupportWeight * SupportReceivedMultiplier;
                if (IsSuppressed) score -= b.suppressedPenalty;
                var tm = nearest != null ? nearest.GetComponent<Momentum>() : null;
                if (tm != null && tm.IsSuppressed) score += b.targetSuppressedBonus;
                // weighted sums, capped like counts (a cap of 8 = 8 average characters' worth)
                score -= Mathf.Min(threatW, b.maxThreatsCounted) * b.threatWeight;
                score -= Mathf.Min(behindW, b.maxThreatsCounted) * b.behindThreatWeight;
                score += Mathf.Min(supportW, b.maxSupportCounted) * b.supportWeight * SupportReceivedMultiplier;
                if (support == 0) score += TraitSum(t => t.soloScoreBonus);
                score += FlankScore(nearest, out float flank);
                FlankAngle = flank;
            }
            else FlankAngle = 0f;
            score += Boost;
            Score = Mathf.Clamp(score, -100f, 100f);
            SetComboExtension(b.comboWindowExtension * Mathf.Clamp01(Score / 100f));
            Recalculated?.Invoke(this);
        }

        // flank: how far round the target's facing you are; pincer: how far apart you and an engaged ally are around it
        float FlankScore(Transform target, out float angle)
        {
            angle = 0f;
            if (target == null) return 0f;
            Vector3 tp = target.position, me = Flat(transform.position - tp);
            angle = Vector3.Angle(Flat(target.forward), me);
            float s = b.flankWeight * Mathf.Clamp01((angle - b.flankStartAngle) / Mathf.Max(1f, 180f - b.flankStartAngle));
            float best = 0f, e2 = b.engageRadius * b.engageRadius;
            foreach (var o in All)
            {
                if (!IsAlly(o) || o.Hidden) continue;
                Vector3 a = o.transform.position - tp; a.y = 0f;
                if (a.sqrMagnitude > e2) continue;
                best = Mathf.Max(best, Vector3.Angle(me, a));
            }
            return s + b.pincerWeight * (best / 180f);
        }

        // ================================================================== stage 2 / 3 helpers
        bool SightClear(Transform from, Transform to)
        {
            int mask = b.sightMask.value != 0 ? b.sightMask.value : (b.terrainMask.value != 0 ? b.terrainMask.value : 1);
            return AI.Vision.LineOfSight.RayClear(from.position + Vector3.up * 1.5f, to.position + Vector3.up * 1.2f, from, to, mask);
        }

        public void AddBoost(float amount, float seconds)
        {
            if (amount == 0f) return;
            boosts.Add(new BoostEntry { amount = amount, start = Time.time, duration = Mathf.Max(0.1f, seconds) });
            Poke();
        }

        float BoostTotal()
        {
            float t = Time.time, sum = 0f;
            for (int i = boosts.Count - 1; i >= 0; i--)
            {
                float k = 1f - (t - boosts[i].start) / boosts[i].duration;    // fades out linearly
                if (k <= 0f) { boosts.RemoveAt(i); continue; }
                sum += boosts[i].amount * k;
            }
            return Mathf.Clamp(sum, -b.maxBoostTotal, b.maxBoostTotal);
        }

        // this one just went down: its enemies in range get a kill boost (the last hitter more), its allies lose some
        void OnDied()
        {
            float r = b.zoneRadius + b.supportRadius;
            foreach (var o in All)
            {
                if (o == null || o == this || o.Hidden || (o.transform.position - transform.position).sqrMagnitude > r * r) continue;
                if (o.Team != Team) o.AddBoost(b.killBoost + (LastAttacker == o.transform ? b.killerExtraBoost : 0f), b.killBoostTime);
                else o.AddBoost(-b.allyDownPenalty, b.allyDownTime);
            }
        }

        // combo input window (Malbers Combo Manager sequence Activation max) grows with Momentum
        void SetComboExtension(float ext)
        {
            if (combo == null || comboBaseMax.Count == 0) return;
            int i = 0;
            foreach (var c in combo.combos)
                if (c != null) foreach (var q in c.Sequence)
                {
                    if (i >= comboBaseMax.Count) return;
                    q.Activation.maxValue = Mathf.Min(1f, comboBaseMax[i++] + ext);
                }
        }

        // ================================================================== ray fan
        void BuildFan(Vector3 p)
        {
            int n = b.fanRays;
            if (reach.Length != n) reach = new float[n];
            Vector3 o = p + Vector3.up * b.fanHeight;
            int mask = b.terrainMask.value != 0 ? b.terrainMask.value : 1;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                reach[i] = b.zoneRadius;
                var hits = Physics.RaycastAll(o, dir, b.zoneRadius, mask, QueryTriggerInteraction.Ignore);
                foreach (var h in hits)
                    if (h.distance < reach[i] && !h.transform.IsChildOf(transform) && h.collider.GetComponentInParent<Momentum>() == null)
                        reach[i] = h.distance;
            }
        }

        bool InZone(Vector3 flatTo)
        {
            float d = flatTo.magnitude;
            if (d <= b.alwaysCountRadius) return true;
            int n = reach.Length;
            float a = Mathf.Repeat(Mathf.Atan2(flatTo.x, flatTo.z), Mathf.PI * 2f) / (Mathf.PI * 2f) * n;
            int i0 = Mathf.FloorToInt(a) % n, i1 = (i0 + 1) % n;
            float r = Mathf.Lerp(reach[i0], reach[i1], a - Mathf.Floor(a));
            return d <= r + 0.5f;
        }

        // ================================================================== damage / events
        // Malbers raises OnDamager before it applies the profile multiplier, so scale that multiplier for this one hit
        // (restored in LateUpdate). Only constant multipliers are touched (never a shared FloatVar asset).
        void OnDamager(GameObject attacker)
        {
            if (!applyDamageBonus || damageable == null) return;
            var hitGo = damageable.LastDamage.Damagee;
            var hit = hitGo != null ? hitGo.GetComponent<MDamageable>() : damageable;
            if (hit == null) hit = damageable;
            var fr = hit.CurrentProfile.multiplier;
            if (fr == null || !(fr.UseConstant || fr.Variable == null)) return;
            Vector3 from = attacker != null ? attacker.transform.position : damageable.HitPosition - damageable.HitDirection;
            float m = DamageBonus.Multiplier(transform, from, attacker);
            if (Mathf.Approximately(m, 1f)) return;
            if (!touched.TryGetValue(fr, out float baseVal)) { baseVal = fr.Value; touched[fr] = baseVal; }
            fr.Value = baseVal * m;
        }

        void RestoreMultipliers()
        {
            if (touched.Count == 0) return;
            foreach (var kv in touched) if (kv.Key != null) kv.Key.Value = kv.Value;
            touched.Clear();
        }

        void OnAnyHit(HitFeedback victim, HitTier tier, Vector3 point, Vector3 dir)
        {
            if (victim == null || victim != feedback) return;
            if (b.hitTierGivesStatus && infected == null)
            {
                if (tier == HitTier.Heavy) SetStatus(CombatStatus.KnockedBack, b.knockedBackWindow);
                else if (tier == HitTier.Medium) SetStatus(CombatStatus.Staggered, b.staggerWindow);
            }
            if (tier == HitTier.Ranged) { suppressedUntil = Time.time + b.suppressedTime; Poke(); }
            if (tier == HitTier.Heavy) DamageBonus.RaiseBigHit(transform, null);
        }

        void OnBigHit(Transform victim, GameObject attacker)
        {
            if (!b.instantUpdates || victim == null) return;
            float r = b.zoneRadius + b.supportRadius;
            if ((victim.position - transform.position).sqrMagnitude <= r * r) Poke();
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 0.0001f ? Vector3.forward : v; }

        // ================================================================== meter (player)
        void OnGUI()
        {
            if (debugLabel && Camera.main != null)
            {
                var sp = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 2.2f);
                if (sp.z > 0f) GUI.Label(new Rect(sp.x - 60f, Screen.height - sp.y, 160f, 40f), $"M {Displayed:0} T{Threats}/{ThreatsBehind} R{RangedThreats} S{Support}+{LongSupport} F{FlankAngle:0} B{Boost:0}");
            }
            if (!showMeter || !Application.isPlaying) return;
            float w = Mathf.Min(360f, Screen.width * 0.4f), h = 14f, x = (Screen.width - w) * 0.5f, y = 18f;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f); GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);
            float f = Displayed / 100f, half = w * 0.5f, cx = x + half;
            GUI.color = f >= 0f ? new Color(0.3f, 0.85f, 0.4f, 0.9f) : new Color(0.9f, 0.3f, 0.25f, 0.9f);
            GUI.DrawTexture(f >= 0f ? new Rect(cx, y, half * f, h) : new Rect(cx + half * f, y, -half * f, h), Texture2D.whiteTexture);
            GUI.color = Color.white; GUI.DrawTexture(new Rect(cx - 1f, y - 3f, 2f, h + 6f), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
