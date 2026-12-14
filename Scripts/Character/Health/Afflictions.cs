// Afflictions (2026-12-13 Claude, ported to ParadiZe). The affliction / remedy runtime that lived inside ZTopia's survivor
// CharacterHealth (2026-10-25 Sarge, Sean's spec), moved into its own component because ParadiZe's CharacterHealth is the
// animal one and survivors take damage through Malbers. CharacterStats adds it to survivors; Afflictions.Of(x) finds or adds it.
//  - AddAffliction / GetAffliction / HasAffliction / TreatAffliction / UseRemedy / CureAffliction / ClearAfflictions, as before.
//  - ticks on game hours: ParadiZe has no game clock yet, so Fallback Hours Per Second of real time (1 game hour per real minute).
//  - symptoms add up into Effects (move speed / stamina / accuracy multipliers, pain, fatigue...). Nothing in ParadiZe reads
//    them yet - movement / combat hook in one at a time. Health drain hurts through DamageReceivers (Malbers Health on survivors).
//  - noises (coughs) emit a ParadiZe Voice noise; blackout / rage / overdose / addiction fire OnAfflictionEpisode (and log).
//  - NOT ported (ZTopia-only): the carrier course (ParadiZe has its own turning in -Infected/Turning), stuck arrows, Knocked Out /
//    Tied Up, First Aid skill XP. Remedy carrier effects are kept in the data but do nothing here yet.
using System.Collections.Generic;
using ParadiZe.Animals;
using UnityEngine;

namespace ItsNotSoBad
{
    [DisallowMultipleComponent]
    public class Afflictions : MonoBehaviour
    {
        [Tooltip("Afflictions right now (add starting ones here).")]
        [SerializeField] private List<ActiveAffliction> afflictions = new List<ActiveAffliction>();
        [Tooltip("Remedies working right now.")]
        [SerializeField] private List<ActiveRemedy> activeRemedies = new List<ActiveRemedy>();
        [Tooltip("Game hours per real second (no game clock in ParadiZe yet). 1/60 = one game hour per real minute.")]
        [SerializeField] private float fallbackHoursPerSecond = 1f / 60f;
        [Tooltip("Log episodes (blackout, rage, overdose, addicted, noise) to the Console.")]
        public bool logEpisodes = true;

        private readonly AfflictionSymptoms totals = new AfflictionSymptoms();
        private float hours, drainAccum;
        private readonly List<float> doseTimes = new List<float>();
        private readonly List<RemedyDefinition> doseKinds = new List<RemedyDefinition>();
        private IDamageReceiver health; private Transform root;

        public IReadOnlyList<ActiveAffliction> List => afflictions ?? (afflictions = new List<ActiveAffliction>());
        public IReadOnlyList<ActiveRemedy> ActiveRemedies => activeRemedies ?? (activeRemedies = new List<ActiveRemedy>());
        /// <summary> All afflictions + remedy effects added up (read only please). Multipliers 1 = none. </summary>
        public AfflictionSymptoms Effects => totals;
        public float MoveSpeedMult => totals.moveSpeedMult;
        public float StaminaRegenMult => totals.staminaRegenMult;
        public float AccuracyMult => totals.accuracyMult;
        public float AimSway => totals.aimSway;
        public float Pain => totals.pain;
        public float Fatigue => totals.fatigue;
        public float HungerRateMult => totals.hungerRateMult;
        public bool NoSprint => totals.noSprint;
        /// <summary> Game hours since this component started. </summary>
        public float Hours => hours;
        public event System.Action<ActiveAffliction> OnAfflictionAdded, OnAfflictionEnded;
        /// <summary> An episode happened: "noise", "blackout", "rage", "overdose", "addicted". </summary>
        public event System.Action<ActiveAffliction, string> OnAfflictionEpisode;

        public static Afflictions Of(Component c) => CharacterParts.GetOrAdd<Afflictions>(c);

        private bool IsDead => health != null && health.IsDead;

        private void Awake() { root = CharacterParts.Root(this); ResetTotals(); }
        private void Start() { health = DamageReceivers.Of(root != null ? root : transform); }

        // ------------------------------------------------------------------ catching / curing
        /// <summary> Catch an affliction (already have it = restart it if it allows). Null / dead = nothing. </summary>
        public ActiveAffliction AddAffliction(AfflictionDefinition def)
        {
            if (def == null || IsDead) return null;
            if (afflictions == null) afflictions = new List<ActiveAffliction>();
            var cur = GetAffliction(def);
            if (cur != null) { if (def.restartOnReapply) { cur.elapsedHours = 0f; cur.durationHours = def.RollDuration(); } return cur; }
            var a = new ActiveAffliction { definition = def, durationHours = def.RollDuration() };
            afflictions.Add(a);
            OnAfflictionAdded?.Invoke(a);
            return a;
        }

