// Character stats, traits, outlook and temperament (2026-10-27 Claude, Team Discussion task queue items 4 + 5).
// 2026-12-13 Claude: ported to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (replaces the EventCompat stand-in).
//   ParadiZe changes: no SurvivorCombat Strength sync; Awake adds FearSensor / Wounds / Afflictions to survivors (MAnimal roots);
//   the player = PlayerFocus.Player(); Check terms for systems not ported yet (skill / perk / life / missing / generation / hobby /
//   occupation / opinion / memory) log once and read false; new term "affliction:Name".
// ONE component on the character ROOT (next to SurvivorMovement / CharacterHealth). DATA ONLY for now: nothing in gameplay reads
// these yet (ZTopia synced Strength to SurvivorCombat; ParadiZe does not). No rebalance.
//
//  Stats (1-10, 5 = average, 10 = among the best in the world - 2026-10-30, Sean; was 1-20 / 10): Strength, Reflexes, Agility, Endurance,
//    Dexterity, Awareness, Book Smarts, Street Smarts, Resolve, Composure, Influence, Immunity, Luck. Get(stat) = base + every trait's modifier.
//    (2026-10-31 design lock: Grit + Willpower + Mental Toughness -> Resolve, Command -> Influence, Hope -> a meter. Old names still work in Check.)
//  Meters (2026-10-31, store / clamp / read only - nothing raises them yet): Stress 0-100 (StressState), Hope 0-100, Trauma (hidden).
//  Level-up: AddXP(xp) -> Level goes up every XP To Next (grows by XP Growth) and gives Points Per Level unspent points;
//    SpendPoint(stat) puts one into a stat (max Stat Max).
//  Traits: TraitDefinition assets (Assets/-Data/Traits, built from Docs/Survivor-Traits.md). HasTrait("Quiet").
//  Outlook: Expectation (Optimistic / Realistic / Pessimistic / Fatalistic) + Worldview (Idealist / Realist / Cynic).
//  Temperament: four scales, -1 .. +1. Negative = the FIRST word, positive = the SECOND word:
//    Bold (-1) .. Cautious (+1), Selfless .. Selfish, Merciful .. Ruthless, Trusting .. Suspicious. 0 = in the middle.
//  Hooks: OnStatChanged, OnLevelUp, OnTraitsChanged, OnTemperamentChanged (C# events) for other scripts to listen to.
//  Stat bonuses for formulas: StatCurve (Assets/-Data/Resources/StatCurve.asset). Dialogue gating: Check("Resolve >= 6"), Check("stress >= 50"), Check("stress:Fraying"), Check("hope < 30"), Check("trait:Quiet"), Check("!trait:Heavy Footed"), Check("outlook:Optimistic"),
//    Check("worldview:Cynic"), Check("Bold >= 0.3"), Check("Ruthless > 0.5"), Check("level >= 3"), and "a & b" / "a | b".
//    Same rules as Requirement lists set in the Inspector (MeetsAll). Made for Ink conditions later (task item 9).
// Get one from code: CharacterStats.Of(anyPartOfCharacter) (adds it on the root if it is missing).
// 2026-11-08 (Character child): on survivors this lives on the "Character" child; Of / CharacterParts.Get find it from any part.
// Own-object lookups (SurvivorMovement, SurvivorCombat, Wounds, CharacterSkills, ...) go through CharacterParts / CharRoot.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Serialization;
using MalbersAnimations.Controller;
using ParadiZe.CameraSystem;

namespace ItsNotSoBad
{
    // 2026-10-31 (Sean, design lock): 13 stats. Grit + Willpower + Mental Toughness -> Resolve ("I keep going", Grit's old number 7),
    // Command -> Influence (same number 8), Hope -> a meter (below). The numbers of the kept stats never change (saved data stays valid).
    public enum Stat { Strength = 0, Reflexes = 1, StreetSmarts = 2, BookSmarts = 3, Endurance = 5, Resolve = 7, Influence = 8, Awareness = 9, Agility = 10, Immunity = 11, Composure = 12, Dexterity = 13, Luck = 14 }
    /// <summary> Realistic added 2026-10-31 (number 3 so saved Pessimistic / Fatalistic stay what they were). </summary>
    public enum Expectation { Optimistic = 0, Realistic = 3, Pessimistic = 1, Fatalistic = 2 }
    /// <summary> Stress meter states (Sean 2026-10-31): 0-24 Steady, 25-49 Tense, 50-74 Strained, 75-99 Fraying, 100 Breaking Point. </summary>
    public enum StressState { Steady, Tense, Strained, Fraying, BreakingPoint }
    public enum Worldview { Idealist, Realist, Cynic }
    /// <summary> Temperament scales. Value -1 = the first word, +1 = the second word. </summary>
    public enum Temperament { BoldCautious, SelflessSelfish, MercifulRuthless, TrustingSuspicious }
    public enum Compare { AtLeast, AtMost, Above, Below, Equal, NotEqual }

