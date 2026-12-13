// History event runner (2026-11-03 Sarge, Docs/Farm Event Prototype - Implementation Script.md). ONE per event in the scene (Farm Event in
// Hills Farm). Plays HistoryEventNode assets (Assets/-Data/Events/Farm): lines, placeholder popups, sounds, stage steps, choices, meter
// changes and prototype variables. Choices: the Player's own pads (SurvivorMovement.Pads = its PlayerInput) X / Y / B / A. A skips a line.
//   Cast: role names -> scene objects (Sab = the player; Bex is played by Fran for now; Kay / MrHill / Sally hidden at the farmhouse door).
//   Markers: names -> scene Transforms (Supplies, HouseTrigger, Treeline, HalfwayMarker ...). A missing actor / marker skips that step
//   with a warning in the Console (nothing is created at runtime).
//   Meters reuse CharacterStats temperament (Nudge, -1..+1): points x Meter Point Scale (+5 x 0.01 = 0.05). The player may move all four
//   scales; anyone else (and "Squad" / "Companions") only Bold / Cautious (Farm Event rules). Corner popup shows each change ("Sab: Bold +5").
//   History: HistoryFlag steps call HistoryManager.SetFlag; Record To History writes an EventRecord at the end (only if a HistoryManager is
//   in the scene - never creates one). Sounds with no clip just show their caption popup (placeholder, as the script asks).
// Lines (2026-11-03, Sean approved): each line has a SpeakerProfile and a Delivery - AmbientBubble / DiscussionBubble over the head (the
//   game keeps running; several at once) or FullConversation (game paused with Time.timeScale 0, portrait box, optional camera focus).
//   Choices are always Full Conversation. Line text comes from Line Source when set (Ink later, keyed by EventStep.lineId), else step Text.
// Test: Start On Play, or the component menu "Start Event"; Choose(i) picks a shown choice from code.
// 2026-11-05 Claude (Sean's Farm stress + scale table): Stress steps (exact points per character), Stress Profiles (resistance /
//   recovery copied onto the cast at start), natural recovery held until the result fade, Meter words outside the four temperament
//   scales go to CharacterStats prototype scales, and an optional Companion Drift toggle (off).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ParadiZe.Animals;
using ParadiZe.CameraSystem;
using UnityEngine.InputSystem;

namespace ItsNotSoBad
{
    [DefaultExecutionOrder(500)]   // after SurvivorMovement reads the stick, so scripted moves / restrictions win this frame
    public class HistoryEventRunner : MonoBehaviour
    {
        [Serializable]
        public class CastEntry
        {
            public string role = "";
            [Tooltip("Name shown on lines and popups. Empty = the role.")] public string displayName = "";
            public GameObject obj;
            [Tooltip("Part of the player's squad (\"Squad\" / \"Companions\" groups).")] public bool inSquad = false;
            [Tooltip("Look of this character's lines when a step has no Speaker (Assets/-Data/Events/Speakers). Empty = defaults.")] public SpeakerProfile profile;
            public CastEntry() { }
            public CastEntry(string r, string d, bool squad) { role = r; displayName = d; inSquad = squad; }
        }

        [Serializable]
        public class MarkerEntry
        {
            public string name = "";
            [Tooltip("Empty Transform in the scene. Give it a trigger Collider to use the volume instead of a radius (WaitReach).")]
            public Transform point;
            public MarkerEntry() { }
            public MarkerEntry(string n) { name = n; }
        }

        [Serializable]
        public class SoundEntry
        {
            public string name = "";
            [Tooltip("Empty = placeholder: only the caption popup shows.")] public AudioClip clip;
            [Tooltip("Popup text. Empty = \"[<Name> Heard]\".")] public string caption = "";
            public SoundEntry() { }
            public SoundEntry(string n, string c) { name = n; caption = c; }
        }

        [Serializable]
        public class EventVariable
        {
            public string name = "";
            public float value = 0f;
            public EventVariable() { }
            public EventVariable(string n, float v) { name = n; value = v; }
        }

        [Header("Event")]
        public string eventId = "farm_event";
        public string eventName = "The Farm (prototype)";
        public HistoryEventNode startNode;
        public bool startOnPlay = true;
        [Min(0f)] public float startDelay = 0.5f;

        [Header("Cast")]
        [Tooltip("Role of the character being played (gets all four temperament scales).")]
        public string playerRole = "Sab";
        public List<CastEntry> cast = new List<CastEntry>
        {
            new CastEntry("Sab", "Sab", true), new CastEntry("Lucy", "Lucy", true), new CastEntry("Bex", "Bex", true),
            new CastEntry("Kay", "Kay", false), new CastEntry("MrHill", "Mr Hill", false), new CastEntry("Sally", "Sally", false),
            new CastEntry("Bird", "Bird", false), new CastEntry("Sack Sab", "", false), new CastEntry("Sack Lucy", "", false),
            new CastEntry("Sack Bex", "", false), new CastEntry("Shotgun", "", false),
        };

        [Header("Markers")]
        public List<MarkerEntry> markers = new List<MarkerEntry>
        {
            new MarkerEntry("SuppliesView"), new MarkerEntry("Supplies"), new MarkerEntry("HouseTrigger"), new MarkerEntry("House"),
            new MarkerEntry("HouseSteps"), new MarkerEntry("HouseApproach"), new MarkerEntry("Porch"), new MarkerEntry("HillBackup"),
            new MarkerEntry("Truck"), new MarkerEntry("KayExit"), new MarkerEntry("HalfwayMarker"), new MarkerEntry("Treeline"),
            new MarkerEntry("WoodsExit"), new MarkerEntry("BirdStart"), new MarkerEntry("BirdEnd"), new MarkerEntry("VistaMapLeft"),
        };

        [Header("Sound (placeholders until clips are dropped in)")]
        [Tooltip("3D source moved to the sound's position (keep it on a child object). Empty = captions only.")]
        public AudioSource audioSource;
        public List<SoundEntry> sounds = new List<SoundEntry>
        {
            new SoundEntry("LoudCrash", "[Loud Crash Heard]"), new SoundEntry("Scream", "[Scream Heard]"),
            new SoundEntry("ShotgunBlast", "[Shotgun Blast]"), new SoundEntry("GutWrenchingScream", "[Gut Wrenching Scream]"),
            new SoundEntry("Sobbing", "[Sobbing]"), new SoundEntry("ShotgunCocking", "[Shotgun Cocking]"),
            new SoundEntry("HandgunShot", "[Handgun Shot]"),
        };

        [Header("Meters")]
        [Tooltip("Script points -> temperament scale (-1..+1). +5 x 0.01 = 0.05.")]
        [Min(0f)] public float meterPointScale = 0.01f;
        [Tooltip("2026-11-05 (Sean: 'if enabled later'): companion Meter steps marked If Variable = CompanionDrift run and may move any scale. Off = they are skipped.")]
        public bool companionDrift = false;

        public enum StressLevel { Unchanged = 0, Low = 1, Medium = 2, High = 3 }
        [Serializable]
        public class StressProfile
        {
            public string role = "";
            [Tooltip("High = takes less Stress from fears / the world (x0.75), Medium x1, Low x1.25. Event Stress steps are exact and ignore it.")]
            public StressLevel resistance = StressLevel.Unchanged;
            [Tooltip("High = recovers faster (x1.5), Medium x1, Low x0.5.")]
            public StressLevel recovery = StressLevel.Unchanged;
            public StressProfile() { }
            public StressProfile(string r, StressLevel res, StressLevel rec) { role = r; resistance = res; recovery = rec; }
        }