        public ActiveAffliction GetAffliction(AfflictionDefinition def)
        {
            if (afflictions == null || def == null) return null;
            foreach (var a in afflictions) if (a != null && a.definition == def && !a.cured) return a;
            return null;
        }

        public bool HasAffliction(AfflictionDefinition def) => GetAffliction(def) != null;
        public bool HasAffliction(AfflictionCategory category)
        {
            if (afflictions == null) return false;
            foreach (var a in afflictions) if (a != null && a.IsValid && a.definition.category == category) return true;
            return false;
        }
        /// <summary> Has an active affliction with this name or id (case and spaces ignored) - CharacterStats "affliction:Name". </summary>
        public bool Has(string nameOrId)
        {
            if (afflictions == null || string.IsNullOrEmpty(nameOrId)) return false;
            string k = Key(nameOrId);
            foreach (var a in afflictions) if (a != null && a.IsValid && (Key(a.definition.Label) == k || Key(a.definition.Id) == k)) return true;
            return false;
        }
        private static string Key(string s) => (s ?? "").Replace(" ", "").Replace("-", "").ToLowerInvariant();

        public bool TreatAffliction(AfflictionDefinition def, Treatment treatment)
        {
            if (treatment == null) return false;
            return ApplyTreatment(GetAffliction(def), treatment.effect, treatment.strength, treatment.applyWithinHours, treatment.effectHours, treatment.Label);
        }
        public bool TreatAffliction(AfflictionDefinition def, string treatmentName) => TreatAffliction(def, def != null ? def.FindTreatment(treatmentName) : null);

        /// <summary> Take / use a remedy: treats every affliction it helps with, starts its own effects, may cause / addict / overdose. </summary>
        public bool UseRemedy(RemedyDefinition remedy)
        {
            if (remedy == null || IsDead) return false;
            if (afflictions != null)
                for (int i = afflictions.Count - 1; i >= 0; i--)
                {
                    var a = i < afflictions.Count ? afflictions[i] : null;
                    if (a == null || !a.IsValid) continue;
                    var t = a.definition.FindTreatment(remedy);
                    if (t != null) { ApplyTreatment(a, t.effect, t.strength, t.applyWithinHours, t.effectHours, t.Label); continue; }
                    var h = remedy.HelpFor(a.definition);
                    if (h != null) ApplyTreatment(a, h.effect, h.strength, h.applyWithinHours, remedy.effectHours, remedy.Label);
                }
            if (activeRemedies == null) activeRemedies = new List<ActiveRemedy>();
            if (remedy.effectHours > 0f)
            {
                ActiveRemedy cur = null;
                foreach (var r in activeRemedies) if (r != null && r.remedy == remedy) cur = r;
                if (cur != null) cur.hoursLeft = remedy.effectHours; else activeRemedies.Add(new ActiveRemedy { remedy = remedy, hoursLeft = remedy.effectHours, takenAtHours = hours });
            }
            if (remedy.useDamage > 0f) Hurt(remedy.useDamage);   // e.g. Cauterize burns
            if (remedy.causesAffliction != null && Random.value < remedy.causesChance) AddAffliction(remedy.causesAffliction);
            if (remedy.addictionAffliction != null && Random.value < remedy.addictionChance) Episode(AddAffliction(remedy.addictionAffliction), "addicted");
            if (remedy.overdoseDoses > 0)
            {
                doseTimes.Add(hours); doseKinds.Add(remedy);
                int n = 0;
                for (int i = doseTimes.Count - 1; i >= 0; i--)
                {
                    if (hours - doseTimes[i] > 48f) { doseTimes.RemoveAt(i); doseKinds.RemoveAt(i); continue; }
                    if (doseKinds[i] == remedy && hours - doseTimes[i] <= remedy.overdoseWindowHours) n++;
                }
                if (n > remedy.overdoseDoses)
                {
                    var od = remedy.overdoseAffliction != null ? AddAffliction(remedy.overdoseAffliction) : null;
                    if (remedy.overdoseDamage > 0f) Hurt(remedy.overdoseDamage);
                    Episode(od, "overdose");
                }
            }
            return true;
        }

        /// <summary> Remove an affliction outright (debug / story). </summary>
        public void CureAffliction(AfflictionDefinition def)
        {
            var a = GetAffliction(def);
            if (a == null) return;
            a.cured = true; afflictions.Remove(a); OnAfflictionEnded?.Invoke(a);
        }

