// 2026-12-13 Claude: ported unchanged to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (same script GUID, so the ZTopia data assets load).
// Afflictions (2026-10-25, Sarge, Sean's spec): illnesses, infections, injuries, poisons, the Carrier stage and mental states.
//  - one asset per affliction (Create > Honestly > Health > Affliction), kept in Assets/-Data/Afflictions/<Category>/.
//  - minor ones pass on their own in time (Self Resolves + Duration Hours); treatments cure, shorten, ease, halt or only mask them.
//  - untreated ones can worsen into another affliction after N game hours (a dirty cut becomes an infection, an infection sepsis).
//  - survivors carry them in CharacterHealth (no extra component): AddAffliction / TreatAffliction / HasAffliction + the Affliction* multipliers.
//  - every field has a default and every reference may be left empty.
using System.Collections.Generic;
using UnityEngine;

namespace ItsNotSoBad
{
    public enum AfflictionCategory { Illness = 0, Infection = 1, Injury = 2, Carrier = 3, Poison = 4, Mental = 5, Other = 6 }
    /// <summary> Where a bitten living person is in the carrier stage (CharacterHealth). </summary>
    public enum CarrierCourse { None = 0, FastTurn = 1, Immune = 2, SlowTurn = 3, Halted = 4, Recovered = 5, AntiVirus = 6 }
    public enum AfflictionSeverity { Minor = 0, Moderate = 1, Severe = 2, Critical = 3 }
    /// <summary> What has to be true / done for a treatment to work (besides its item). </summary>
    public enum TreatmentCondition { None = 0, Rest = 1, Splint = 2, Cast = 3, Bandage = 4, Stitches = 5, Surgeon = 6, Isolation = 7, ColdCompress = 8, Cleaning = 9, Sleep = 10, Shade = 11, Hydration = 12 }
    /// <summary> What a treatment does to the affliction. </summary>
    public enum TreatmentEffect { Cures = 0, Shortens = 1, EasesSymptoms = 2, HaltsProgression = 3, MasksSymptoms = 4 }

    /// <summary> One way to treat an affliction. </summary>
    [System.Serializable]
    public class Treatment
    {
        public string name = "Treatment";
        [Tooltip("Item used up (empty = none needed, or not made yet - the name says what it is).")]
        public ItemDefinition requiredItem = null;
        [Tooltip("The remedy used (empty = none; its item / uses / side effects apply).")]
        public RemedyDefinition remedy = null;
        public TreatmentCondition requiredCondition = TreatmentCondition.None;
        public TreatmentEffect effect = TreatmentEffect.EasesSymptoms;
        [Range(0f, 1f)] public float strength = 0.5f;
        [Tooltip("Must be given within this many game hours of catching it (0 = any time).")]
        [Min(0f)] public float applyWithinHours = 0f;
        [Tooltip("How long Eases / Masks / Halts lasts in game hours (0 = for good).")]
        [Min(0f)] public float effectHours = 0f;

        public string Label => !string.IsNullOrEmpty(name) ? name : remedy != null ? remedy.Label : requiredItem != null ? requiredItem.name : requiredCondition.ToString();
    }

    /// <summary> Symptoms / stat effects (1 = no change for multipliers, 0 = none for amounts). </summary>
    [System.Serializable]
    public class AfflictionSymptoms
    {
        [Min(0f)] public float moveSpeedMult = 1f;
        [Min(0f)] public float staminaRegenMult = 1f;
        [Min(0f)] public float staminaCapMult = 1f;
        [Min(0f)] public float accuracyMult = 1f;
        [Tooltip("Extra aim sway (0 = none).")] [Min(0f)] public float aimSway = 0f;
        [Tooltip("Health lost per game hour.")] [Min(0f)] public float healthDrainPerHour = 0f;
        [Range(0f, 100f)] public float pain = 0f;
        [Range(0f, 100f)] public float fatigue = 0f;
        [Range(0f, 100f)] public float nausea = 0f;
        [Range(0f, 100f)] public float tremor = 0f;
        [Range(0f, 100f)] public float fever = 0f;
        [Tooltip("Chance per game hour of a blackout / daze.")] [Range(0f, 1f)] public float blackoutChancePerHour = 0f;
        [Tooltip("Chance per game hour of a rage outburst.")] [Range(0f, 1f)] public float rageChancePerHour = 0f;
        [Tooltip("Noises per game hour (coughs, sneezes, groans) - draws infected.")] [Min(0f)] public float noisesPerHour = 0f;
        [Min(0f)] public float noiseRadius = 8f;
        public string noiseLabel = "";
        public bool noSprint = false;
        [Tooltip("Can spread to people nearby.")] public bool contagious = false;
        [Tooltip("Buffs (remedies): takes this much fatigue away.")] [Range(0f, 100f)] public float fatigueRelief = 0f;
        [Tooltip("Buffs (remedies): takes this much pain away.")] [Range(0f, 100f)] public float painRelief = 0f;
        [Tooltip("Hunger / thirst speed x (appetite suppressants < 1).")] [Min(0f)] public float hungerRateMult = 1f;
    }