    /// <summary> One condition for dialogue / events. Lists of these are ANDed (MeetsAll). </summary>
    [Serializable]
    public class Requirement
    {
        public enum Kind { Stat, HasTrait, LacksTrait, Expectation, Worldview, Temperament, Level }
        public Kind kind = Kind.Stat;
        [Tooltip("Stat: which stat.")] public Stat stat = Stat.Resolve;
        [Tooltip("HasTrait / LacksTrait: trait name (as in Survivor-Traits.md).")] public string trait = "";
        [Tooltip("Expectation kind: which one.")] public Expectation expectation = Expectation.Optimistic;
        [Tooltip("Worldview kind: which one.")] public Worldview worldview = Worldview.Realist;
        [Tooltip("Temperament kind: which scale (-1 first word .. +1 second word).")] public Temperament temperament = Temperament.BoldCautious;
        [Tooltip("Stat / Temperament / Level: how to compare with Value.")] public Compare compare = Compare.AtLeast;
        [Tooltip("Stat / Temperament / Level: the number to compare with.")] public float value = 5f;
    }

    [DisallowMultipleComponent]
    public class CharacterStats : MonoBehaviour
    {
        public const int StatCount = 13;
        /// <summary> Every stat, in display order (index i pairs with StatNames[i]). Use these instead of (Stat)i - the enum has gaps. </summary>
        public static readonly Stat[] AllStats = { Stat.Strength, Stat.Reflexes, Stat.Agility, Stat.Endurance, Stat.Dexterity, Stat.Awareness, Stat.BookSmarts, Stat.StreetSmarts, Stat.Resolve, Stat.Composure, Stat.Influence, Stat.Immunity, Stat.Luck };
        public static readonly string[] StatNames = { "Strength", "Reflexes", "Agility", "Endurance", "Dexterity", "Awareness", "Book Smarts", "Street Smarts", "Resolve", "Composure", "Influence", "Immunity", "Luck" };
        public static string NameOf(Stat s) { int i = System.Array.IndexOf(AllStats, s); return i >= 0 ? StatNames[i] : s.ToString(); }

        [Header("Stats (1-10, 5 = average; 2026-10-30 was 1-20)")]
        [Range(1, 10)] public int strength = 5;
        [Range(1, 10)] public int reflexes = 5;
        [Range(1, 10)] public int agility = 5;
        [Range(1, 10)] public int endurance = 5;
        [Range(1, 10)] public int dexterity = 5;
        [Range(1, 10)] public int awareness = 5;
        [Range(1, 10)] public int bookSmarts = 5;
        [Range(1, 10)] public int streetSmarts = 5;
        [Tooltip("\"I keep going\": fear / panic resistance, sticking with hard tasks, resisting surrender, continuing under pain, mental pressure checks. (2026-10-31: replaces Grit, Willpower and Mental Toughness.)")]
        [FormerlySerializedAs("grit")] [Range(1, 10)] public int resolve = 5;
        [Tooltip("\"I keep my cool\": accuracy under stress, mistakes under pressure, emotional outbursts, precision.")]
        [Range(1, 10)] public int composure = 5;
        [Tooltip("Will others follow me? Leadership, negotiation, persuasion. (2026-10-31: was Command.)")]
        [FormerlySerializedAs("command")] [Range(1, 10)] public int influence = 5;
        [Range(1, 10)] public int immunity = 5;
        [Range(1, 10)] public int luck = 5;
        [Tooltip("Highest a stat can go (base + traits).")]
        public int statMax = 10;

        [Header("Meters (2026-10-31: stored only, nothing raises or lowers them yet)")]
        [Tooltip("Stress 0-100. 0-24 Steady, 25-49 Tense, 50-74 Strained, 75-99 Fraying, 100 Breaking Point.")]
        [Range(0f, 100f)] public float stress = 0f;
        [Tooltip("Hope 0-100 (was a stat until 2026-10-31). Goes up and down with what happens; low Hope will feed Stress later.")]
        [Range(0f, 100f)] public float hopeMeter = 50f;   // not "hope": that name held the old 1-10 Hope stat in saved prefabs
        [Tooltip("Hidden. Builds from repeated breaking points / terrible events (later). The player never sees this number.")]
        [Min(0f)] public float trauma = 0f;
        [Tooltip("Where each Stress state starts (Tense, Strained, Fraying, Breaking Point).")]
        public float tenseAt = 25f, strainedAt = 50f, frayingAt = 75f, breakingAt = 100f;