        /// <summary> Remove every affliction and remedy effect. </summary>
        public void ClearAfflictions()
        {
            if (afflictions != null) { var copy = new List<ActiveAffliction>(afflictions); afflictions.Clear(); foreach (var a in copy) if (a != null) { a.cured = true; OnAfflictionEnded?.Invoke(a); } }
            if (activeRemedies != null) activeRemedies.Clear();
            ResetTotals();
        }

        private bool ApplyTreatment(ActiveAffliction a, TreatmentEffect effect, float strength, float within, float hrs, string label)
        {
            if (a == null || !a.IsValid) return false;
            if (within > 0f && a.elapsedHours > within) return false;
            float s = Mathf.Clamp01(strength), left = hrs > 0f ? hrs : 1000000f;
            a.treated = true;
            if (a.treatmentsGiven == null) a.treatmentsGiven = new List<string>();
            if (!string.IsNullOrEmpty(label)) a.treatmentsGiven.Add(label);
            switch (effect)
            {
                case TreatmentEffect.Cures:
                    if (s >= 0.99f || Random.value < s) { a.cured = true; afflictions.Remove(a); OnAfflictionEnded?.Invoke(a); }
                    else { a.eased = Mathf.Max(a.eased, s); a.easedHoursLeft = Mathf.Max(a.easedHoursLeft, 4f); a.severityProgress *= 1f - s; }
                    break;
                case TreatmentEffect.Shortens:
                    a.durationHours = Mathf.Max(a.elapsedHours, a.durationHours - a.Remaining * s);
                    a.severityProgress *= 1f - s;
                    break;
                case TreatmentEffect.EasesSymptoms: a.eased = Mathf.Max(a.eased, s); a.easedHoursLeft = Mathf.Max(a.easedHoursLeft, left); break;
                case TreatmentEffect.HaltsProgression: a.halted = true; a.haltedHoursLeft = Mathf.Max(a.haltedHoursLeft, left); a.severityProgress *= 1f - s * 0.5f; break;
                case TreatmentEffect.MasksSymptoms: a.masked = true; a.maskedHoursLeft = Mathf.Max(a.maskedHoursLeft, left); break;
            }
            return true;
        }

        // ------------------------------------------------------------------ ticking
        private void Update()
        {
            float dh = Time.deltaTime * Mathf.Max(0f, fallbackHoursPerSecond);
            hours += dh;
            if (IsDead) return;
            ResetTotals();
            bool hasAff = afflictions != null && afflictions.Count > 0, hasRem = activeRemedies != null && activeRemedies.Count > 0;
            if (!hasAff && !hasRem) return;
            if (hasAff)
                for (int i = afflictions.Count - 1; i >= 0; i--)
                {
                    if (i >= afflictions.Count) continue;
                    var a = afflictions[i];
                    if (a == null || a.definition == null || a.cured) { afflictions.RemoveAt(i); if (a != null && a.definition != null) OnAfflictionEnded?.Invoke(a); continue; }
                    var d = a.definition;
                    a.elapsedHours += dh;
                    if (a.easedHoursLeft > 0f) { a.easedHoursLeft -= dh; if (a.easedHoursLeft <= 0f) a.eased = 0f; }
                    if (a.maskedHoursLeft > 0f) { a.maskedHoursLeft -= dh; if (a.maskedHoursLeft <= 0f) a.masked = false; }
                    if (a.haltedHoursLeft > 0f) { a.haltedHoursLeft -= dh; if (a.haltedHoursLeft <= 0f) a.halted = false; }
                    if (d.canWorsen && !a.halted && !a.worsened)
                    {
                        a.severityProgress = Mathf.Clamp01(a.severityProgress + dh / Mathf.Max(0.01f, d.worsenAfterHours));
                        if (a.severityProgress >= 1f)
                        {
                            a.worsened = true;
                            if (!d.keepWhenWorsened && d.worsensInto != null) { afflictions.RemoveAt(i); OnAfflictionEnded?.Invoke(a); }
                            if (d.worsensInto != null) AddAffliction(d.worsensInto);
                            if (!afflictions.Contains(a)) continue;
                        }
                    }
                    if (d.selfResolves && a.elapsedHours >= a.durationHours) { a.cured = true; afflictions.RemoveAt(i); OnAfflictionEnded?.Invoke(a); continue; }
                    float w = a.SymptomWeight * (a.worsened && d.worsensInto == null ? 1.5f : 1f);
                    if (!d.selfResolves && d.canKill && a.elapsedHours >= a.durationHours) w *= 2f;      // ran its course untreated
                    AddSymptoms(d.symptoms, w);
                    var s = d.symptoms;
                    if (s != null && dh > 0f && w > 0f)
                    {
                        if (s.noisesPerHour > 0f && Random.value < s.noisesPerHour * dh * w)
                        {
                            var at = root != null ? root : transform;
                            Noise.Emit(at.position, NoiseKind.Voice, Mathf.Max(1f, s.noiseRadius), at.gameObject);
                            Episode(a, "noise" + (string.IsNullOrEmpty(s.noiseLabel) ? "" : " (" + s.noiseLabel + ")"));
                        }
                        if (s.blackoutChancePerHour > 0f && Random.value < s.blackoutChancePerHour * dh * w) Episode(a, "blackout");
                        if (s.rageChancePerHour > 0f && Random.value < s.rageChancePerHour * dh * w) Episode(a, "rage");
                    }
                }
            if (hasRem)
                for (int i = activeRemedies.Count - 1; i >= 0; i--)
                {
                    var r = activeRemedies[i];
                    if (r == null || r.remedy == null) { activeRemedies.RemoveAt(i); continue; }
                    r.hoursLeft -= dh;
                    if (r.hoursLeft <= 0f)
                    {
                        activeRemedies.RemoveAt(i);
                        if (r.remedy.crashAffliction != null && Random.value < r.remedy.crashChance) AddAffliction(r.remedy.crashAffliction);
                        continue;
                    }
                    AddSymptoms(r.remedy.effects, 1f);
                }
            var t = totals;
            t.pain = Mathf.Max(0f, t.pain - t.painRelief); t.fatigue = Mathf.Max(0f, t.fatigue - t.fatigueRelief);
            if (t.healthDrainPerHour > 0f && dh > 0f)
            {
                drainAccum += t.healthDrainPerHour * dh;
                if (drainAccum >= 2f) { float amt = drainAccum; drainAccum = 0f; Hurt(amt); }
            }
        }

