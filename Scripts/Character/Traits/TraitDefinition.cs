// 2026-12-13 Claude: ported unchanged to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (same script GUID, so the ZTopia data assets load).
// Survivor trait (2026-10-27 Claude, Team Discussion task queue item 5). One asset per trait in Assets/-Data/Traits, built from
// Docs/Survivor-Traits.md (190 traits) by Honestly > Data > Build Trait Assets (also runs ONCE by itself after the next compile;
// report: Assets/-Data/Trait Assets Report.txt). Re-running keeps anything set by hand on existing assets (only fills blanks).
// A character holds its traits in CharacterStats.traits. DATA ONLY: gameplay effects get wired one system at a time later
// ("Ties into" says where). Stat Modifiers are added to CharacterStats.Get(stat). Temperament Lean is a suggested starting lean
// for new characters (CharacterStats does not apply it by itself).
using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
#endif

namespace ItsNotSoBad
{
    /// <summary> Trait categories (Sean's design lock, 2026-10-31). Unsorted = not given one yet. </summary>
    public enum TraitCategory { Unsorted = 0, Background = 1, Personality = 2, Habit = 3, Talent = 4, Mental = 5, Condition = 6 }

    [CreateAssetMenu(fileName = "Trait", menuName = "Honestly/Survivors/Trait")]
    public class TraitDefinition : ScriptableObject
    {
        [Serializable]
        public struct StatModifier
        {
            public Stat stat;
            [Tooltip("Added to the stat (e.g. +2, -1).")]
            public int amount;
        }

        [Serializable]
        public struct TemperamentLean
        {
            public Temperament scale;
            [Tooltip("-1 = first word (Bold, Selfless, Merciful, Trusting) .. +1 = second word.")]
            [Range(-1f, 1f)] public float lean;
        }

        [Tooltip("Shown name. Empty = the asset name.")]
        public string displayName = "";
        [TextArea(2, 4)] public string description = "";
        [Tooltip("Design category (2026-10-31): Background (life before, permanent), Personality (who they are), Habit (can change over time), " +
                 "Talent (grows with experience), Mental (the mind), Condition (body / health).")]
        public TraitCategory kind = TraitCategory.Unsorted;
        [Tooltip("Group heading in Survivor-Traits.md (Food and needs, Combat, ...). Kept for sorting; Kind is the design category.")]
        public string category = "";
        [Tooltip("# in Sean's list (Survivor-Traits.md).")]
        public int number;
        [Tooltip("Existing system it plugs into (from Survivor-Traits.md). Blank = needs a new system first.")]
        public string tiesInto = "";
        [Tooltip("Added to CharacterStats.Get().")]
        public List<StatModifier> statModifiers = new List<StatModifier>();
        [Tooltip("Suggested starting temperament for a character made with this trait (not applied automatically).")]
        public List<TemperamentLean> temperamentLeans = new List<TemperamentLean>();
        [Tooltip("Free tags for dialogue / systems (e.g. Stealth, Social, Medical).")]
        public List<string> tags = new List<string>();
        [Tooltip("Traits that can't be held together with this one (CharacterStats.AddTrait refuses them).")]
        public List<TraitDefinition> opposites = new List<TraitDefinition>();
        [Tooltip("Off = hidden from the player until discovered (for later).")]
        public bool knownAtStart = true;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

        /// <summary> Total modifier this trait gives a stat. </summary>
        public int ModifierFor(Stat s)
        {
            int v = 0;
            if (statModifiers != null) foreach (var m in statModifiers) if (m.stat == s) v += m.amount;
            return v;
        }