        /// <summary> (old, new) </summary>
        public event Action<float, float> OnStressChanged;
        /// <summary> (old state, new state) </summary>
        public event Action<StressState, StressState> OnStressStateChanged;
        /// <summary> (old, new) </summary>
        public event Action<float, float> OnHopeChanged;

        public StressState StressNow => StateFor(stress);
        public StressState StateFor(float s) => s >= breakingAt ? StressState.BreakingPoint : s >= frayingAt ? StressState.Fraying
                                              : s >= strainedAt ? StressState.Strained : s >= tenseAt ? StressState.Tense : StressState.Steady;
        public void SetStress(float v)
        {
            v = Mathf.Clamp(v, 0f, 100f); float old = stress; if (Mathf.Approximately(old, v)) return;
            var olds = StateFor(old); stress = v; OnStressChanged?.Invoke(old, v);
            var news = StateFor(v); if (news != olds) OnStressStateChanged?.Invoke(olds, news);
        }
        public void AddStress(float by) => SetStress(stress + by);
        public void SetHope(float v) { v = Mathf.Clamp(v, 0f, 100f); float old = hopeMeter; if (Mathf.Approximately(old, v)) return; hopeMeter = v; OnHopeChanged?.Invoke(old, v); }
        public void AddHope(float by) => SetHope(hopeMeter + by);
        public void AddTrauma(float by) => trauma = Mathf.Max(0f, trauma + by);

        // 2026-11-05 Claude (Sean's Farm Event stress table): how this survivor takes and sheds Stress. 1 = normal.
        [Header("Stress response (2026-11-05, prototype values)")]
        [Tooltip("Multiplier on Stress gained from fears / the world (FearSensor). High resistance = below 1 (0.75), Low = above 1 (1.25). Scripted event Stress steps ignore it.")]
        [Min(0f)] public float stressResistance = 1f;
        [Tooltip("Multiplier on Stress recovery (FearSensor calm drain). High recovery = 1.5, Medium = 1, Low = 0.5.")]
        [Min(0f)] public float stressRecovery = 1f;
        /// <summary> While true, Stress does not drain by itself (set by a running HistoryEventRunner until its result fade). Not saved. </summary>
        [NonSerialized] public bool holdStressRecovery;

        // 2026-11-05 Claude: prototype personality scales from Sean's Farm Event table (Planner, Community, Hopeful, Individualistic,
        // Assertive, Honest, Pragmatic ...). Plain point totals, one per word (no opposite pairs yet), separate from the four temperament
        // scales. Read by Check("scale:Planner >= 5") style code later; for now they show in the Inspector so playtests make data.
        [Serializable]
        public class ScalePoints
        {
            public string name = "";
            public float points = 0f;
            public ScalePoints() { }
            public ScalePoints(string n, float p) { name = n; points = p; }
        }
        [Header("Prototype scales (2026-11-05, points)")]
        public List<ScalePoints> prototypeScales = new List<ScalePoints>();

        /// <summary> Points on a prototype scale (0 when never nudged). </summary>
        public float ScaleOf(string word)
        {
            if (string.IsNullOrEmpty(word) || prototypeScales == null) return 0f;
            foreach (var e in prototypeScales) if (e != null && string.Equals(e.name, word.Trim(), StringComparison.OrdinalIgnoreCase)) return e.points;
            return 0f;
        }

        /// <summary> Adds points to a prototype scale (creates it on first use). </summary>
        public void NudgeScale(string word, float points)
        {
            if (string.IsNullOrEmpty(word)) return;
            if (prototypeScales == null) prototypeScales = new List<ScalePoints>();
            string w = word.Trim();
            foreach (var e in prototypeScales) if (e != null && string.Equals(e.name, w, StringComparison.OrdinalIgnoreCase)) { e.points += points; return; }
            prototypeScales.Add(new ScalePoints(w, points));
        }

        [Header("Level-up")]
        [Min(1)] public int level = 1;
        [Min(0f)] public float xp = 0f;
        [Tooltip("XP for level 1 -> 2.")]
        [Min(1f)] public float xpToNext = 100f;
        [Tooltip("Each level needs this much more XP than the last (1.25 = +25%).")]
        [Min(1f)] public float xpGrowth = 1.25f;
        [Tooltip("Unspent points given per level.")]
        [Min(0)] public int pointsPerLevel = 1;   // 2026-10-30: 1-10 scale (was 2 on 1-20)
        [Tooltip("Points waiting to be spent (SpendPoint).")]
        [Min(0)] public int unspentPoints = 0;