        private void Hurt(float amount)
        {
            if (health == null || amount <= 0f) return;
            var at = root != null ? root : transform;
            health.TakeDamage(amount, at.position + Vector3.up * 1.2f, null, 0f);
        }

        private void Episode(ActiveAffliction a, string what)
        {
            if (logEpisodes) Debug.Log($"[Afflictions] {CharacterParts.NameOf(this)}: {what}" + (a != null && a.definition != null ? " - " + a.definition.Label : ""), this);
            OnAfflictionEpisode?.Invoke(a, what);
        }

        private void ResetTotals()
        {
            var t = totals;
            t.moveSpeedMult = t.staminaRegenMult = t.staminaCapMult = t.accuracyMult = t.hungerRateMult = 1f;
            t.aimSway = t.healthDrainPerHour = t.pain = t.fatigue = t.nausea = t.tremor = t.fever = 0f;
            t.blackoutChancePerHour = t.rageChancePerHour = t.noisesPerHour = t.fatigueRelief = t.painRelief = 0f;
            t.noSprint = false; t.contagious = false;
        }

        private void AddSymptoms(AfflictionSymptoms s, float w)
        {
            if (s == null || w <= 0f) return;
            var t = totals;
            t.moveSpeedMult *= Mathf.Lerp(1f, s.moveSpeedMult, w); t.staminaRegenMult *= Mathf.Lerp(1f, s.staminaRegenMult, w);
            t.staminaCapMult *= Mathf.Lerp(1f, s.staminaCapMult, w); t.accuracyMult *= Mathf.Lerp(1f, s.accuracyMult, w);
            t.hungerRateMult *= Mathf.Lerp(1f, s.hungerRateMult, w);
            t.aimSway += s.aimSway * w; t.healthDrainPerHour += s.healthDrainPerHour * w;
            t.pain = Mathf.Max(t.pain, s.pain * w); t.fatigue = Mathf.Max(t.fatigue, s.fatigue * w); t.nausea = Mathf.Max(t.nausea, s.nausea * w);
            t.tremor = Mathf.Max(t.tremor, s.tremor * w); t.fever = Mathf.Max(t.fever, s.fever * w);
            t.fatigueRelief = Mathf.Max(t.fatigueRelief, s.fatigueRelief * w); t.painRelief = Mathf.Max(t.painRelief, s.painRelief * w);
            t.blackoutChancePerHour += s.blackoutChancePerHour * w; t.rageChancePerHour += s.rageChancePerHour * w;
            t.noSprint |= s.noSprint && w > 0.5f; t.contagious |= s.contagious;
        }
    }
}