        public bool HasTag(string tag)
        {
            if (tags == null || string.IsNullOrEmpty(tag)) return false;
            foreach (var t in tags) if (string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

#if UNITY_EDITOR
        // ------------------------------------------------------------------ editor: build the assets from Docs/Survivor-Traits.md
        const string Folder = "Assets/-Data/Traits";
        const string ReportPath = "Assets/-Data/Trait Assets Report.txt";
        const string Version = "v1";
        const string AutoRunPref = "Ztopia.TraitAssets.v1";

        // ------------------------------------------------------------------ 2026-11-01 (Sean's trait review)
        /// <summary> Traits retired because another layer already covers them: Optimistic = Outlook Expectation Optimistic,
        /// Cautious = the Bold-Cautious temperament. CharacterStats.HasTrait("Optimistic" / "Cautious") answers from those instead. </summary>
        public static readonly string[] Retired = { "Optimistic", "Cautious" };

        /// <summary> Stat-in-disguise traits carry a real stat modifier (applied in CharacterStats.Get, clamped 1-10). Only set when the
        /// trait has no modifiers yet, so hand-set values stay. </summary>
        static readonly (string trait, Stat stat, int amount)[] DefaultModifiers =
        {
            ("Keen Eyes", Stat.Awareness, 1), ("Sharp Hearing", Stat.Awareness, 1), ("Hardy", Stat.Endurance, 1),
            ("Lucky", Stat.Luck, 1), ("Unlucky", Stat.Luck, -1),
        };

        public static string ApplyDefaultModifiers()
        {
            int set = 0; var sb = new StringBuilder("Stat modifiers (only on traits with none yet):");
            foreach (var (trait, stat, amount) in DefaultModifiers)
            {
                var t = AssetDatabase.LoadAssetAtPath<TraitDefinition>($"{Folder}/{trait}.asset");
                if (t == null) { sb.Append($" {trait} missing;"); continue; }
                if (t.statModifiers != null && t.statModifiers.Count > 0) { sb.Append($" {trait} kept;"); continue; }
                t.statModifiers = new List<StatModifier> { new StatModifier { stat = stat, amount = amount } };
                EditorUtility.SetDirty(t); set++; sb.Append($" {trait} {(amount > 0 ? "+" : "")}{amount} {stat};");
            }
            AssetDatabase.SaveAssets();
            return sb.ToString() + $" ({set} set)";
        }

        public static void BuildTraitAssets()
        {
            var report = new StringBuilder();
            report.AppendLine($"=== Ztopia Trait Assets {Version} - {DateTime.Now:yyyy-MM-dd HH:mm} ===");
            string doc = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "Survivor-Traits.md"));
            if (!File.Exists(doc)) { report.AppendLine("Docs/Survivor-Traits.md not found - nothing built."); Write(report); return; }

            if (!AssetDatabase.IsValidFolder("Assets/-Data")) AssetDatabase.CreateFolder("Assets", "-Data");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/-Data", "Traits");

            var row = new Regex(@"^\|\s*(\d+)\s*\|\s*([^|]+?)\s*\|\s*([^|]*?)\s*\|\s*([^|]*?)\s*\|\s*$");
            var head = new Regex(@"^##\s+(.+?)\s*\(\d+\)\s*$");
            string cat = ""; int made = 0, kept = 0, filled = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in File.ReadAllLines(doc))
            {
                string line = raw.TrimEnd('\r');
                if (line.StartsWith("## Removed") || line.StartsWith("## To do")) break;   // past the kept traits
                var h = head.Match(line);
                if (h.Success) { cat = h.Groups[1].Value; continue; }
                if (cat == "") continue;
                var m = row.Match(line);
                if (!m.Success) continue;
                string traitName = m.Groups[2].Value.Trim();
                if (Array.IndexOf(FearDefinition.FormerTraits, traitName) >= 0) { report.AppendLine($"  {traitName} is a Fear now (Assets/-Data/Fears) - skipped"); continue; }
                if (Array.IndexOf(Retired, traitName) >= 0) { report.AppendLine($"  {traitName} retired 2026-11-01 (duplicate of outlook / temperament) - skipped"); continue; }
                if (!seen.Add(traitName)) { report.AppendLine($"  duplicate name skipped: {traitName}"); continue; }
                string file = Regex.Replace(traitName, @"[\\/:*?""<>|]", "-");
                string path = $"{Folder}/{file}.asset";
                var t = AssetDatabase.LoadAssetAtPath<TraitDefinition>(path);
                bool isNew = t == null;
                if (isNew) { t = CreateInstance<TraitDefinition>(); AssetDatabase.CreateAsset(t, path); made++; }
                else kept++;
                bool changed = isNew;
                if (string.IsNullOrEmpty(t.displayName)) { t.displayName = traitName; changed = true; }
                if (string.IsNullOrEmpty(t.description)) { t.description = m.Groups[3].Value.Trim(); changed = true; }
                if (string.IsNullOrEmpty(t.category)) { t.category = cat; changed = true; }
                if (t.number == 0 && int.TryParse(m.Groups[1].Value, out int num)) { t.number = num; changed = true; }
                if (t.kind == TraitCategory.Unsorted) { t.kind = KindFor(traitName, cat); changed = true; }
                if (string.IsNullOrEmpty(t.tiesInto)) { t.tiesInto = m.Groups[4].Value.Trim(); changed = true; }
                if (changed) { EditorUtility.SetDirty(t); if (!isNew) filled++; }
            }
            AssetDatabase.SaveAssets();
            report.AppendLine($"--- {made} trait assets made, {kept} already there ({filled} had blanks filled) in {Folder}. Hand-set values are never overwritten.");
            report.AppendLine(ApplyDefaultModifiers());
            report.AppendLine("Temperament leans / opposites are left empty on purpose (data only - no rebalance yet).");
            Write(report);
            Debug.Log($"[Traits] {made} made, {kept} existing. Report: {ReportPath}");
        }