        [Header("Traits (Assets/-Data/Traits)")]
        public List<TraitDefinition> traits = new List<TraitDefinition>();

        [Header("Fears (Assets/-Data/Fears) - severity is per fear")]
        public List<FearEntry> fears = new List<FearEntry>();

        [Header("Outlook")]
        public Expectation expectation = Expectation.Optimistic;
        public Worldview worldview = Worldview.Realist;

        [Header("Temperament (-1 = first word, +1 = second word)")]
        [Tooltip("-1 Bold .. +1 Cautious")] [Range(-1f, 1f)] public float boldCautious = 0f;
        [Tooltip("-1 Selfless .. +1 Selfish")] [Range(-1f, 1f)] public float selflessSelfish = 0f;
        [Tooltip("-1 Merciful .. +1 Ruthless")] [Range(-1f, 1f)] public float mercifulRuthless = 0f;
        [Tooltip("-1 Trusting .. +1 Suspicious")] [Range(-1f, 1f)] public float trustingSuspicious = 0f;
        [Tooltip("How far from 0 a scale must be to count as that word (Bold, Cautious...) in Check / Is.")]
        [Range(0f, 1f)] public float leanThreshold = 0.25f;

        // ------------------------------------------------------------------ hooks
        /// <summary> (stat, old value, new value) - base value changed (point spent, SetBase, trait added / removed). </summary>
        public event Action<Stat, int, int> OnStatChanged;
        /// <summary> (new level) </summary>
        public event Action<int> OnLevelUp;
        public event Action OnTraitsChanged;
        /// <summary> (scale, new value) </summary>
        public event Action<Temperament, float> OnTemperamentChanged;

        /// <summary> The stats on this character's root (added there if missing). Null for null. </summary>
        public static CharacterStats Of(Component part)
        {
            if (part == null) return null;
            var s = CharacterParts.Get<CharacterStats>(part);   // 2026-11-08: root, "Character" child or parents
            if (s != null) return s;
            var home = CharacterParts.Home(part); if (home == null) return null;
            s = home.AddComponent<CharacterStats>(); CharacterParts.Remember(s); return s;
        }

        /// <summary> The character root (this object, or the parent when on the "Character" child - 2026-11-08). </summary>
        private Transform CharRoot => CharacterParts.Root(this);

        private void Awake()
        {
            // 2026-11-01: every survivor gets the fear sensor (fears -> Stress) without a setup run.
            // ParadiZe (2026-12-13): survivors = MAnimal roots that are not infected. MemoryBook / Relationships are not ported yet.
            if (CharacterParts.IsSurvivor(this))
            {
                if (CharacterParts.Get<FearSensor>(this) == null) CharacterParts.Remember(gameObject.AddComponent<FearSensor>());
                if (CharacterParts.Get<Wounds>(this) == null) CharacterParts.Remember(gameObject.AddComponent<Wounds>());
                if (CharacterParts.Get<Afflictions>(this) == null) CharacterParts.Remember(gameObject.AddComponent<Afflictions>());
            }
        }

        private void PushStrength() { }   // ZTopia kept SurvivorCombat.Strength in step; ParadiZe combat does not read it yet

        // ------------------------------------------------------------------ stats

        /// <summary> Base value (what points are spent on), no traits. </summary>
        public int GetBase(Stat s)
        {
            switch (s)
            {
                case Stat.Strength: return strength;
                case Stat.Reflexes: return reflexes;
                case Stat.StreetSmarts: return streetSmarts;
                case Stat.BookSmarts: return bookSmarts;
                case Stat.Endurance: return endurance;
                case Stat.Resolve: return resolve;
                case Stat.Influence: return influence;
                case Stat.Awareness: return awareness;
                case Stat.Agility: return agility;
                case Stat.Immunity: return immunity;
                case Stat.Composure: return composure;
                case Stat.Dexterity: return dexterity;
                case Stat.Luck: return luck;
            }
            return 5;
        }

