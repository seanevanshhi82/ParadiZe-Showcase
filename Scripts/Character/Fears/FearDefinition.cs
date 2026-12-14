// 2026-12-13 Claude: ported unchanged to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (same script GUID, so the ZTopia data assets load).
// Fear (2026-10-31 Claude, design lock - Sean: "Every Fear requires a Trigger, Stress and a Behavior. Without all three it is not a Fear").
// 2026-11-01: the full confirmed list (40 fears) + Comfort Response; FearSensor (on each survivor) turns them into Stress.
// One asset per fear in Assets/-Data/Fears. A survivor holds fears in CharacterStats.fears, each with ITS OWN severity
// (Uneasy / Distressed / Fearful / Panicked / Traumatized - stress x0.5 / 0.75 / 1 / 1.5 / 2).
// Trigger detection: FearSensor checks each held fear's Trigger every 0.2 s ("Auto" fears); the rest fire from a FearTriggerZone in
// the level or from code (FearSensor.Trigger). Comfort present (a squad mate near, a light on, ...) = stress gain x Comfort Stress Scale
// and faster calming down. The five fears that used to be traits keep their names (Fear of Heights still gates ladders).
// Built by Honestly > Data > Build Fear Assets (also runs by itself once per version). Re-running fills blanks only; hand-set values stay.
using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ItsNotSoBad
{
    /// <summary> How strong one fear is for one survivor (Sean 2026-10-31). </summary>
    public enum FearSeverity { Uneasy = 0, Distressed = 1, Fearful = 2, Panicked = 3, Traumatized = 4 }
    /// <summary> Groups from the Master Design doc (Trigger = PTSD-type reminders). </summary>
    public enum FearGroup { Environmental, Combat, Social, Infected, Personal, Trigger }
    /// <summary> What sets the fear off. Append only (saved assets store the number). </summary>
    public enum FearTrigger
    {
        Heights, ConfinedSpaces, Fire, Water, DeepWater,
        // 2026-11-01
        Falling, Darkness, Nightfall, Storms, Fog, OpenSpaces, Underground, Ruins, Cornered, Cold,
        Hordes, SpecificInfectedType, RecentlyTurned, DeadFaces, Corpses, Infection, BeingWatched, DistantScreams, Silence,
        Abandonment, Captivity, Crowds, Outsiders,
        Sirens, Gunshots, Hospitals, Needles, Vehicles, Radios, Phones, Mirrors, ChildrensVoices, SacredPlaces, SpecificDates, Animals,
    }
    /// <summary> What the survivor does when it goes off. </summary>
    public enum FearBehavior { Refuses, Hesitates, Avoids, Flees, Freezes, Panics, Talks }
    /// <summary> What helps (Sean 2026-11-01, Comfort Response). Several can be ticked; any one present = comforted. </summary>
    [Flags] public enum FearComfort { None = 0, Companion = 1, LightSource = 2, Distance = 4, Shelter = 8, Armed = 16, RadioContact = 32, Barricade = 64, Time = 128 }

    /// <summary> One fear a survivor has, with how bad it is for them. </summary>
    [Serializable]
    public struct FearEntry
    {
        public FearDefinition fear;
        public FearSeverity severity;
    }

    [CreateAssetMenu(fileName = "Fear", menuName = "Honestly/Survivors/Fear")]
    public class FearDefinition : ScriptableObject
    {
        [Tooltip("Shown name. Empty = the asset name.")]
        public string displayName = "";
        [TextArea(2, 4)] public string description = "";
        public FearGroup group = FearGroup.Environmental;

        [Header("Trigger - what causes it")]
        public FearTrigger trigger = FearTrigger.Heights;
        [Tooltip("The trigger in words (for designers / UI).")]
        public string triggerDetail = "";
        [Tooltip("On = FearSensor detects it by itself. Off = only a Fear Trigger Zone / FearSensor.Trigger fires it.")]
        public bool autoDetect = true;
        [Tooltip("Specific Infected Type: the infected type name (InfectedDefinition) that scares. Specific Dates: month-day, e.g. 10-17.")]
        public string triggerParam = "";

        [Header("Stress - how much it causes")]
        [Tooltip("Stress added when the trigger first hits (0-100 meter).")]
        [Min(0f)] public float stressOnTrigger = 10f;
        [Tooltip("Stress added each second the trigger keeps going (0 = only the first hit).")]
        [Min(0f)] public float stressPerSecond = 0f;
        [Tooltip("Stress is multiplied by this for each severity: Uneasy, Distressed, Fearful, Panicked, Traumatized.")]
        public float[] severityScale = { 0.5f, 0.75f, 1f, 1.5f, 2f };
        [Tooltip("Seconds before the first-hit stress can be added again.")]
        [Min(0f)] public float cooldown = 20f;

        [Header("Behavior - what the survivor does")]
        public FearBehavior behavior = FearBehavior.Hesitates;
        [Tooltip("The behaviour in words.")]
        public string behaviorDetail = "";
        [Tooltip("ProgressionSettings gate actions this fear can block (e.g. Climb Ladder). The gate's condition does the check.")]
        public List<string> blocksActions = new List<string>();

        [Header("Comfort Response - what helps")]
        public FearComfort comfort = FearComfort.Companion;
        [Tooltip("What helps, in words.")]
        public string comfortDetail = "";
        [Tooltip("Stress gain is multiplied by this while comforted.")]
        [Range(0f, 1f)] public float comfortStressScale = 0.5f;

        [Tooltip("Off = hidden from the player until discovered (for later).")]
        public bool knownAtStart = true;
        [Tooltip("Flag for testing (Sean): watch this one in play tests (Open Spaces, Ruins).")]
        public bool watchInTesting;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

        /// <summary> Stress this fear makes at a severity (scale x amount). </summary>
        public float StressFor(FearSeverity s, bool perSecond = false)
        {
            float a = perSecond ? stressPerSecond : stressOnTrigger;
            int i = (int)s; float k = severityScale != null && i < severityScale.Length ? severityScale[i] : 1f;
            return a * k;
        }

#if UNITY_EDITOR
        // ------------------------------------------------------------------ editor: build the confirmed fears
        const string Folder = "Assets/-Data/Fears";
        const string AutoRunPref = "Ztopia.FearAssets.v2";

        struct Seed
        {
            public string name, desc, trig, beh, comf; public FearGroup g; public FearTrigger t; public FearBehavior b; public FearComfort c;
            public float hit, perSec; public bool auto; public string blocks; public bool watch;
        }
        static Seed S(string name, FearGroup g, FearTrigger t, float hit, float perSec, bool auto, FearBehavior b, string trig, string beh, FearComfort c, string comf, string blocks = null, bool watch = false)
            => new Seed { name = name, g = g, t = t, hit = hit, perSec = perSec, auto = auto, b = b, trig = trig, beh = beh, c = c, comf = comf, desc = trig, blocks = blocks, watch = watch };

        const FearGroup E = FearGroup.Environmental, I = FearGroup.Infected, So = FearGroup.Social, Tr = FearGroup.Trigger;
        const FearComfort Co = FearComfort.Companion, Li = FearComfort.LightSource, Di = FearComfort.Distance, Sh = FearComfort.Shelter, Ar = FearComfort.Armed, Ra = FearComfort.RadioContact, Ba = FearComfort.Barricade, Ti = FearComfort.Time;

        // Sean's confirmed list + starting stress (2026-11-01). The five old trait-fears keep their asset names.
        static readonly Seed[] Seeds =
        {
            S("Fear of Heights", E, FearTrigger.Heights, 10, 2, true, FearBehavior.Freezes, "Climbing ladders, hanging, standing at a big drop.", "Freezes at the ladder - won't climb unless calm (Composure 5) or determined (Resolve 6).", Co | Ti, "A trusted companion nearby, a safety rope, time.", "Climb Ladder"),
            S("Falling", E, FearTrigger.Falling, 15, 0, true, FearBehavior.Panics, "Falling / dropping a long way.", "Panics on landing (flinches, slow to act).", Co | Ti, "A companion nearby, time."),
            S("Darkness", E, FearTrigger.Darkness, 3, 1, true, FearBehavior.Hesitates, "Standing in the dark (low light where they are).", "Hesitates, moves slower, wants a light.", Li | Co, "A flashlight, a campfire, any light source; company."),
            S("Nightfall", E, FearTrigger.Nightfall, 10, 0.5f, true, FearBehavior.Hesitates, "Night falling (game clock), and the night itself.", "Wants to be inside before dark; uneasy all night.", Sh | Li | Co, "Shelter, light, company."),
            S("Pyrophobic", E, FearTrigger.Fire, 10, 1, true, FearBehavior.Avoids, "Open flame, burning buildings, fire weapons nearby.", "Keeps away from fire; worse with fire weapons.", Di | Ba, "Distance, water / an extinguisher nearby."),
            S("Hydrophobic", E, FearTrigger.Water, 5, 1, false, FearBehavior.Avoids, "Wading, swimming, heavy rain (Fear Trigger Zone on water until swimming exists).", "Avoids going into water; hesitates at crossings.", Co | Di, "A companion, getting out of the water."),
            S("Afraid of Depths", E, FearTrigger.DeepWater, 15, 3, false, FearBehavior.Panics, "Water too deep to stand in, diving, being underwater (zone).", "Panics in deep water (flails, burns stamina).", Co, "A companion holding on to them."),
            S("Storms", E, FearTrigger.Storms, 5, 1, false, FearBehavior.Hesitates, "Thunder, lightning, heavy wind (zone / weather hook - no weather system yet).", "Seeks shelter, flinches at thunder.", Sh | Co, "Shelter, company."),
            S("Fog", E, FearTrigger.Fog, 3, 1, true, FearBehavior.Hesitates, "Thick fog (scene fog density).", "Slows down, stays close to others.", Co | Li, "Company, a light."),
            S("Claustrophobic", E, FearTrigger.ConfinedSpaces, 5, 2, true, FearBehavior.Hesitates, "Tight spaces: low ceiling and walls close on most sides.", "Hesitates at the way in; wants out as stress builds.", Di | Co, "Getting out, company, time."),
            S("Open Spaces", E, FearTrigger.OpenSpaces, 3, 1, true, FearBehavior.Hesitates, "Wide open ground with no cover or roof nearby.", "Hugs cover, moves quickly between shelter.", Sh | Co, "Cover / shelter nearby, company.", null, true),
            S("Underground Areas", E, FearTrigger.Underground, 5, 1, false, FearBehavior.Hesitates, "Tunnels, basements, sewers (zone).", "Wants to go back up.", Li | Co, "Light, company."),
            S("Ruins", E, FearTrigger.Ruins, 5, 1, false, FearBehavior.Avoids, "Ruined / collapsing structures (zone).", "Avoids going in, rushes through.", Co | Di, "Company, distance.", null, true),
            S("Being Cornered", E, FearTrigger.Cornered, 15, 3, true, FearBehavior.Panics, "Enemies close and the ways out blocked.", "Panics: lashes out or tries to break out.", Co | Ar, "Allies nearby, a weapon in hand."),
            S("Cold / Deep Snow", E, FearTrigger.Cold, 3, 1, false, FearBehavior.Hesitates, "Freezing cold, deep snow (zone).", "Huddles, wants fire.", Li | Sh, "Fire, shelter."),
            S("Hordes", I, FearTrigger.Hordes, 10, 2, true, FearBehavior.Flees, "Many infected nearby (8+ within 20 m).", "Wants to run; hesitates to engage.", Co | Ba, "The squad nearby, a barricade between."),
            S("Specific Infected Type", I, FearTrigger.SpecificInfectedType, 10, 2, true, FearBehavior.Freezes, "One kind of infected (set Trigger Param to its type name).", "Freezes when it sees that kind.", Co | Ar, "Allies, a weapon."),
            S("Recently Turned", I, FearTrigger.RecentlyTurned, 20, 0, true, FearBehavior.Freezes, "Seeing someone who just turned.", "Freezes, may refuse to fight them.", Co, "A companion."),
            S("Dead Faces", I, FearTrigger.DeadFaces, 10, 0, true, FearBehavior.Hesitates, "Seeing a dead person's face up close.", "Looks away, hesitates.", Co | Ti, "Company, time."),
            S("Corpses", I, FearTrigger.Corpses, 5, 1, true, FearBehavior.Avoids, "Bodies nearby.", "Avoids the bodies, won't search them.", Co | Di, "Company, distance."),
            S("Infection", I, FearTrigger.Infection, 20, 0, true, FearBehavior.Panics, "Being bitten / infected.", "Panics, checks the wound.", Co, "A companion, treatment."),
            S("Being Watched", I, FearTrigger.BeingWatched, 5, 1, true, FearBehavior.Hesitates, "Hypervigilance: long sight lines with an enemy seen at range, or a story zone.", "Keeps scanning, slower to settle.", Co | Sh, "Company, cover."),
            S("Distant Screams", I, FearTrigger.DistantScreams, 8, 0, true, FearBehavior.Freezes, "Screams / deaths heard from far away.", "Stops and listens.", Co, "A companion."),
            S("Silence", I, FearTrigger.Silence, 0, 0.5f, true, FearBehavior.Talks, "Nothing heard for a minute or more (0.5/s, rising to 1/s after a few minutes).", "Talks, whistles, checks around - can break stealth (makes noise).", Co | Ra, "A companion, radio contact."),
            S("Abandonment", So, FearTrigger.Abandonment, 5, 1, true, FearBehavior.Hesitates, "Alone: no friendly survivor within 30 m.", "Calls out, goes looking for the others.", Co | Ra, "A companion nearby, radio contact."),
            S("Captivity", So, FearTrigger.Captivity, 15, 2, true, FearBehavior.Panics, "Grabbed / held / pinned.", "Panics, struggles.", Co, "Rescue."),
            S("Crowds", So, FearTrigger.Crowds, 3, 1, true, FearBehavior.Avoids, "Many people close (8+ within 6 m).", "Moves to the edge of the group.", Di, "Space, distance."),
            S("Outsiders", So, FearTrigger.Outsiders, 5, 0, false, FearBehavior.Hesitates, "Strangers / other factions (zone / script).", "Distrusts, keeps distance.", Co | Ar, "Allies, a weapon."),
            S("Sirens", Tr, FearTrigger.Sirens, 15, 0, true, FearBehavior.Freezes, "Sirens, alarms, loudspeakers (car alarms, speakers).", "Freezes, flashbacks.", Co, "A companion."),
            S("Gunshots", Tr, FearTrigger.Gunshots, 8, 0, true, FearBehavior.Freezes, "Gunshots heard (first full, then x0.5 each within 5 s, min 1).", "Flinches, ducks.", Co | Ar, "A companion, a weapon."),
            S("Hospitals", Tr, FearTrigger.Hospitals, 5, 1, false, FearBehavior.Avoids, "Hospitals, clinics (zone).", "Avoids going in.", Co, "A companion."),
            S("Needles", Tr, FearTrigger.Needles, 10, 0, false, FearBehavior.Refuses, "Needles, injections (script).", "Refuses injections.", Co, "A trusted companion."),
            S("Vehicles", Tr, FearTrigger.Vehicles, 5, 1, true, FearBehavior.Hesitates, "Riding in, or near a moving, vehicle.", "Tense, hesitates to get in.", Co, "A companion."),
            S("Radios", Tr, FearTrigger.Radios, 8, 0, false, FearBehavior.Freezes, "Radio static / broadcasts (zone / script).", "Freezes, listens.", Co, "A companion."),
            S("Phones", Tr, FearTrigger.Phones, 8, 0, false, FearBehavior.Freezes, "Phones ringing (zone / script).", "Freezes.", Co, "A companion."),
            S("Mirrors", Tr, FearTrigger.Mirrors, 5, 0, false, FearBehavior.Avoids, "Mirrors, reflections (zone).", "Looks away.", Co, "A companion."),
            S("Children's Voices", Tr, FearTrigger.ChildrensVoices, 10, 0, false, FearBehavior.Freezes, "Children's voices (zone / script).", "Freezes, may go looking.", Co, "A companion."),
            S("Sacred Places", Tr, FearTrigger.SacredPlaces, 5, 1, false, FearBehavior.Avoids, "Churches, graveyards, shrines (zone).", "Avoids, uneasy inside.", Co, "A companion."),
            S("Specific Dates", Tr, FearTrigger.SpecificDates, 15, 0.2f, true, FearBehavior.Hesitates, "An anniversary (Trigger Param month-day, e.g. 10-17): 15 at the start of the day, raised all day.", "Withdrawn all day.", Co, "A companion."),
            S("Animals", Tr, FearTrigger.Animals, 8, 1, true, FearBehavior.Avoids, "Animals close by (within 10 m).", "Backs away.", Co | Ar, "A companion, a weapon."),
        };

        /// <summary> Names of the five fears that used to be traits (the trait builder skips these). </summary>
        public static readonly string[] FormerTraits = { "Fear of Heights", "Claustrophobic", "Pyrophobic", "Hydrophobic", "Afraid of Depths" };

        public static void BuildFearAssets()
        {
            if (!AssetDatabase.IsValidFolder("Assets/-Data")) AssetDatabase.CreateFolder("Assets", "-Data");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/-Data", "Fears");
            int made = 0, kept = 0;
            foreach (var s in Seeds)
            {
                string file = s.name.Replace("/", "-");
                string path = $"{Folder}/{file}.asset";
                var f = AssetDatabase.LoadAssetAtPath<FearDefinition>(path);
                bool isNew = f == null;
                if (isNew)
                {
                    f = CreateInstance<FearDefinition>();
                    f.trigger = s.t; f.behavior = s.b; f.stressOnTrigger = s.hit; f.stressPerSecond = s.perSec; f.group = s.g;
                    f.autoDetect = s.auto; f.comfort = s.c; f.watchInTesting = s.watch;
                    if (s.t == FearTrigger.Falling || s.t == FearTrigger.RecentlyTurned || s.t == FearTrigger.Infection) f.cooldown = 60f;
                    AssetDatabase.CreateAsset(f, path); made++;
                }
                else
                {
                    kept++;
                    // 2026-11-01 fields on the five older assets (only when still at their defaults)
                    if (f.comfort == FearComfort.Companion && s.c != FearComfort.Companion) f.comfort = s.c;
                    if (f.watchInTesting != s.watch && s.watch) f.watchInTesting = true;
                    f.autoDetect = s.auto && f.autoDetect;
                }
                if (string.IsNullOrEmpty(f.displayName)) f.displayName = s.name;   // only fills blanks: hand-set values are kept
                if (string.IsNullOrEmpty(f.description)) f.description = s.desc;
                if (string.IsNullOrEmpty(f.triggerDetail)) f.triggerDetail = s.trig;
                if (string.IsNullOrEmpty(f.behaviorDetail)) f.behaviorDetail = s.beh;
                if (string.IsNullOrEmpty(f.comfortDetail)) f.comfortDetail = s.comf;
                if (!string.IsNullOrEmpty(s.blocks) && (f.blocksActions == null || f.blocksActions.Count == 0)) f.blocksActions = new List<string> { s.blocks };
                EditorUtility.SetDirty(f);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Fears] {made} made, {kept} already there in {Folder} ({Seeds.Length} in the confirmed list).");
        }
#endif
    }
}