        // ------------------------------------------------------------------ editor: design categories (2026-10-31)
        // Each Survivor-Traits.md group has a default; the names below override it. Sean's own examples from the Master Design doc
        // are followed exactly; the rest are Claude's calls (listed in Docs/Trait Categories - Judgment Calls.md).
        static readonly Dictionary<string, TraitCategory> GroupDefault = new Dictionary<string, TraitCategory>(StringComparer.OrdinalIgnoreCase)
        {
            { "Food and needs", TraitCategory.Habit }, { "Sleep and rest", TraitCategory.Habit }, { "Movement and stealth", TraitCategory.Talent },
            { "Luck, items and memory", TraitCategory.Habit }, { "Mind and nerves", TraitCategory.Mental }, { "Social and personality", TraitCategory.Personality },
            { "Combat", TraitCategory.Talent }, { "Body and health", TraitCategory.Condition }, { "Senses", TraitCategory.Condition },
            { "Driving and vehicles", TraitCategory.Talent }, { "Swimming and climbing", TraitCategory.Talent }, { "Camping and wilderness", TraitCategory.Talent },
            { "Crafting and repair", TraitCategory.Talent },
        };
        static readonly Dictionary<string, TraitCategory> NameOverride = new Dictionary<string, TraitCategory>(StringComparer.OrdinalIgnoreCase)
        {
            // Background - life before / where they come from
            { "City Kid", TraitCategory.Background }, { "Bushcrafter", TraitCategory.Background }, { "Street Smart", TraitCategory.Background },
            { "Book Smart", TraitCategory.Background }, { "City Driver", TraitCategory.Background }, { "Lost in Woods", TraitCategory.Background },
            { "Fish Out of Water", TraitCategory.Background }, { "Tech Illiterate", TraitCategory.Background },
            // Personality
            { "Lazy", TraitCategory.Personality }, { "Hyperactive", TraitCategory.Personality }, { "Reckless", TraitCategory.Personality },
            { "Cautious", TraitCategory.Personality }, { "Aggressive", TraitCategory.Personality }, { "Overconfident", TraitCategory.Personality },
            { "Hot-Headed", TraitCategory.Personality }, { "Methodical", TraitCategory.Personality }, { "Cold-Blooded", TraitCategory.Personality },
            { "Optimistic", TraitCategory.Personality }, { "Addictive Personality", TraitCategory.Personality }, { "Perfectionist", TraitCategory.Personality },
            { "Storm Chaser", TraitCategory.Personality },
            // Habit
            { "Kleptomaniac", TraitCategory.Habit }, { "Trigger Happy", TraitCategory.Habit }, { "Heavy Footed", TraitCategory.Habit },
            { "Stands Out", TraitCategory.Habit }, { "Reckless Driver", TraitCategory.Habit }, { "Cautious Driver", TraitCategory.Habit },
            { "Road Rage", TraitCategory.Habit }, { "Gas Guzzler", TraitCategory.Habit }, { "Parts Hoarder", TraitCategory.Habit },
            { "Stuck in Mud", TraitCategory.Habit }, { "Knot Mess", TraitCategory.Habit }, { "Cautious Climber", TraitCategory.Habit },
            { "Free Solo", TraitCategory.Habit }, { "Tent Tangle", TraitCategory.Habit }, { "Wet Wood", TraitCategory.Habit },
            { "Early Packer", TraitCategory.Habit }, { "Trap Trigger", TraitCategory.Habit }, { "Quiet Camper", TraitCategory.Habit },
            { "Leaky Roof", TraitCategory.Habit }, { "Directionally Challenged", TraitCategory.Habit }, { "Compass Broken", TraitCategory.Habit },
            { "Smoke Signal", TraitCategory.Habit }, { "Campsite Organizer", TraitCategory.Habit }, { "Messy Camper", TraitCategory.Habit },
            { "Butter Fingers", TraitCategory.Habit }, { "Wasteful Builder", TraitCategory.Habit }, { "Jury Rigger", TraitCategory.Habit },
            { "All Thumbs", TraitCategory.Habit }, { "Over-Engineer", TraitCategory.Habit }, { "Broken Tools", TraitCategory.Habit },
            // Talent
            { "Forager", TraitCategory.Talent }, { "Ration Master", TraitCategory.Talent }, { "Photographic Memory", TraitCategory.Talent },
            { "Resourceful", TraitCategory.Talent }, { "Pack Mule", TraitCategory.Talent },
            // Mental
            { "Germaphobe", TraitCategory.Mental }, { "Forgetful", TraitCategory.Mental }, { "Pyromaniac", TraitCategory.Mental },
            // Condition - the body / something they're stuck with
            { "Bottomless Pit", TraitCategory.Condition }, { "Addict", TraitCategory.Condition }, { "Iron Stomach", TraitCategory.Condition },
            { "Allergic", TraitCategory.Condition }, { "Food Sensitive", TraitCategory.Condition }, { "Slow Metabolism", TraitCategory.Condition },
            { "Fast Metabolism", TraitCategory.Condition }, { "Resistant", TraitCategory.Condition }, { "Insomniac", TraitCategory.Condition },
            { "Sleeps Cold", TraitCategory.Condition }, { "Clumsy", TraitCategory.Condition }, { "Loud Breather", TraitCategory.Condition },
            { "Flat Footed", TraitCategory.Condition }, { "Bogged Down", TraitCategory.Condition }, { "Lucky", TraitCategory.Condition },
            { "Unlucky", TraitCategory.Condition }, { "Weak Grip", TraitCategory.Condition }, { "Headlight Blind", TraitCategory.Condition },
            { "Heavy in Water", TraitCategory.Condition }, { "Buoyant", TraitCategory.Condition }, { "Slippery Hands", TraitCategory.Condition },
            { "Cramp Prone", TraitCategory.Condition }, { "Bug Magnet", TraitCategory.Condition },
        };