        [Header("Stress (2026-11-05, Sean's Farm Event table - prototype values)")]
        [Tooltip("Copied onto each cast member's CharacterStats when the event starts (Unchanged = leave theirs).")]
        public List<StressProfile> stressProfiles = new List<StressProfile>
        {
            new StressProfile("Sab", StressLevel.High, StressLevel.Medium),
            new StressProfile("Bex", StressLevel.Medium, StressLevel.Medium),
            new StressProfile("Lucy", StressLevel.Low, StressLevel.High),
        };
        [Tooltip("Stress does not drain by itself while the event runs; it starts recovering at the first Screen Fade (the result fade) or when the event ends.")]
        public bool holdStressUntilFade = true;
        public bool showStressPopups = true;

        [Header("Prototype variables (no memory systems yet)")]
        public List<EventVariable> variables = new List<EventVariable>
        {
            new EventVariable("MrHillOpinion", 0f), new EventVariable("ProductionModifier", 100f), new EventVariable("KayAlive", 1f),
            new EventVariable("SallyAlive", 1f), new EventVariable("MrHillAlive", 1f), new EventVariable("FarmOwned", 0f),
            new EventVariable("TruckOwned", 0f), new EventVariable("SuspiciousOfPlayer", 0f), new EventVariable("DeliveredSuppliesNextDay", 0f),
            new EventVariable("Sacks", 0f), new EventVariable("TookSacks", 0f), new EventVariable("ReachedTreeline", 0f),
        };

        [Header("Restrictions")]
        [Tooltip("RestrictTowardHouse: the player is turned to face this marker.")]
        public string restrictFaceMarker = "Treeline";
        [Min(0f)] public float restrictLineCooldown = 4f;
        [Tooltip("How directly toward the house counts as 'toward' (dot of move and house direction).")]
        [Range(-1f, 1f)] public float restrictDot = 0.2f;

        [Header("Debug / test UI")]
        public bool showMeterPopups = true;
        public bool showVariablePopups = true;
        [Min(0.5f)] public float popupSeconds = 3f;
        [Min(1)] public int popupMax = 8;
        [Tooltip("Pad A skips the line on screen (not while a choice is up).")]
        public bool skipLinesWithA = true;
        [Tooltip("Sean 2026-11-05: the player cannot move (or act) while a choice or a full-conversation line is up. It stays frozen when" +
                 " another choice / full line comes right after (only talk, popups, sounds and meters in between); it frees as soon as the" +
                 " event needs the player to move (Wait, Wait Reach, Move To ...) or ends.")]
        public bool freezePlayerDuringChoices = true;
        [Range(0f, 1f)] public float slowMotionDim = 0.25f;
        public bool recordToHistory = false;
        public bool logSteps = true;

        [Header("Lines")]
        [Tooltip("Bubbles further than this from the camera are not drawn.")] [Min(1f)] public float bubbleMaxDistance = 60f;
        [Min(80f)] public float bubbleWidth = 280f;

        /// <summary> Swappable line text (e.g. Ink keyed by step.lineId). Null or an empty answer = the step's own Text. </summary>
        [NonSerialized] public Func<EventStep, string> LineSource;

        [Header("State (read only)")]
        public HistoryEventNode currentNode;
        public bool running;
        public List<string> path = new List<string>();

        // ------------------------------------------------------------------ runtime state

        private class Mover { public GameObject who; public SurvivorMovement move; public Transform dest, face; public bool run, follow, arrived; public float radius = 1.2f, speed = 4f; }
        private class Pop { public string text = ""; public float until; public Color color = Color.white; }
        private class Bubble { public GameObject who; public SpeakerProfile prof; public string name = "", text = ""; public float until; }
        private class Held { public Transform parent; public bool kinematic, collide; }

        private readonly List<Mover> movers = new List<Mover>();
        private readonly List<Pop> pops = new List<Pop>();
        private readonly Dictionary<GameObject, Held> held = new Dictionary<GameObject, Held>();
        private Coroutine routine;
        private HistoryEventNode jumpTo; private bool jumped, endNow;
        private List<EventChoice> shownChoices; private int chosen = -1;
        private string caption = "", centerText = "", stageText = "";
        private float captionUntil, centerUntil, stageUntil;
        private float fadeAlpha, dimAlpha, slowFactor = 1f;
        private bool restrictOn; private Transform restrictHouse; private string restrictSpeaker = "", restrictLine = ""; private float nextRestrictLine;
        private float holdRadius; private Transform holdPoint;
        private GameCamera cam; private Transform camPrev; private bool camSaved;
        private HistoryManager history;
        private string resultText = "";
        private GUIStyle boxStyle, popStyle, bubbleStyle, convoStyle, nameStyle;
        private readonly List<Bubble> bubbles = new List<Bubble>();
        private SpeakerProfile convoProf; private string convoName = "", convoText = ""; private bool convoUp;
        private int pauseDepth; private float savedTimeScale = 1f;
        private bool focusHeldView;

        private void Start()
        {
            cam = FindFirstObjectByType<GameCamera>();
            history = FindFirstObjectByType<HistoryManager>();
            if (startOnPlay) StartEvent();
        }

        private void OnDisable() { Cleanup(); }

        [ContextMenu("Start Event")]
        public void StartEvent()
        {
            if (!Application.isPlaying) return;
            if (startNode == null) { Debug.LogWarning("[Event] " + eventName + ": no Start Node."); return; }
            if (routine != null) StopCoroutine(routine);
            path.Clear(); running = true; endNow = false;
            BeginStress();
            var drift = FindVar("CompanionDrift");
            if (drift == null) { drift = new EventVariable("CompanionDrift", 0f); variables.Add(drift); }
            drift.value = companionDrift ? 1f : 0f;
            routine = StartCoroutine(Run());
        }

        [ContextMenu("Stop Event")]
        public void StopEvent()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null; Cleanup();
        }

        /// <summary> Picks shown choice i (0-based) - for tests / other scripts. </summary>
        public void Choose(int index) { if (shownChoices != null && index >= 0 && index < shownChoices.Count) chosen = index; }

        public float GetVariable(string name) { var v = FindVar(name); return v != null ? v.value : 0f; }

        public void SetVariable(string name, float value)
        {
            if (string.IsNullOrEmpty(name)) return;
            var v = FindVar(name);
            if (v == null) { v = new EventVariable(name, 0f); variables.Add(v); }
            v.value = value;
            if (showVariablePopups) Corner(name + " = " + value.ToString("0.##"), new Color(0.6f, 0.85f, 1f));
        }

        private EventVariable FindVar(string name)
        {
            if (string.IsNullOrEmpty(name) || variables == null) return null;
            foreach (var v in variables) if (v != null && string.Equals(v.name, name, StringComparison.OrdinalIgnoreCase)) return v;
            return null;
        }

        // ------------------------------------------------------------------ flow

        private IEnumerator Run()
        {
            if (startDelay > 0f) yield return Wait(startDelay, false);
            var node = startNode;
            while (node != null && !endNow)
            {
                currentNode = node; jumped = false; jumpTo = null;
                if (logSteps) Debug.Log("[Event] node: " + Title(node));
                path.Add(Title(node));
                if (node.steps != null)
                    for (stepIndex = 0; stepIndex < node.steps.Count; stepIndex++)
                    {
                        var s = node.steps[stepIndex];
                        if (s == null || !Pass(s)) continue;
                        yield return Do(s);
                        if (jumped || endNow) break;
                    }
                if (endNow) break;
                if (jumped) { node = jumpTo; continue; }
                if (node.choices != null && node.choices.Count > 0)
                {
                    yield return Ask(node);
                    var c = chosen >= 0 && chosen < node.choices.Count ? node.choices[chosen] : null;
                    if (c != null) { path[path.Count - 1] += " -> " + c.button + " " + c.label; if (logSteps) Debug.Log("[Event] choice: " + c.button + " " + c.label); }
                    node = c != null && c.next != null ? c.next : node.next;
                    if (!ChoiceComesNext(node, 0)) FreezePlayer(false);   // Sean 2026-11-05: free again unless another choice is about to come
                }
                else node = node.next;
            }
            Finish();
        }