        /// <summary> Set a base value (clamped 1 .. Stat Max). Fires OnStatChanged. </summary>
        public void SetBase(Stat s, int v)
        {
            v = Mathf.Clamp(v, 1, Mathf.Max(1, statMax));
            int old = GetBase(s);
            if (old == v) return;
            switch (s)
            {
                case Stat.Strength: strength = v; break;
                case Stat.Reflexes: reflexes = v; break;
                case Stat.StreetSmarts: streetSmarts = v; break;
                case Stat.BookSmarts: bookSmarts = v; break;
                case Stat.Endurance: endurance = v; break;
                case Stat.Resolve: resolve = v; break;
                case Stat.Influence: influence = v; break;
                case Stat.Awareness: awareness = v; break;
                case Stat.Agility: agility = v; break;
                case Stat.Immunity: immunity = v; break;
                case Stat.Composure: composure = v; break;
                case Stat.Dexterity: dexterity = v; break;
                case Stat.Luck: luck = v; break;
                default: return;
            }
            if (s == Stat.Strength) PushStrength();
            OnStatChanged?.Invoke(s, old, v);
        }

        [NonSerialized] private Wounds wounds;

        /// <summary> Stat with every trait's modifier added (clamped 1 .. Stat Max). Use this one in gameplay. </summary>
        public int Get(Stat s)
        {
            int v = GetBase(s);
            if (traits != null) foreach (var t in traits) if (t != null) v += t.ModifierFor(s);
            if (wounds == null) wounds = CharacterParts.Get<Wounds>(this);
            if (wounds != null) v += wounds.ModifierFor(s);   // 2026-11-01: Fresh / Healing wounds (e.g. Failed To Act: Resolve -1)
            return Mathf.Clamp(v, 1, Mathf.Max(1, statMax));
        }

        /// <summary> Stat as 0..1 (1 -> 0, 10 -> 1) for formulas. </summary>
        public float Get01(Stat s) => Mathf.InverseLerp(1f, Mathf.Max(2, statMax), Get(s));