        public static TraitCategory KindFor(string traitName, string group)
        {
            if (NameOverride.TryGetValue(traitName ?? "", out var k)) return k;
            if (GroupDefault.TryGetValue(group ?? "", out k)) return k;
            return TraitCategory.Unsorted;
        }

        /// <summary> Gives every trait asset with no Kind yet its category (hand-set ones are kept). Runs once by itself (v2). </summary>
        public static void SortTraitCategories()
        {
            int set = 0, kept = 0; var unsorted = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:TraitDefinition", new[] { Folder }))
            {
                var t = AssetDatabase.LoadAssetAtPath<TraitDefinition>(AssetDatabase.GUIDToAssetPath(g));
                if (t == null) continue;
                if (t.kind != TraitCategory.Unsorted) { kept++; continue; }
                t.kind = KindFor(t.DisplayName, t.category);
                if (t.kind == TraitCategory.Unsorted) unsorted.Add(t.DisplayName); else { set++; EditorUtility.SetDirty(t); }
            }
            AssetDatabase.SaveAssets();
            var r = new StringBuilder($"=== Ztopia Trait Categories v2 - {DateTime.Now:yyyy-MM-dd HH:mm} ===\n--- {set} sorted, {kept} already had a category.\n");
            if (unsorted.Count > 0) r.AppendLine("  still Unsorted: " + string.Join(", ", unsorted));
            Write(r);
            Debug.Log($"[Traits] categories: {set} sorted, {kept} kept, {unsorted.Count} unsorted.");
        }

        static void Write(StringBuilder report)
        {
            try
            {
                string old = File.Exists(ReportPath) ? File.ReadAllText(ReportPath) : "";
                File.WriteAllText(ReportPath, old + report.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n") + "\r\n");
                AssetDatabase.ImportAsset(ReportPath);
            }
            catch (Exception e) { Debug.LogWarning("[Traits] couldn't write the report: " + e.Message); }
        }
#endif
    }
}
