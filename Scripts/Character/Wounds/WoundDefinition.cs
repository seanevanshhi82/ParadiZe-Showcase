// 2026-12-13 Claude: ported unchanged to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (same script GUID, so the ZTopia data assets load).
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
    [CreateAssetMenu(fileName = "Wound", menuName = "Honestly/Survivors/Wound")]
    public class WoundDefinition : ScriptableObject
    {
        public string displayName = "";
        [TextArea(2, 4)] public string origin = "";
        [Header("Vulnerability - what aggravates it")]
        public List<FearTrigger> vulnerabilities = new List<FearTrigger>();
        [TextArea(1, 3)] public string vulnerabilityDetail = "";
        [Header("Symptoms")]
        [Min(0f)] public float stressOnTrigger = 10f;
        [Min(0f)] public float stressPerSecond = 0f;
        [Tooltip("Hope lost per game day while Fresh / Healing (half while Healing).")]
        [Min(0f)] public float hopeLossPerDay = 0f;
        [Tooltip("Stat changes while Fresh / Healing (e.g. Resolve -1 = crisis checks harder).")]
        public List<TraitDefinition.StatModifier> statModifiers = new List<TraitDefinition.StatModifier>();
        public FearBehavior behavior = FearBehavior.Freezes;
        [TextArea(1, 3)] public string symptomsDetail = "";
        [Header("Recovery")]
        [TextArea(1, 3)] public string recoveryPath = "";
        [Tooltip("Trait it can turn into when it heals well (Strengths, later).")]
        public string transformsInto = "";
        public FearComfort comfort = FearComfort.Companion;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    }

}
