// 2026-12-13 Claude: ported to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (day timer without a game clock; same script GUID, so the ZTopia data assets load).
// Wounds (2026-11-01 Claude, Master Design "Wounds", Farm B: Failed To Act / Survivor's Guilt). Long-term psychological injuries:
// an Origin (what caused it), Vulnerabilities (situations that aggravate it), Symptoms (stress, Hope, stat penalties) and a Recovery Path.
// WoundDefinition = the asset (Assets/-Data/Wounds); Wounds = the component on a survivor holding its wounds with state + severity.
// Vulnerabilities reuse the fear triggers: FearSensor treats each (wound, vulnerability) as a fear of the wound's severity, so the
// same detectors / zones / stacking / comfort apply. Symptoms: stat modifiers (CharacterStats.Get) while Fresh / Healing, and Hope
// lost per game day. Recovery: SetState (scripts / payoffs / later systems) - Fresh -> Healing -> Scarred (or Transformed into a trait).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ItsNotSoBad
{
    public enum WoundState { Fresh, Healing, Scarred, Transformed }

    [Serializable]
    public class WoundEntry
    {
        public WoundDefinition wound;
        public WoundState state = WoundState.Fresh;
        public FearSeverity severity = FearSeverity.Fearful;
        [Tooltip("Event that caused it (EventRecord id).")] public string originEvent = "";
    }

    [DisallowMultipleComponent]
    public class Wounds : MonoBehaviour
    {
        public List<WoundEntry> wounds = new List<WoundEntry>();
        private readonly Dictionary<(WoundDefinition, FearTrigger), FearDefinition> asFear = new Dictionary<(WoundDefinition, FearTrigger), FearDefinition>();
        private CharacterStats stats;
        [Tooltip("ParadiZe has no game clock yet: real seconds per game day for Hope loss (0 = off until a clock exists).")]
        [Min(0f)] public float fallbackSecondsPerDay = 0f;
        private float fallbackTimer;

        public static Wounds Of(Component c)
        {
            if (c == null) return null;
            var w = CharacterParts.Get<Wounds>(c); if (w != null) return w;   // 2026-11-08: root, parents or the "Character" child
            var s = CharacterStats.Of(c); if (s == null) return null; w = s.gameObject.AddComponent<Wounds>(); CharacterParts.Remember(w); return w;
        }

        public bool Has(string name) => wounds.Exists(w => w.wound != null && (w.wound.name == name || w.wound.DisplayName == name) && w.state != WoundState.Scarred);

        public WoundEntry Give(WoundDefinition w, FearSeverity severity, string originEvent = "")
        {
            if (w == null) return null;
            var e = wounds.Find(x => x.wound == w);
            if (e == null) { e = new WoundEntry { wound = w, severity = severity, originEvent = originEvent }; wounds.Add(e); }
            else if (severity > e.severity) e.severity = severity;
            e.state = WoundState.Fresh;
            return e;
        }

        public void SetState(string woundName, WoundState s) { foreach (var e in wounds) if (e.wound != null && (e.wound.name == woundName || e.wound.DisplayName == woundName)) e.state = s; }

        /// <summary> Stat modifiers from Fresh / Healing wounds (CharacterStats.Get adds these). </summary>
        public int ModifierFor(Stat s)
        {
            int v = 0;
            foreach (var e in wounds)
                if (e.wound != null && (e.state == WoundState.Fresh || e.state == WoundState.Healing))
                    foreach (var m in e.wound.statModifiers) if (m.stat == s) v += m.amount;
            return v;
        }

        /// <summary> Each active wound vulnerability as a fear (runtime only) - FearSensor runs them with the fears. </summary>
        public IEnumerable<FearEntry> AsFears()
        {
            foreach (var e in wounds)
            {
                if (e.wound == null || e.state == WoundState.Scarred || e.state == WoundState.Transformed) continue;
                foreach (var v in e.wound.vulnerabilities)
                {
                    if (!asFear.TryGetValue((e.wound, v), out var f) || f == null)
                    {
                        f = ScriptableObject.CreateInstance<FearDefinition>(); f.hideFlags = HideFlags.DontSave;
                        f.name = e.wound.DisplayName + " (" + v + ")"; f.displayName = f.name; f.trigger = v; f.autoDetect = true;
                        f.stressOnTrigger = e.wound.stressOnTrigger; f.stressPerSecond = e.wound.stressPerSecond; f.behavior = e.wound.behavior;
                        f.comfort = e.wound.comfort; f.cooldown = 30f;
                        asFear[(e.wound, v)] = f;
                    }
                    yield return new FearEntry { fear = f, severity = e.state == WoundState.Healing ? (FearSeverity)Mathf.Max(0, (int)e.severity - 1) : e.severity };
                }
            }
        }

        private void Update()
        {
            // ZTopia counted game days on its TimeManager; ParadiZe has no clock yet (2026-12-13), so days come from real time if set.
            if (fallbackSecondsPerDay <= 0f) return;
            fallbackTimer += Time.deltaTime; if (fallbackTimer < fallbackSecondsPerDay) return;
            double days = Math.Floor(fallbackTimer / fallbackSecondsPerDay); fallbackTimer -= (float)(days * fallbackSecondsPerDay);
            if (stats == null) stats = CharacterParts.Get<CharacterStats>(this); if (stats == null) return;
            float loss = 0f;
            foreach (var e in wounds) if (e.wound != null) loss += e.state == WoundState.Fresh ? e.wound.hopeLossPerDay : e.state == WoundState.Healing ? e.wound.hopeLossPerDay * 0.5f : 0f;
            if (loss > 0f) stats.AddHope(-(float)(loss * days));
        }
    }
}