        private static string Title(HistoryEventNode n) => n == null ? "" : !string.IsNullOrEmpty(n.title) ? n.title : n.name;

        private IEnumerator Ask(HistoryEventNode node)
        {
            shownChoices = node.choices; chosen = -1;
            float t = 0f;
            var pm = PadMove();
            var pe = Entry(playerRole);
            convoProf = node.choiceSpeaker != null ? node.choiceSpeaker : pe != null ? pe.profile : null;
            convoName = SpeakerProfile.NameOf(convoProf, Display(playerRole)); convoText = ""; convoUp = true;
            FreezePlayer(true);
            bool focused = !string.IsNullOrEmpty(node.choiceFocus) && Focus(node.choiceFocus);
            Pause(true);
            if (pm == null) Debug.LogWarning("[Event] no player SurvivorMovement - choices only by Choose(i) or timeout.");
            while (chosen < 0)
            {
                yield return null;
                t += Time.unscaledDeltaTime;
                if (pm == null) pm = PadMove();
                int b = Pressed(pm, false);
                if (b >= 0) for (int i = 0; i < node.choices.Count; i++) if (node.choices[i] != null && (int)node.choices[i].button == b) { chosen = i; break; }
                if (chosen < 0 && node.choiceTimeout > 0f && t >= node.choiceTimeout && node.timeoutChoice >= 0 && node.timeoutChoice < node.choices.Count) chosen = node.timeoutChoice;
            }
            shownChoices = null; convoUp = false;
            Pause(false);
            if (focused) Unfocus();
        }