        /// <summary> Stat by name ("Street Smarts", "streetsmarts", "Resolve"; old "Grit" / "Command" map to Resolve / Influence). False if no such stat. </summary>
        public static bool TryParseStat(string name, out Stat s)
        {
            s = Stat.Strength;
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.Replace(" ", "").Replace("_", "").ToLowerInvariant();
            for (int i = 0; i < StatCount; i++) if (StatNames[i].Replace(" ", "").ToLowerInvariant() == n) { s = AllStats[i]; return true; }
            switch (n)   // old names (2026-10-31 design lock) so older dialogue / data still works
            {
                case "grit": case "willpower": case "mentaltoughness": s = Stat.Resolve; return true;
                case "command": s = Stat.Influence; return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ level-up

        /// <summary> Add XP; levels up as many times as it covers. Returns how many levels were gained. </summary>
        public int AddXP(float amount)
        {
            if (amount <= 0f) return 0;
            xp += amount; int gained = 0;
            while (xp >= xpToNext && gained < 100)
            {
                xp -= xpToNext; level++; gained++;
                unspentPoints += pointsPerLevel;
                xpToNext = Mathf.Max(1f, xpToNext * xpGrowth);
                OnLevelUp?.Invoke(level);
            }
            if (gained > 0 && autoSpendAI && !IsPlayer()) { var set = ProgressionSettings.Instance; if (set == null || set.autoSpendAI) AutoSpend(); }   // 2026-10-28 b (job 4)
            return gained;
        }

        [Tooltip("AI survivors spend new points by themselves (AutoSpend). The player spends them in the Stat Points panel (P / Start + Y).")]
        public bool autoSpendAI = true;
        private bool IsPlayer() { var p = PlayerFocus.Player(); return p != null && CharRoot != null && (p.transform == CharRoot || p.transform.IsChildOf(CharRoot)); }

        /// <summary> Spend every unspent point (2026-10-28 b, job 4): each goes to a random stat below Stat Max, weighted 1 + the
        /// positive modifiers this character's traits give it (a Strong survivor grows stronger). Returns how many were spent. </summary>
        public int AutoSpend()
        {
            int spent = 0;
            var w = new float[StatCount];
            while (unspentPoints > 0 && spent < 200)
            {
                float sum = 0f;
                for (int i = 0; i < StatCount; i++)
                {
                    w[i] = 0f; if (GetBase(AllStats[i]) >= statMax) continue;
                    float k = 1f; if (traits != null) foreach (var t in traits) if (t != null) k += Mathf.Max(0, t.ModifierFor(AllStats[i]));
                    w[i] = k; sum += k;
                }
                if (sum <= 0f) break;
                float r = UnityEngine.Random.value * sum; int pick = 0;
                for (int i = 0; i < StatCount; i++) { r -= w[i]; if (r <= 0f && w[i] > 0f) { pick = i; break; } pick = i; }
                if (!SpendPoint(AllStats[pick])) break;
                spent++;
            }
            return spent;
        }

        /// <summary> Put one unspent point into a stat. False if no points or the stat is at Stat Max. </summary>
        public bool SpendPoint(Stat s)
        {
            if (unspentPoints <= 0 || GetBase(s) >= statMax) return false;
            unspentPoints--; SetBase(s, GetBase(s) + 1);
            return true;
        }

        // ------------------------------------------------------------------ traits

        public bool HasTrait(TraitDefinition t) => t != null && traits != null && traits.Contains(t);

        /// <summary> Has a trait with this name (case and spaces ignored). </summary>
        public bool HasTrait(string traitName)
        {
            if (string.IsNullOrEmpty(traitName) || traits == null) return false;
            string n = Key(traitName);
            foreach (var t in traits) if (t != null && Key(t.DisplayName) == n) return true;
            // 2026-11-01 (Sean): retired duplicate traits answer from the layer that covers them; Endurance trait was renamed Hardy
            if (n == "optimistic") return expectation == Expectation.Optimistic;
            if (n == "cautious") return Is("Cautious");
            if (n == "endurance") return HasTrait("Hardy");
            return false;
        }

        /// <summary> Adds a trait (skips duplicates and traits it lists as opposite). False if not added. </summary>
        public bool AddTrait(TraitDefinition t)
        {
            if (t == null || HasTrait(t)) return false;
            if (traits == null) traits = new List<TraitDefinition>();
            if (t.opposites != null) foreach (var o in t.opposites) if (HasTrait(o)) return false;
            var before = Snapshot();
            traits.Add(t);
            AfterTraitChange(before);
            return true;
        }

        public bool RemoveTrait(TraitDefinition t)
        {
            if (t == null || traits == null || !traits.Contains(t)) return false;
            var before = Snapshot();
            traits.Remove(t);
            AfterTraitChange(before);
            return true;
        }

        private int[] Snapshot() { var a = new int[StatCount]; for (int i = 0; i < StatCount; i++) a[i] = Get(AllStats[i]); return a; }
        private void AfterTraitChange(int[] before)
        {
            for (int i = 0; i < StatCount; i++) { int now = Get(AllStats[i]); if (now != before[i]) OnStatChanged?.Invoke(AllStats[i], before[i], now); }
            PushStrength();
            OnTraitsChanged?.Invoke();
        }

        private static string Key(string s) => (s ?? "").Replace(" ", "").Replace("-", "").ToLowerInvariant();

        // ------------------------------------------------------------------ fears (2026-10-31)

        /// <summary> Has this fear (name, case and spaces ignored). Out = its severity. </summary>
        public bool HasFear(string fearName, out FearSeverity severity)
        {
            severity = FearSeverity.Uneasy;
            if (string.IsNullOrEmpty(fearName) || fears == null) return false;
            string n = Key(fearName);
            foreach (var f in fears) if (f.fear != null && Key(f.fear.DisplayName) == n) { severity = f.severity; return true; }
            return false;
        }
        public bool HasFear(string fearName) => HasFear(fearName, out _);

        /// <summary> Give a fear (or change its severity if already held). </summary>
        public void SetFear(FearDefinition fear, FearSeverity severity)
        {
            if (fear == null) return;
            if (fears == null) fears = new List<FearEntry>();
            for (int i = 0; i < fears.Count; i++) if (fears[i].fear == fear) { fears[i] = new FearEntry { fear = fear, severity = severity }; return; }
            fears.Add(new FearEntry { fear = fear, severity = severity });
        }
        public bool RemoveFear(FearDefinition fear) => fears != null && fears.RemoveAll(f => f.fear == fear) > 0;

        /// <summary> "opinion:Ed Hill >= 0" - this character's opinion of that person (Relationships, -100..100). </summary>
        private bool OpinionTerm(string v) => Unknown("opinion:" + v);   // Relationships (-100..100) not ported to ParadiZe yet

        /// <summary> "fear:Fear of Heights" or "fear:Fear of Heights >= Fearful". </summary>
        private bool FearTerm(string v)
        {
            foreach (var op in Ops)
            {
                int i = v.IndexOf(op, StringComparison.Ordinal);
                if (i <= 0) continue;
                string left = v.Substring(0, i).Trim(), right = v.Substring(i + op.Length).Trim();
                if (!Enum.TryParse(right, true, out FearSeverity want)) return Unknown("fear:" + v);
                if (!HasFear(left, out var sev)) return false;
                int a = (int)sev, b = (int)want;
                switch (op) { case ">=": return a >= b; case "<=": return a <= b; case ">": return a > b; case "<": return a < b; case "!=": return a != b; default: return a == b; }
            }
            return HasFear(v);
        }

        // ------------------------------------------------------------------ temperament

        public float Get(Temperament t)
        {
            switch (t)
            {
                case Temperament.BoldCautious: return boldCautious;
                case Temperament.SelflessSelfish: return selflessSelfish;
                case Temperament.MercifulRuthless: return mercifulRuthless;
                case Temperament.TrustingSuspicious: return trustingSuspicious;
            }
            return 0f;
        }

        public void Set(Temperament t, float v)
        {
            v = Mathf.Clamp(v, -1f, 1f);
            switch (t)
            {
                case Temperament.BoldCautious: boldCautious = v; break;
                case Temperament.SelflessSelfish: selflessSelfish = v; break;
                case Temperament.MercifulRuthless: mercifulRuthless = v; break;
                case Temperament.TrustingSuspicious: trustingSuspicious = v; break;
            }
            OnTemperamentChanged?.Invoke(t, v);
        }

        /// <summary> Move a scale (e.g. Nudge(MercifulRuthless, +0.1) after executing a prisoner). </summary>
        public void Nudge(Temperament t, float by) => Set(t, Get(t) + by);

        /// <summary> Temperament word -> (scale, sign). "Bold" -> (BoldCautious, -1), "Ruthless" -> (MercifulRuthless, +1). </summary>
        public static bool TryParseLean(string word, out Temperament t, out float sign)
        {
            t = Temperament.BoldCautious; sign = 0f;
            switch (Key(word))
            {
                case "bold": t = Temperament.BoldCautious; sign = -1f; return true;
                case "cautious": t = Temperament.BoldCautious; sign = 1f; return true;
                case "selfless": t = Temperament.SelflessSelfish; sign = -1f; return true;
                case "selfish": t = Temperament.SelflessSelfish; sign = 1f; return true;
                case "merciful": t = Temperament.MercifulRuthless; sign = -1f; return true;
                case "ruthless": t = Temperament.MercifulRuthless; sign = 1f; return true;
                case "trusting": t = Temperament.TrustingSuspicious; sign = -1f; return true;
                case "suspicious": t = Temperament.TrustingSuspicious; sign = 1f; return true;
            }
            return false;
        }

        /// <summary> How much this character leans to that word, 0..1 ("Bold" with boldCautious -0.6 -> 0.6; "Cautious" -> 0). </summary>
        public float Lean(string word) => TryParseLean(word, out var t, out float sign) ? Mathf.Max(0f, Get(t) * sign) : 0f;

        /// <summary> Leans past Lean Threshold toward that word (Is("Bold"), Is("Suspicious")). </summary>
        public bool Is(string word) => TryParseLean(word, out _, out _) && Lean(word) >= leanThreshold;

        // ------------------------------------------------------------------ queries (dialogue gating)

        public bool Meets(Requirement r)
        {
            if (r == null) return true;
            switch (r.kind)
            {
                case Requirement.Kind.Stat: return Cmp(Get(r.stat), r.compare, r.value);
                case Requirement.Kind.HasTrait: return HasTrait(r.trait);
                case Requirement.Kind.LacksTrait: return !HasTrait(r.trait);
                case Requirement.Kind.Expectation: return expectation == r.expectation;
                case Requirement.Kind.Worldview: return worldview == r.worldview;
                case Requirement.Kind.Temperament: return Cmp(Get(r.temperament), r.compare, r.value);
                case Requirement.Kind.Level: return Cmp(level, r.compare, r.value);
            }
            return true;
        }

        /// <summary> Every requirement met (empty / null list = true). </summary>
        public bool MeetsAll(IList<Requirement> list)
        {
            if (list == null) return true;
            foreach (var r in list) if (!Meets(r)) return false;
            return true;
        }

        private static bool Cmp(float a, Compare c, float b)
        {
            switch (c)
            {
                case Compare.AtLeast: return a >= b;
                case Compare.AtMost: return a <= b;
                case Compare.Above: return a > b;
                case Compare.Below: return a < b;
                case Compare.Equal: return Mathf.Approximately(a, b);
                case Compare.NotEqual: return !Mathf.Approximately(a, b);
            }
            return false;
        }

        /// <summary>
        /// Text condition (for Ink / dialogue data). "|" = or, "&amp;" = and (and binds tighter), "!" in front = not.
        /// Terms: "Resolve >= 6" (any stat, ops &gt;= &lt;= &gt; &lt; == !=; old names Grit / Willpower / Mental Toughness / Command still work),
        /// "level >= 3", "trait:Quiet", "outlook:Realistic", "worldview:Cynic", "Bold" (leans past the threshold), "Ruthless > 0.5" (lean 0..1),
        /// "points > 0", "stress >= 50", "stress:Fraying", "hope < 30", "trauma > 0", "fear:Fear of Heights", "fear:Claustrophobic >= Fearful",
        /// "skill:Handguns >= 10", "skill:Firearms" (known), "perk:Steady Hands", "life:Former Boy Scout", "missing:Never Learned To Drive", "hobby:Camping",
        /// "occupation:Bartender" (CharacterSkills, 2026-11-07 - not ported to ParadiZe yet), "affliction:Common Cold".
        /// Unknown terms are false and logged once.
        /// </summary>
        public bool Check(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition)) return true;
            foreach (var any in condition.Split('|'))
            {
                bool all = true;
                foreach (var term in any.Split('&')) if (!Term(term.Trim())) { all = false; break; }
                if (all) return true;
            }
            return false;
        }