    [CreateAssetMenu(menuName = "Honestly/Health/Affliction", fileName = "Affliction")]
    public class AfflictionDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id = "";
        public string displayName = "Affliction";
        [TextArea(3, 10)] public string description = "";
        public AfflictionCategory category = AfflictionCategory.Illness;
        public AfflictionSeverity severity = AfflictionSeverity.Minor;

        [Header("Course")]
        [Tooltip("Passes on its own in time even untreated.")]
        public bool selfResolves = true;
        [Tooltip("Game hours it lasts untreated (random in range).")]
        public Vector2 durationHours = new Vector2(4f, 12f);
        [Tooltip("Can it be caught again while it is active (stacks / restarts).")]
        public bool restartOnReapply = true;

        [Header("Worsening")]
        public bool canWorsen = false;
        [Tooltip("What it becomes if left untreated (empty = it just gets worse).")]
        public AfflictionDefinition worsensInto = null;
        [Tooltip("Game hours untreated before it worsens.")]
        [Min(0f)] public float worsenAfterHours = 24f;
        [Tooltip("Keep this one when it worsens (a broken bone stays when infection sets in).")]
        public bool keepWhenWorsened = false;
        [Tooltip("Can kill when it runs its course untreated.")]
        public bool canKill = false;

        [Header("Symptoms")]
        public AfflictionSymptoms symptoms = new AfflictionSymptoms();

        [Header("Treatments")]
        public List<Treatment> treatments = new List<Treatment>();

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string Label => string.IsNullOrEmpty(displayName) ? name : displayName;
        public float RollDuration() => Mathf.Max(0.01f, Random.Range(Mathf.Min(durationHours.x, durationHours.y), Mathf.Max(durationHours.x, durationHours.y)));

        /// <summary> The treatment with this name (null = none). </summary>
        public Treatment FindTreatment(string treatmentName)
        {
            if (treatments == null || string.IsNullOrEmpty(treatmentName)) return null;
            foreach (var t in treatments) if (t != null && string.Equals(t.name, treatmentName, System.StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        /// <summary> The treatment using this remedy (null = none). </summary>
        public Treatment FindTreatment(RemedyDefinition r)
        {
            if (treatments == null || r == null) return null;
            foreach (var t in treatments) if (t != null && t.remedy == r) return t;
            return null;
        }

        /// <summary> The treatment using this item (null = none). </summary>
        public Treatment FindTreatment(ItemDefinition item)
        {
            if (treatments == null || item == null) return null;
            foreach (var t in treatments) if (t != null && t.requiredItem == item) return t;
            return null;
        }

        private void OnValidate()
        {
            if (symptoms == null) symptoms = new AfflictionSymptoms();
            if (treatments == null) treatments = new List<Treatment>();
            if (worsensInto == this) worsensInto = null;
        }
    }

    /// <summary> One affliction a character has right now (CharacterHealth keeps the list). </summary>
    [System.Serializable]
    public class ActiveAffliction
    {
        public AfflictionDefinition definition = null;
        [Tooltip("Game hours since it was caught.")] public float elapsedHours = 0f;
        [Tooltip("Game hours it lasts (rolled when caught).")] public float durationHours = 1f;
        [Tooltip("0-1 toward worsening.")] [Range(0f, 1f)] public float severityProgress = 0f;
        [Tooltip("0-1 how much the symptoms are eased right now.")] [Range(0f, 1f)] public float eased = 0f;
        public float easedHoursLeft = 0f;
        public bool masked = false;
        public float maskedHoursLeft = 0f;
        public bool halted = false;
        public float haltedHoursLeft = 0f;
        public bool treated = false;
        public bool worsened = false;
        public bool cured = false;
        public List<string> treatmentsGiven = new List<string>();

        public bool IsValid => definition != null && !cured;
        public float Remaining => Mathf.Max(0f, durationHours - elapsedHours);
        /// <summary> How strongly the symptoms show (0 = masked / eased away). </summary>
        public float SymptomWeight => masked ? 0f : Mathf.Clamp01(1f - eased);
    }
}