        /// <summary> Face button pressed this frame on the player's own pads: 0 X, 1 Y, 2 B, 3 A, -1 none. </summary>
        private static int Pressed(SurvivorMovement pm, bool onlyA)
        {
            // 2026-12-10 (ParadiZe port): keyboard for testing - 1 X, 2 Y, 3 B, Space / Enter A
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) return 3;
                if (!onlyA) { if (kb.digit1Key.wasPressedThisFrame) return 0; if (kb.digit2Key.wasPressedThisFrame) return 1; if (kb.digit3Key.wasPressedThisFrame) return 2; }
            }
            if (pm == null) return -1;
            foreach (var g in pm.Pads)
            {
                if (g == null) continue;
                if (onlyA) { if (g.buttonSouth.wasPressedThisFrame) return 3; continue; }
                if (g.buttonWest.wasPressedThisFrame) return 0;
                if (g.buttonNorth.wasPressedThisFrame) return 1;
                if (g.buttonEast.wasPressedThisFrame) return 2;
                if (g.buttonSouth.wasPressedThisFrame) return 3;
            }
            return -1;
        }

        private IEnumerator Wait(float seconds, bool skippable)
        {
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                t += Time.unscaledDeltaTime;
                if (skippable && skipLinesWithA && shownChoices == null && Pressed(PadMove(), true) == 3) yield break;
            }
        }

        private bool Pass(EventStep s)
        {
            if (string.IsNullOrEmpty(s.ifVariable)) return true;
            float v = GetVariable(s.ifVariable), w = s.ifValue;
            switch (s.ifCompare)
            {
                case Compare.AtLeast: return v >= w;
                case Compare.AtMost: return v <= w;
                case Compare.Above: return v > w;
                case Compare.Below: return v < w;
                case Compare.Equal: return Mathf.Approximately(v, w);
                case Compare.NotEqual: return !Mathf.Approximately(v, w);
            }
            return true;
        }

        private IEnumerator Do(EventStep s)
        {
            if (logSteps) Debug.Log("[Event]   " + s.type + " " + s.actor + " " + s.target + " " + s.text);
            switch (s.type)
            {
                case EventStepType.Line: yield return DoLine(s); break;
                case EventStepType.Popup:
                {
                    float d = s.duration > 0f ? s.duration : 2f;
                    centerText = s.text ?? ""; centerUntil = Time.unscaledTime + d;
                    if (s.wait) yield return Wait(d, true);
                    break;
                }
                case EventStepType.Stage:
                {
                    float d = s.duration > 0f ? s.duration : 2f;
                    stageText = "[Stage] " + s.text; stageUntil = Time.unscaledTime + d;
                    if (s.wait) yield return Wait(d, true);
                    break;
                }
                case EventStepType.Sound: yield return DoSound(s); break;
                case EventStepType.Wait: yield return Wait(s.duration, false); break;
                case EventStepType.WaitReach: yield return DoWaitReach(s); break;
                case EventStepType.MoveTo: yield return DoMove(s); break;
                case EventStepType.Stop: foreach (var g in Resolve(s.actor)) StopMover(g); break;
                case EventStepType.Face:
                {
                    var to = Point(s.target);
                    if (to == null) { Missing("marker/actor", s.target); break; }
                    foreach (var g in Resolve(s.actor)) Face(g, to.position);
                    break;
                }
                case EventStepType.Show: foreach (var g in Resolve(s.actor)) g.SetActive(true); break;
                case EventStepType.Hide: foreach (var g in Resolve(s.actor)) { StopMover(g); g.SetActive(false); } break;
                case EventStepType.Place:
                {
                    var to = Point(s.target);
                    if (to == null) { Missing("marker/actor", s.target); break; }
                    foreach (var g in Resolve(s.actor)) PlaceAt(g.transform, to.position, to.rotation);
                    break;
                }
                case EventStepType.PlayAnim: yield return DoAnim(s, s.text, s.target, s.text); break;
                case EventStepType.DrawHandgun: yield return DoAnim(s, Or(s.text, "Equip"), Or(s.target, "Ranged Weapon"), "Draw Handgun"); break;
                case EventStepType.HolsterHandgun: yield return DoAnim(s, Or(s.text, "Unequip"), Or(s.target, "Ranged Weapon"), "Holster Handgun"); break;
                case EventStepType.Attach: DoAttach(s); break;
                case EventStepType.Detach: DoDetach(s); break;
                case EventStepType.Kill:
                    foreach (var g in Resolve(s.actor))
                    {
                        StopMover(g);
                        var h = DamageReceivers.Of(g.transform);   // ParadiZe port: lethal damage (no Die call here)
                        if (h != null) { if (!h.IsDead) h.TakeDamage(100000f, g.transform.position, transform, 0f); }
                        else g.SetActive(false);
                    }
                    break;
                case EventStepType.Meter: DoMeter(s); break;
                case EventStepType.Stress: DoStress(s); break;
                case EventStepType.SetVariable: SetVariable(s.text, s.value); break;
                case EventStepType.AddVariable: SetVariable(s.text, GetVariable(s.text) + s.value); break;
                case EventStepType.HistoryFlag:
                    if (history != null) history.SetFlag(s.text); else Debug.LogWarning("[Event] no HistoryManager in the scene - flag '" + s.text + "' not set.");
                    break;
                case EventStepType.CameraFocus: if (!Focus(s.actor)) Missing("GameCamera / actor", s.actor); break;
                case EventStepType.CameraReturn: Unfocus(); break;
                case EventStepType.ScreenFade: yield return DoFade(s); break;
                case EventStepType.SlowMotion:
                    slowFactor = s.value > 0f ? Mathf.Clamp(s.value, 0.01f, 1f) : 1f;
                    dimAlpha = slowFactor < 0.999f ? slowMotionDim : 0f;
                    break;
                case EventStepType.RestrictTowardHouse:
                    restrictOn = s.value > 0.5f;
                    restrictHouse = restrictOn ? Point(s.target) : null;
                    restrictSpeaker = s.actor ?? ""; restrictLine = s.text ?? "";
                    if (restrictOn && restrictHouse == null) { Missing("marker", s.target); restrictOn = false; }
                    break;
                case EventStepType.HoldPlayer:
                    holdRadius = Mathf.Max(0f, s.value); holdPoint = holdRadius > 0f ? Point(s.target) : null;
                    if (holdRadius > 0f && holdPoint == null) { Missing("marker", s.target); holdRadius = 0f; }
                    break;
                case EventStepType.WaitOffscreen:
                {
                    var g = One(s.actor); float limit = s.duration > 0f ? s.duration : 10f, t = 0f;
                    if (g == null) { Missing("actor", s.actor); break; }
                    while (t < limit && GameCamera.InView(g.transform.position)) { yield return null; t += Time.unscaledDeltaTime; }
                    break;
                }
                case EventStepType.GoTo: jumpTo = s.node; jumped = true; if (s.node == null) endNow = true; break;
                case EventStepType.End: endNow = true; break;
                case EventStepType.Result: yield return DoResult(s); break;
            }
        }

        /// <summary> The line's text: Line Source (Ink later) or the exact script text. </summary>
        public string TextOf(EventStep s)
        {
            if (s == null) return "";
            if (LineSource != null) { var t = LineSource(s); if (!string.IsNullOrEmpty(t)) return t; }
            return s.text ?? "";
        }

        private SpeakerProfile ProfileOf(EventStep s) { if (s != null && s.speaker != null) return s.speaker; var e = Entry(s != null ? s.actor : ""); return e != null ? e.profile : null; }

        private IEnumerator DoLine(EventStep s)
        {
            string text = TextOf(s);
            var prof = ProfileOf(s);
            string who = SpeakerProfile.NameOf(prof, Display(s.actor));
            float d = s.duration > 0f ? s.duration : Mathf.Clamp(1.5f + text.Length * 0.05f, 2.5f, 7f);
            switch (s.delivery)
            {
                case LineDelivery.AmbientBubble:
                    if (UnityEngine.Random.value > (prof != null ? prof.talkFrequency : 1f)) yield break;
                    Say(One(s.actor), prof, who, text, d);
                    break;
                case LineDelivery.DiscussionBubble:
                    Say(One(s.actor), prof, who, text, d);
                    if (s.wait) yield return Wait(d, true);
                    break;
                default:
                {
                    bool focused = s.focusCamera && Focus(s.actor);
                    convoProf = prof; convoName = who; convoText = text; convoUp = true;
                    FreezePlayer(true);
                    Pause(true);
                    yield return Wait(d, true);
                    Pause(false);
                    convoUp = false;
                    if (!ChoiceComesNext(currentNode, stepIndex + 1)) FreezePlayer(false);
                    if (focused) Unfocus();
                    break;
                }
            }
        }

        /// <summary> Bubble over who's head (falls back to the bottom caption when there is no one to put it on). </summary>
        private void Say(GameObject who, SpeakerProfile prof, string name, string text, float seconds)
        {
            if (who == null) { Caption((name.Length > 0 ? name + ": " : "") + "\"" + text + "\"", seconds); return; }
            bubbles.RemoveAll(b => b == null || b.who == who);
            bubbles.Add(new Bubble { who = who, prof = prof, name = name, text = text, until = Time.unscaledTime + seconds });
        }

        // ---- Sean 2026-11-05: no moving while a choice / conversation pop-up is up
        private int stepIndex;

        private void FreezePlayer(bool on) { SurvivorMovement.LockMovement(this, on && freezePlayerDuringChoices); }

        /// <summary> True when the next thing the player sees (from step 'from' of 'node') is another choice or full-conversation line, with
        /// only talk / popups / sounds / meters before it. Anything that needs the player free (Wait, Wait Reach, Move To, Go To ...) = false. </summary>
        private bool ChoiceComesNext(HistoryEventNode node, int from)
        {
            if (node == null) return false;
            if (node.steps != null)
                for (int i = Mathf.Max(0, from); i < node.steps.Count; i++)
                {
                    var s = node.steps[i];
                    if (s == null || !Pass(s)) continue;
                    switch (s.type)
                    {
                        case EventStepType.Line: if (s.delivery == LineDelivery.FullConversation) return true; break;
                        case EventStepType.Popup: case EventStepType.Stage: case EventStepType.Sound: case EventStepType.Meter:
                        case EventStepType.SetVariable: case EventStepType.AddVariable: case EventStepType.HistoryFlag: case EventStepType.Stress:
                        case EventStepType.CameraFocus: case EventStepType.CameraReturn: case EventStepType.Face: case EventStepType.Show:
                        case EventStepType.Hide: case EventStepType.Result: break;
                        default: return false;
                    }
                }
            return node.choices != null && node.choices.Count > 0;
        }

        private void Pause(bool on)
        {
            if (on) { if (pauseDepth++ == 0) { savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f; Time.timeScale = 0f; } }
            else if (pauseDepth > 0 && --pauseDepth == 0) Time.timeScale = savedTimeScale;
        }

        /// <summary> Camera to an actor; holds the current view so GameCamera glides on unscaled time while paused. </summary>
        private bool Focus(string role)
        {
            var g = One(role);
            if (cam == null || g == null) return false;
            if (!camSaved) { camPrev = cam.Target; camSaved = true; }
            cam.Target = g.transform;
            if (!cam.ViewHeld) { cam.HoldView(cam.CurrentView); focusHeldView = true; }
            return true;
        }

        private void Unfocus()
        {
            if (cam == null) return;
            if (camSaved) { cam.Target = camPrev; camSaved = false; }
            if (focusHeldView) { cam.ReleaseView(); focusHeldView = false; }
        }

        /// <summary> Results panel (Sean 2026-11-04): the result's lines + every variable, after any fade; pad A dismisses it
        /// (auto-closes after 15 s only when no pad can be read). </summary>
        private IEnumerator DoResult(EventStep s)
        {
            Debug.Log("[Event] RESULT: " + s.text);
            var b = new System.Text.StringBuilder("RESULT\n");
            foreach (var part in (s.text ?? "").Split(new[] { ". " }, StringSplitOptions.RemoveEmptyEntries)) b.Append("- ").Append(part.TrimEnd('.')).Append('\n');
            b.Append("\nVariables:\n");
            if (variables != null) foreach (var v in variables) if (v != null && !string.IsNullOrEmpty(v.name)) b.Append(v.name).Append(" = ").Append(v.value.ToString("0.##")).Append("    ");
            b.Append("\n\n(A to continue)");
            resultText = b.ToString();
            while (fadeAlpha > 0.01f) yield return null;
            float t = 0f;
            while (true)
            {
                yield return null;
                t += Time.unscaledDeltaTime;
                var pm = PadMove();
                if (pm != null && Pressed(pm, true) == 3) break;
                if (pm == null && t > 15f) break;
            }
            resultText = "";
        }

        private IEnumerator DoSound(EventStep s)
        {
            SoundEntry e = null;
            if (sounds != null) foreach (var x in sounds) if (x != null && string.Equals(x.name, s.target, StringComparison.OrdinalIgnoreCase)) { e = x; break; }
            var at = Point(s.actor);
            Vector3 pos = at != null ? at.position : transform.position;
            if (e != null && e.clip != null)
            {
                var own = at != null ? at.GetComponentInChildren<AudioSource>() : null;
                var src = own != null ? own : audioSource;
                if (src != null) { if (src == audioSource && src.gameObject != gameObject) src.transform.position = pos; src.PlayOneShot(e.clip); }
            }
            else if (e == null) Debug.LogWarning("[Event] sound field '" + s.target + "' is not in the Sounds list (placeholder popup only).");
            if (s.noiseRadius > 0f) Noise.Emit(pos, s.noise, s.noiseRadius, gameObject);
            if (string.Equals(s.target, "HandgunShot", StringComparison.OrdinalIgnoreCase) && at != null) SetT(at.GetComponentInChildren<Animator>(), "HeavyAction");   // one shot per HeavyAction
            string text = !string.IsNullOrEmpty(s.text) ? s.text : e != null && !string.IsNullOrEmpty(e.caption) ? e.caption : "[" + Spaced(s.target) + " Heard]";
            float d = s.duration > 0f ? s.duration : 1.5f;
            centerText = text; centerUntil = Time.unscaledTime + Mathf.Max(d, 1.5f);
            if (s.wait) yield return Wait(d, false);
        }

        private IEnumerator DoWaitReach(EventStep s)
        {
            var who = string.IsNullOrEmpty(s.actor) ? PlayerObj() : One(s.actor);
            var pt = Point(s.target);
            if (who == null || pt == null) { Missing("actor / marker", (s.actor ?? "") + " -> " + s.target); yield break; }
            var col = pt.GetComponent<Collider>();
            float r = s.value > 0f ? s.value : 2f, t = 0f;
            while (true)
            {
                Vector3 p = who.transform.position;
                bool inside = col != null ? col.bounds.Contains(new Vector3(p.x, col.bounds.center.y, p.z)) : Flat(p - pt.position).magnitude <= r;
                if (inside) { if (!string.IsNullOrEmpty(s.text)) SetVariable(s.text, 1f); yield break; }
                if (s.duration > 0f && t >= s.duration)
                {
                    if (!string.IsNullOrEmpty(s.text)) SetVariable(s.text, 0f);
                    if (s.node != null) { jumpTo = s.node; jumped = true; }
                    yield break;
                }
                yield return null;
                t += Time.unscaledDeltaTime;
            }
        }

        private IEnumerator DoMove(EventStep s)
        {
            var dest = Point(s.target);
            if (dest == null) { Missing("marker/actor", s.target); yield break; }
            var face = string.IsNullOrEmpty(s.text) ? null : Point(s.text);
            var mine = new List<Mover>();
            foreach (var g in Resolve(s.actor))
            {
                if (g.transform == dest) continue;
                StopMover(g);
                var m = new Mover { who = g, move = SurvivorMovement.For(g), dest = dest, face = face, run = s.run, follow = s.keepFollowing,
                                    radius = s.value > 0f ? s.value : 1.2f, speed = s.speed > 0f ? s.speed : 4f };
                if (m.move == null) m.move = g.GetComponentInChildren<SurvivorMovement>();
                movers.Add(m); mine.Add(m);
            }
            if (!s.wait || s.keepFollowing) yield break;
            float t = 0f;
            while (t < 25f)
            {
                bool all = true;
                foreach (var m in mine) if (!m.arrived && movers.Contains(m)) { all = false; break; }
                if (all) yield break;
                yield return null;
                t += Time.unscaledDeltaTime;
            }
            Debug.LogWarning("[Event] MoveTo " + s.actor + " -> " + s.target + " timed out (25 s) - carrying on.");
        }

        /// <summary> Event animator states (BasicController Actions layer / Infected Base Layer "EV ..." states), played through the
        /// EventAnim (int) + EventPlay (trigger) parameters. Twitch shares Twitch Walk (no twitch clip yet). </summary>
        public static readonly Dictionary<string, int> EventAnims = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Pickup", 1 }, { "Drop Sack", 2 }, { "Put Down Sack", 3 }, { "Throw Sack", 4 }, { "Kneel", 5 }, { "Crying", 6 }, { "Crying End", 7 },
            { "Crying Extra", 8 }, { "Twitch", 10 }, { "Twitch Walk", 10 }, { "Bite", 11 }, { "Push Off", 12 }, { "Fall Back", 13 }, { "Stand Up", 14 },
        };

        private static bool HasParam(Animator a, string n, AnimatorControllerParameterType t)
        {
            if (a == null || a.runtimeAnimatorController == null) return false;
            foreach (var p in a.parameters) if (p.type == t && p.name == n) return true;
            return false;
        }

        private static void SetI(Animator a, string n, int v) { if (HasParam(a, n, AnimatorControllerParameterType.Int)) a.SetInteger(n, v); }
        private static void SetB(Animator a, string n, bool v) { if (HasParam(a, n, AnimatorControllerParameterType.Bool)) a.SetBool(n, v); }
        private static void SetT(Animator a, string n) { if (HasParam(a, n, AnimatorControllerParameterType.Trigger)) a.SetTrigger(n); }

        /// <summary> Parameter-driven: Draw / Aim = CombatMode 2 + ActionType 100 + Aiming; Holster = CombatMode 0; others = EventAnim id + EventPlay. </summary>
        private IEnumerator DoAnim(EventStep s, string state, string layerName, string label)
        {
            float d = s.duration > 0f ? s.duration : 0.6f;
            string k = (state ?? "").Trim();
            foreach (var g in Resolve(s.actor))
            {
                var a = g.GetComponentInChildren<Animator>();
                if (a == null) continue;
                if (s.type == EventStepType.DrawHandgun || k.Equals("Aim", StringComparison.OrdinalIgnoreCase) || k.Equals("Aim Shotgun", StringComparison.OrdinalIgnoreCase))
                { SetI(a, "CombatMode", 2); SetI(a, "ActionType", 100); SetB(a, "Aiming", true); }
                else if (s.type == EventStepType.HolsterHandgun) { SetB(a, "Aiming", false); SetI(a, "CombatMode", 0); SetI(a, "ActionType", 0); }
                else if (EventAnims.TryGetValue(k, out int id)) { SetI(a, "EventAnim", id); SetT(a, "EventPlay"); }
                else { if (logSteps) Debug.Log("[Event] no event state for '" + k + "' on " + g.name + " - skipped."); continue; }
                if (s.value > 0f) StartCoroutine(AnimSpeed(a, s.value, d));
            }
            if (s.wait) yield return Wait(d, false);
        }

        private static IEnumerator AnimSpeed(Animator a, float speed, float seconds)
        {
            if (a == null) yield break;
            a.speed = speed;
            float t = 0f; while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
            if (a != null) a.speed = 1f;
        }

        private void DoAttach(EventStep s)
        {
            var prop = One(s.target); var holder = One(s.actor);
            if (prop == null || holder == null) { Missing("prop / actor", s.target + " -> " + s.actor); return; }
            var a = holder.GetComponentInChildren<Animator>();
            Transform hand = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand == null) hand = holder.transform;
            var rb = prop.GetComponent<Rigidbody>();
            if (!held.ContainsKey(prop)) held[prop] = new Held { parent = prop.transform.parent, kinematic = rb != null && rb.isKinematic, collide = rb == null || rb.detectCollisions };
            if (rb != null) { rb.isKinematic = true; rb.detectCollisions = false; }
            prop.SetActive(true);
            prop.transform.SetParent(hand, true);
            prop.transform.position = hand.position;
        }

        private void DoDetach(EventStep s)
        {
            var prop = One(s.target);
            if (prop == null) { Missing("prop", s.target); return; }
            held.TryGetValue(prop, out var h);
            prop.transform.SetParent(h != null ? h.parent : null, true);
            var at = string.IsNullOrEmpty(s.text) ? null : Point(s.text);
            Vector3 p = at != null ? at.position + Vector3.right * 0.5f : prop.transform.position;
            p.y = (at != null ? at.position.y : prop.transform.position.y) + 0.1f;
            if (at == null && Physics.Raycast(prop.transform.position + Vector3.up * 0.2f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + 0.05f;   // straight down
            prop.transform.position = p;
            var rb = prop.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = h != null && h.kinematic; rb.detectCollisions = h == null || h.collide; }
            held.Remove(prop);
        }

        private void DoMeter(EventStep s)
        {
            bool lean = CharacterStats.TryParseLean(s.text, out var scale, out float sign);
            // 2026-11-05: companion drift steps (If Variable = CompanionDrift) may move any scale for companions.
            bool drift = companionDrift && string.Equals((s.ifVariable ?? "").Trim(), "CompanionDrift", StringComparison.OrdinalIgnoreCase);
            if (!lean) { DoScale(s, drift); return; }
            bool group = IsGroup(s.actor);
            string label = group ? (Key(s.actor) == "companions" ? "Companions" : "All Squad") : Display(s.actor);
            string pts = (s.value >= 0f ? "+" : "") + s.value.ToString("0.##");
            if (group && scale != Temperament.BoldCautious && !drift) { Debug.LogWarning("[Event] squad meter " + s.text + " skipped: the squad only changes Bold / Cautious."); return; }
            var player = PlayerObj(); int applied = 0;
            foreach (var g in Resolve(s.actor))
            {
                if (g != player && scale != Temperament.BoldCautious && !drift) { Debug.LogWarning("[Event] " + Display(RoleOf(g)) + ": companions only change Bold / Cautious - " + s.text + " skipped."); continue; }
                var st = Stats(g);   // 2026-11-08: also finds stats on the survivor's "Character" child
                if (st != null) { st.Nudge(scale, sign * s.value * meterPointScale); applied++; }
                else Debug.LogWarning("[Event] " + g.name + " has no CharacterStats - meter " + s.text + " not stored.");
            }
            if (showMeterPopups) Corner(label + ": " + Spaced(s.text) + " " + pts + (applied == 0 ? " (not stored)" : ""), Color.white);
        }

        /// <summary> 2026-11-05: a Meter word that is not one of the four temperament scales goes to the prototype scales (points). </summary>
        private void DoScale(EventStep s, bool drift)
        {
            if (string.IsNullOrEmpty(s.text)) { Debug.LogWarning("[Event] Meter step with no word."); return; }
            bool group = IsGroup(s.actor);
            string label = group ? (Key(s.actor) == "companions" ? "Companions" : "All Squad") : Display(s.actor);
            string pts = (s.value >= 0f ? "+" : "") + s.value.ToString("0.##");
            var player = PlayerObj(); int applied = 0;
            foreach (var g in Resolve(s.actor))
            {
                if (g != player && !drift) { Debug.LogWarning("[Event] " + Display(RoleOf(g)) + ": companions only change Bold / Cautious - " + s.text + " skipped."); continue; }
                var st = Stats(g);
                if (st != null) { st.NudgeScale(s.text, s.value); applied++; }
                else Debug.LogWarning("[Event] " + g.name + " has no CharacterStats - scale " + s.text + " not stored.");
            }
            if (showMeterPopups) Corner(label + ": " + Spaced(s.text) + " " + pts + (applied == 0 ? " (not stored)" : ""), Color.white);
        }

        private static CharacterStats Stats(GameObject g)
        {
            if (g == null) return null;
            var st = CharacterParts.Get<CharacterStats>(g);   // 2026-11-08: the object, its parents or the character's "Character" child
            return st != null ? st : g.GetComponentInChildren<CharacterStats>();   // a group object holding the character
        }

        /// <summary> 2026-11-05: event Stress step - exact points per character (resistance not applied). </summary>
        private void DoStress(EventStep s)
        {
            string pts = (s.value >= 0f ? "+" : "") + s.value.ToString("0.##");
            foreach (var g in Resolve(s.actor))
            {
                var st = Stats(g);
                if (st == null) { Debug.LogWarning("[Event] " + g.name + " has no CharacterStats - Stress " + pts + " not stored."); continue; }
                st.AddStress(s.value);
                if (showStressPopups) Corner(Display(RoleOf(g)) + ": Stress " + pts + " (" + st.stress.ToString("0") + ")", new Color(1f, 0.6f, 0.5f));
            }
        }

        private static float ResistanceMult(StressLevel l) => l == StressLevel.High ? 0.75f : l == StressLevel.Low ? 1.25f : 1f;
        private static float RecoveryMult(StressLevel l) => l == StressLevel.High ? 1.5f : l == StressLevel.Low ? 0.5f : 1f;
        private readonly List<CharacterStats> stressHeld = new List<CharacterStats>();

        /// <summary> Copies the stress profiles onto the cast and holds natural recovery until the result fade. </summary>
        private void BeginStress()
        {
            ReleaseStress();
            if (cast == null) return;
            foreach (var c in cast)
            {
                if (c == null || c.obj == null) continue;
                var st = Stats(c.obj); if (st == null) continue;
                if (stressProfiles != null)
                    foreach (var p in stressProfiles)
                        if (p != null && Key(p.role) == Key(c.role))
                        {
                            if (p.resistance != StressLevel.Unchanged) st.stressResistance = ResistanceMult(p.resistance);
                            if (p.recovery != StressLevel.Unchanged) st.stressRecovery = RecoveryMult(p.recovery);
                        }
                if (holdStressUntilFade && c.inSquad && !stressHeld.Contains(st)) { st.holdStressRecovery = true; stressHeld.Add(st); }
            }
        }

        /// <summary> Stress starts recovering naturally again (result fade / event end). </summary>
        private void ReleaseStress()
        {
            foreach (var st in stressHeld) if (st != null) st.holdStressRecovery = false;
            stressHeld.Clear();
        }

        private IEnumerator DoFade(EventStep s)
        {
            ReleaseStress();   // 2026-11-05 (Sean): after the fade-out begins, Stress recovers naturally
            float d = s.duration > 0f ? s.duration : 2f, a = d * 0.35f, t = 0f;
            while (t < a) { yield return null; t += Time.unscaledDeltaTime; fadeAlpha = Mathf.Clamp01(t / a); }
            fadeAlpha = 1f;
            if (!string.IsNullOrEmpty(s.text)) { centerText = s.text; centerUntil = Time.unscaledTime + d * 0.3f; }
            var to = string.IsNullOrEmpty(s.target) ? null : Point(s.target);
            if (to != null)
            {
                int i = 0;
                foreach (var g in Resolve("Squad")) { StopMover(g); PlaceAt(g.transform, to.position + to.right * (1.4f * i), to.rotation); i++; }
            }
            else if (!string.IsNullOrEmpty(s.target)) Missing("marker", s.target);
            yield return Wait(d * 0.3f, false);
            t = 0f;
            while (t < a) { yield return null; t += Time.unscaledDeltaTime; fadeAlpha = 1f - Mathf.Clamp01(t / a); }
            fadeAlpha = 0f;
        }

        private void Finish()
        {
            if (logSteps) Debug.Log("[Event] " + eventName + " ended. Path: " + string.Join(" | ", path));
            if (recordToHistory && history != null)
            {
                var who = new List<string>();
                if (cast != null) foreach (var c in cast) if (c != null && c.obj != null && CharacterParts.Get<CharacterStats>(c.obj) != null) who.Add(Relationships.IdOf(c.obj.transform));
                history.Record(eventId, eventName, "Path: " + string.Join(" | ", path), who, who, transform.position, "Hills Farm", 80);
            }
            routine = null; Cleanup();
        }

        private void Cleanup()
        {
            foreach (var m in movers) if (m != null && m.move != null) { m.move.SetMove(Vector3.zero, 0f, false); m.move.FacingGoal = null; }
            movers.Clear();
            ReleaseStress();
            running = false; restrictOn = false; holdRadius = 0f; slowFactor = 1f; dimAlpha = 0f; fadeAlpha = 0f; shownChoices = null;
            Unfocus();
            convoUp = false; bubbles.Clear();
            while (pauseDepth > 0) Pause(false);
            SurvivorMovement.LockMovement(this, false);
        }

        // ------------------------------------------------------------------ per frame: scripted moves + restrictions

        private void Update()
        {
            if (!running) return;
            float dt = Time.deltaTime;
            for (int i = movers.Count - 1; i >= 0; i--)
            {
                var m = movers[i];
                if (m == null || m.who == null || m.dest == null || !m.who.activeInHierarchy) { movers.RemoveAt(i); continue; }
                Vector3 to = Flat(m.dest.position - m.who.transform.position);
                // 2026-11-05 (Sean: whoever you switch to is the player): the character being played is never steered by the event -
                // its own stick moves it (it was walking in place: the event zeroed its move every frame after the stick set it)
                bool played = m.move != null && m.move.HasControl;
                if (to.magnitude <= m.radius)
                {
                    if (m.move != null && !played) { m.move.SetMove(Vector3.zero, 0f, false); if (m.face != null) m.move.FaceDirection(Flat(m.face.position - m.who.transform.position)); m.move.FacingGoal = null; }
                    m.arrived = true;
                    if (!m.follow) movers.RemoveAt(i);
                    continue;
                }
                if (played) continue;
                if (m.move != null)
                {
                    m.move.SetMove(to.normalized, m.run ? 1f : 0.45f, false);
                    m.move.FacingGoal = m.face != null ? Flat(m.face.position - m.who.transform.position) : (Vector3?)null;
                }
                else
                {
                    var tr = m.who.transform;
                    tr.position = Vector3.MoveTowards(tr.position, new Vector3(m.dest.position.x, tr.position.y, m.dest.position.z), m.speed * slowFactor * dt);
                    if (to.sqrMagnitude > 0.0001f) tr.rotation = Quaternion.LookRotation(to.normalized);
                }
            }

            var pm = SurvivorMovement.Player != null && SurvivorMovement.Player.HasControl ? SurvivorMovement.Player : PlayerMove();   // whoever is being played (2026-11-05)
            if (pm == null) return;
            bool scripted = false; foreach (var m in movers) if (m.move == pm) { scripted = true; break; }
            if (scripted) return;
            Vector3 intent = pm.MoveIntent, pos = pm.transform.position;
            if (intent.sqrMagnitude < 0.0004f) return;
            if (restrictOn && restrictHouse != null)
            {
                Vector3 toHouse = Flat(restrictHouse.position - pos);
                if (toHouse.sqrMagnitude > 0.01f && Vector3.Dot(Flat(intent).normalized, toHouse.normalized) > restrictDot)
                {
                    pm.SetMove(Vector3.zero, 0f, false);
                    var f = Point(restrictFaceMarker); if (f != null) pm.FaceDirection(Flat(f.position - pos));
                    if (Time.unscaledTime >= nextRestrictLine && !string.IsNullOrEmpty(restrictLine))
                    {
                        var re = Entry(restrictSpeaker); var rp = re != null ? re.profile : null;
                        if (UnityEngine.Random.value <= (rp != null ? Mathf.Max(rp.talkFrequency, 0.5f) : 1f))
                            Say(One(restrictSpeaker), rp, SpeakerProfile.NameOf(rp, Display(restrictSpeaker)), restrictLine, 2.5f);
                        nextRestrictLine = Time.unscaledTime + restrictLineCooldown;
                    }
                    return;
                }
            }
            if (holdRadius > 0f && holdPoint != null)
            {
                Vector3 off = Flat(pos - holdPoint.position);
                if (off.magnitude >= holdRadius && Vector3.Dot(Flat(intent), off) > 0f) pm.SetMove(Vector3.zero, 0f, false);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static string Key(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace(" ", "").ToLowerInvariant();
        private static bool IsGroup(string role) { var k = Key(role); return k == "squad" || k == "allsquad" || k == "companions"; }
        private static string Or(string a, string b) => string.IsNullOrEmpty(a) ? b : a;
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private static string Spaced(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var b = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++) { if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1]) && s[i - 1] != ' ') b.Append(' '); b.Append(s[i]); }
            return b.ToString();
        }

        private CastEntry Entry(string role)
        {
            if (cast == null) return null;
            var k = Key(role);
            foreach (var c in cast) if (c != null && Key(c.role) == k) return c;
            return null;
        }

        private string RoleOf(GameObject g) { if (cast != null) foreach (var c in cast) if (c != null && c.obj == g) return c.role; return g != null ? g.name : ""; }

        private string Display(string role)
        {
            if (string.IsNullOrEmpty(role)) return "";
            var e = Entry(role);
            return e != null && !string.IsNullOrEmpty(e.displayName) ? e.displayName : Spaced(role);
        }

        private GameObject PlayerObj()
        {
            var e = Entry(playerRole);
            if (e != null && e.obj != null) return e.obj;
            var p = SurvivorMovement.Player;
            return p != null ? p.gameObject : null;
        }

        /// <summary> Whose pads to read: the cast player if it has control, else whoever is being played (SurvivorMovement.Player). </summary>
        private SurvivorMovement PadMove()
        {
            var m = PlayerMove();
            if (m != null && m.HasControl) return m;
            var p = SurvivorMovement.Player;
            return p != null && p.HasControl ? p : null;
        }

        private SurvivorMovement PlayerMove()
        {
            var g = PlayerObj(); if (g == null) return null;
            var m = SurvivorMovement.For(g);
            return m != null ? m : g.GetComponentInChildren<SurvivorMovement>();
        }

        private readonly List<GameObject> resolved = new List<GameObject>();
        /// <summary> Role / group -> scene objects (never null; missing ones are warned and left out). </summary>
        private List<GameObject> Resolve(string role)
        {
            resolved.Clear();
            var k = Key(role);
            if (k == "" || k == "player") { var p = PlayerObj(); if (p != null) resolved.Add(p); else Missing("player", playerRole); return resolved; }
            if (IsGroup(role))
            {
                var pk = Key(playerRole);
                if (cast != null) foreach (var c in cast) if (c != null && c.inSquad && c.obj != null && (k != "companions" || Key(c.role) != pk)) resolved.Add(c.obj);
                return resolved;
            }
            var e = Entry(role);
            if (e != null && e.obj != null) resolved.Add(e.obj); else Missing("actor", role);
            return resolved;
        }

        private GameObject One(string role) { var l = Resolve(role); return l.Count > 0 ? l[0] : null; }

        /// <summary> Marker name first, then a cast role. Null if neither is wired. </summary>
        private Transform Point(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var k = Key(name);
            if (markers != null) foreach (var m in markers) if (m != null && m.point != null && Key(m.name) == k) return m.point;
            if (k == "player") { var p = PlayerObj(); return p != null ? p.transform : null; }
            var e = Entry(name);
            return e != null && e.obj != null ? e.obj.transform : null;
        }

        private void StopMover(GameObject g)
        {
            for (int i = movers.Count - 1; i >= 0; i--)
                if (movers[i] != null && movers[i].who == g) { if (movers[i].move != null) { movers[i].move.SetMove(Vector3.zero, 0f, false); movers[i].move.FacingGoal = null; } movers.RemoveAt(i); }
        }

        private static void Face(GameObject g, Vector3 at)
        {
            Vector3 d = Flat(at - g.transform.position); if (d.sqrMagnitude < 0.0001f) return;
            var m = SurvivorMovement.For(g);
            if (m != null) { m.FacingGoal = null; m.FaceDirection(d); }
            else g.transform.rotation = Quaternion.LookRotation(d.normalized);
        }

        private static void PlaceAt(Transform t, Vector3 p, Quaternion r)
        {
            var rb = t.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = p; rb.rotation = r; if (!rb.isKinematic) rb.linearVelocity = Vector3.zero; }
            t.SetPositionAndRotation(p, r);
        }

        private void Missing(string what, string name) { Debug.LogWarning("[Event] " + eventName + ": " + what + " '" + name + "' is not wired - step skipped."); }

        private void Caption(string text, float seconds) { caption = text; captionUntil = Time.unscaledTime + seconds; }

        private void Corner(string text, Color color, float seconds = -1f)
        {
            pops.Insert(0, new Pop { text = text, color = color, until = Time.unscaledTime + (seconds > 0f ? seconds : popupSeconds) });
            while (pops.Count > Mathf.Max(1, popupMax)) pops.RemoveAt(pops.Count - 1);
        }

        // ------------------------------------------------------------------ test UI

        private static Font FontOf(SpeakerProfile p) => p != null && p.font != null ? p.font.sourceFontFile : null;

        private static void StyleFor(GUIStyle st, SpeakerProfile p, int baseSize)
        {
            st.font = FontOf(p);
            st.normal.textColor = p != null ? p.textColor : Color.white;
            var bs = p != null ? p.bubbleStyle : BubbleStyle.Normal;
            st.fontSize = bs == BubbleStyle.Shout ? baseSize + 4 : bs == BubbleStyle.Whisper ? baseSize - 3 : baseSize;
            st.fontStyle = bs == BubbleStyle.Shout ? FontStyle.Bold : bs == BubbleStyle.Whisper || bs == BubbleStyle.Thought ? FontStyle.Italic : FontStyle.Normal;
        }

        private void DrawBubbles(float now, float h)
        {
            var c = Camera.main; if (c == null) return;
            var keep = GUI.color;
            for (int i = bubbles.Count - 1; i >= 0; i--)
            {
                var b = bubbles[i];
                if (b == null || b.who == null || now >= b.until) { bubbles.RemoveAt(i); continue; }
                Vector3 wp = b.who.transform.position + Vector3.up * (b.prof != null ? b.prof.bubbleHeight : 2.1f);
                Vector3 sp = c.WorldToScreenPoint(wp);
                if (sp.z <= 0f || sp.z > bubbleMaxDistance) continue;
                StyleFor(bubbleStyle, b.prof, 15);
                string t = (b.name.Length > 0 ? b.name + ": " : "") + b.text;
                float hh = bubbleStyle.CalcHeight(new GUIContent(t), bubbleWidth - 12f) + 12f;
                var r = new Rect(sp.x - bubbleWidth * 0.5f, h - sp.y - hh, bubbleWidth, hh);
                GUI.color = b.prof != null ? b.prof.boxColor : new Color(0.08f, 0.08f, 0.08f, 0.85f);
                if (b.prof != null && b.prof.bubbleStyle == BubbleStyle.Radio) GUI.color = new Color(0.1f, 0.25f, 0.12f, 0.9f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = keep;
                GUI.Label(new Rect(r.x + 6f, r.y + 6f, r.width - 12f, r.height - 12f), t, bubbleStyle);
            }
            GUI.color = keep;
        }

        private void DrawConvo(SpeakerProfile p, string name, string body, float w, float h)
        {
            var keep = GUI.color;
            var r = new Rect(w * 0.1f, h - 230f, w * 0.8f, 190f);
            GUI.color = p != null ? p.boxColor : new Color(0.08f, 0.08f, 0.08f, 0.85f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = keep;
            float x = r.x + 15f;
            if (p != null && p.portrait != null && p.portrait.texture != null)
            {
                var tr = p.portrait.textureRect; var tex = p.portrait.texture;
                var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
                GUI.DrawTextureWithTexCoords(new Rect(x, r.y + 15f, 160f, 160f), tex, uv);
                x += 175f;
            }
            StyleFor(nameStyle, p, 20); nameStyle.fontStyle = FontStyle.Bold;
            StyleFor(convoStyle, p, 18);
            GUI.Label(new Rect(x, r.y + 12f, r.xMax - x - 15f, 30f), name, nameStyle);
            GUI.Label(new Rect(x, r.y + 48f, r.xMax - x - 15f, r.height - 60f), body, convoStyle);
        }

        private void OnGUI()
        {
            if (boxStyle == null) boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            if (bubbleStyle == null) bubbleStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            if (convoStyle == null) convoStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            if (nameStyle == null) nameStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft };
            if (popStyle == null) popStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            float now = Time.unscaledTime, w = Screen.width, h = Screen.height;
            var keep = GUI.color;
            if (dimAlpha > 0f) { GUI.color = new Color(0f, 0f, 0f, dimAlpha); GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture); }
            if (fadeAlpha > 0f) { GUI.color = new Color(0f, 0f, 0f, fadeAlpha); GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture); }
            GUI.color = keep;
            if (now < stageUntil && !string.IsNullOrEmpty(stageText)) GUI.Box(new Rect(w * 0.2f, 20f, w * 0.6f, 60f), stageText, boxStyle);
            if (now < centerUntil && !string.IsNullOrEmpty(centerText)) GUI.Box(new Rect(w * 0.3f, h * 0.4f, w * 0.4f, 60f), centerText, boxStyle);
            if (now < captionUntil && !string.IsNullOrEmpty(caption)) GUI.Box(new Rect(w * 0.15f, h - 130f, w * 0.7f, 90f), caption, boxStyle);
            DrawBubbles(now, h);
            if (convoUp || shownChoices != null)
            {
                string body = convoText;
                if (shownChoices != null)
                {
                    var b = new System.Text.StringBuilder();
                    foreach (var c in shownChoices) if (c != null) b.Append(c.button).Append("  ").Append(c.label).Append("        ");
                    body = b.ToString();
                }
                else if (!string.IsNullOrEmpty(body)) body = "\"" + body + "\"";
                DrawConvo(convoProf, convoName, body, w, h);
            }
            float y = 20f;
            for (int i = 0; i < pops.Count; i++)
            {
                var p = pops[i]; if (p == null || now >= p.until) continue;
                float a = Mathf.Clamp01((p.until - now) / 0.5f);
                GUI.color = new Color(0f, 0f, 0f, 0.8f * a); GUI.Label(new Rect(w - 422f, y + 2f, 400f, 26f), p.text, popStyle);
                GUI.color = new Color(p.color.r, p.color.g, p.color.b, a); GUI.Label(new Rect(w - 424f, y, 400f, 26f), p.text, popStyle);
                y += 26f;
            }
            GUI.color = keep;
            if (!string.IsNullOrEmpty(resultText))
            {
                GUI.color = new Color(0f, 0f, 0f, 0.6f); GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture); GUI.color = keep;
                var rs = new GUIStyle(boxStyle) { alignment = TextAnchor.UpperLeft, fontSize = 17, padding = new RectOffset(20, 20, 16, 16) };
                GUI.Box(new Rect(w * 0.15f, h * 0.15f, w * 0.7f, h * 0.7f), resultText, rs);
            }
        }
    }
}