        private static readonly HashSet<string> warned = new HashSet<string>();
        private static readonly string[] Ops = { ">=", "<=", "!=", "==", ">", "<", "=" };

        private bool Term(string t)
        {
            if (t.Length == 0) return true;
            if (t[0] == '!') return !Term(t.Substring(1).Trim());
            int colon = t.IndexOf(':');
            if (colon > 0)
            {
                string k = Key(t.Substring(0, colon)), v = t.Substring(colon + 1).Trim();
                if (k == "trait") return HasTrait(v) || HasFear(v);   // the five fears were traits until 2026-10-31 - old "trait:Fear of Heights" still works
                if (k == "fear") return FearTerm(v);
                if (k == "skill" || k == "perk" || k == "life" || k == "lifeexperience" || k == "missing" || k == "missingexperience"
                    || k == "generation" || k == "hobby" || k == "occupation" || k == "job") return Unknown(t);   // CharacterSkills not ported yet
                if (k == "opinion") return OpinionTerm(v);                   // Relationships not ported yet (reads false)
                if (k == "wound") { var w = CharacterParts.Get<Wounds>(this); return w != null && w.Has(v); }   // "wound:Failed To Act"
                if (k == "affliction") { var a = CharacterParts.Get<Afflictions>(this); return a != null && a.Has(v); }   // 2026-12-13: "affliction:Common Cold"
                if (k == "memory") return Unknown(t);                       // MemoryBook not ported yet
                if (k == "flag") { var hm = HistoryManager.Instance; return hm != null && hm.HasFlag(v); }      // "flag:helpedFarm"
                if (k == "outlook" || k == "expectation") return Enum.TryParse(v, true, out Expectation e) ? expectation == e : Unknown(t);
                if (k == "worldview") return Enum.TryParse(v, true, out Worldview w) ? worldview == w : Unknown(t);
                if (k == "stress") return Enum.TryParse(v.Replace(" ", ""), true, out StressState ss) ? StressNow == ss : Unknown(t);
                return Unknown(t);
            }
            foreach (var op in Ops)
            {
                int i = t.IndexOf(op, StringComparison.Ordinal);
                if (i <= 0) continue;
                string left = t.Substring(0, i).Trim(), right = t.Substring(i + op.Length).Trim();
                if (!float.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out float num)) return Unknown(t);
                float val;
                if (TryParseStat(left, out var st)) val = Get(st);
                else if (Key(left) == "level") val = level;
                else if (Key(left) == "points") val = unspentPoints;
                else if (Key(left) == "stress") val = stress;
                else if (Key(left) == "hope") val = hopeMeter;
                else if (Key(left) == "trauma") val = trauma;
                else if (TryParseLean(left, out _, out _)) val = Lean(left);
                else return Unknown(t);
                switch (op)
                {
                    case ">=": return val >= num;
                    case "<=": return val <= num;
                    case ">": return val > num;
                    case "<": return val < num;
                    case "!=": return !Mathf.Approximately(val, num);
                    default: return Mathf.Approximately(val, num);
                }
            }
            if (TryParseLean(t, out _, out _)) return Is(t);
            if (HasTrait(t)) return true;                                    // a bare trait name works too
            return false;
        }

        private bool Unknown(string t)
        {
            if (warned.Add(t)) Debug.LogWarning($"[CharacterStats] {CharRoot.name}: can't read condition \"{t}\" - treated as false.", this);
            return false;
        }
    }
}
