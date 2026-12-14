// 2026-12-13 Claude: ported unchanged to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (same script GUID, so the ZTopia data assets load).
// Remedies (2026-10-25, Sarge, Sean's spec): medications, cures, folk remedies, procedures and supplies.
//  - one asset per remedy (Create > Honestly > Health > Remedy), in Assets/-Data/Afflictions/Remedies/.
//  - Helps With: the afflictions it treats (also linked from each AfflictionDefinition's Treatments).
//  - its own effects while it works (buffs / side effects), then an optional crash; addiction and overdose chances.
//  - CharacterHealth.UseRemedy(remedy) applies it. Every field has a default; every reference may be empty.
using System.Collections.Generic;
using UnityEngine;

namespace ItsNotSoBad
{
    public enum RemedyCategory { Medication = 0, Cure = 1, FolkRemedy = 2, Procedure = 3, Supply = 4 }
    /// <summary> What a remedy does to the carrier course (CharacterHealth.Carrier). </summary>
    public enum CarrierRemedy { None = 0, CuresBeforeStage1 = 1, HaltsIfEarly = 2, ForcesRecovery = 3, MasksAndTaints = 4 }

    /// <summary> One affliction a remedy helps with. </summary>
    [System.Serializable]
    public class RemedyHelp
    {
        public AfflictionDefinition affliction = null;
        public TreatmentEffect effect = TreatmentEffect.EasesSymptoms;
        [Range(0f, 1f)] public float strength = 0.5f;
        [Tooltip("Must be given within this many game hours of catching it (0 = any time).")] [Min(0f)] public float applyWithinHours = 0f;
    }

    [CreateAssetMenu(menuName = "Honestly/Health/Remedy", fileName = "Remedy")]
    public class RemedyDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id = "";
        public string displayName = "Remedy";
        [TextArea(3, 10)] public string description = "";
        public RemedyCategory category = RemedyCategory.Medication;
        [Tooltip("The inventory item (empty = not an item / not made yet).")]
        public ItemDefinition item = null;
        [Tooltip("Doses / uses per item.")] [Min(1)] public int usesPerItem = 1;
        public TreatmentCondition requiredCondition = TreatmentCondition.None;
        [Tooltip("What it does to a carrier (bitten, not yet turned).")]
        public CarrierRemedy carrierEffect = CarrierRemedy.None;
        [Tooltip("Halts If Early: only within this many game hours of the bite (0 = any time).")]
        [Min(0f)] public float carrierEarlyHours = 24f;

        [Header("Helps With")]
        public List<RemedyHelp> helpsWith = new List<RemedyHelp>();

        [Header("Own Effects (buffs / side effects)")]
        public AfflictionSymptoms effects = new AfflictionSymptoms();
        [Tooltip("Game hours its own effects last.")] [Min(0f)] public float effectHours = 4f;
        [Tooltip("Caught when it wears off (a stimulant crash). Empty = none.")]
        public AfflictionDefinition crashAffliction = null;
        [Range(0f, 1f)] public float crashChance = 0f;
        [Tooltip("Caught on use (the AntiVirus shot makes an airborne carrier). Empty = none.")]
        public AfflictionDefinition causesAffliction = null;
        [Range(0f, 1f)] public float causesChance = 1f;

        [Header("Addiction / Overdose")]
        [Range(0f, 1f)] public float addictionChance = 0f;
        public AfflictionDefinition addictionAffliction = null;
        [Tooltip("Doses inside the overdose window before overdosing (0 = cannot overdose).")] [Min(0)] public int overdoseDoses = 0;
        [Min(0f)] public float overdoseWindowHours = 6f;
        public AfflictionDefinition overdoseAffliction = null;
        [Tooltip("Health lost on an overdose.")] [Min(0f)] public float overdoseDamage = 0f;

        [Header("Wounds (2026-10-28 b)")]
        [Tooltip("Stops any bleeding at once (Cauterize). Bandage / Suture Kit stop it through their Arrow Wound treatment.")]
        public bool stopsBleeding = false;
        [Tooltip("Health lost when it is used (Cauterize burns). 0 = none.")]
        [Min(0f)] public float useDamage = 0f;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

        /// <summary> What it does to this affliction (null = nothing). </summary>
        public RemedyHelp HelpFor(AfflictionDefinition a)
        {
            if (helpsWith == null || a == null) return null;
            foreach (var h in helpsWith) if (h != null && h.affliction == a) return h;
            return null;
        }

        private void OnValidate()
        {
            if (effects == null) effects = new AfflictionSymptoms();
            if (helpsWith == null) helpsWith = new List<RemedyHelp>();
        }
    }

    /// <summary> A remedy working on a character right now (CharacterHealth keeps the list). </summary>
    [System.Serializable]
    public class ActiveRemedy
    {
        public RemedyDefinition remedy = null;
        public float hoursLeft = 0f;
        public float takenAtHours = 0f;
    }
}
