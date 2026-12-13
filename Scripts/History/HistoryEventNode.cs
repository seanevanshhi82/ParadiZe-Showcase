// History event nodes (2026-11-03 Sarge, Docs/Farm Event Prototype - Implementation Script.md). DATA ONLY: one asset = one beat of an event
// (a scene, a choice result or an outcome). HistoryEventRunner (one per event, in the scene) plays the Steps in order, then shows the
// Choices (pad X / Y / B / A, read from the Player's own PlayerInput pads) or goes to Next. No choices and no Next = the event ends.
// Actors and markers are NAMES ("Sab", "Lucy", "Bex", "Squad", "Companions", "Treeline") that the runner maps to scene objects, so the
// same assets work in any scene. Create: Assets > Create > Ztopia > History Event Node. Farm data: Assets/-Data/Events/Farm.
// Every step may carry a condition (If Variable / If Compare / If Value): it only runs when the runner variable passes.
using System;
using System.Collections.Generic;
using UnityEngine;
using ParadiZe.Animals;
using ParadiZe.CameraSystem;

namespace ItsNotSoBad
{
    /// <summary> Pad face buttons (Xbox names): X = West, Y = North, B = East, A = South (Interact map Option1..4). </summary>
    public enum EventButton { X = 0, Y = 1, B = 2, A = 3 }

    /// <summary> How a Line is delivered. AmbientBubble: over the head, never holds the event, said only Talk Frequency of the time, several at
    /// once. DiscussionBubble: over the head, always said, the game keeps running (the event may wait for it). FullConversation: pauses
    /// the game (Time.timeScale 0), portrait box at the bottom, optional camera focus. Choices are always Full Conversation. </summary>
    public enum LineDelivery { AmbientBubble = 0, DiscussionBubble = 1, FullConversation = 2 }

    public enum EventStepType
    {
        Line = 0,            // Actor says Text, delivered as Delivery (bubble / full conversation) with Speaker's look. Duration 0 = auto by length.
                             //   Line Id = key for a later Ink source (HistoryEventRunner.LineText); Text stays the fallback / exact script line.
        Popup = 1,           // Text in the middle of the screen (e.g. "[Scream Heard]") for Duration (0 = 2 s).
        Stage = 2,           // Stage-direction placeholder: "[Stage] Text" at the top for Duration (0 = 2 s). For beats not automated yet.
        Sound = 3,           // Target = sound field name (runner Sounds list). Plays the clip if one is assigned, always shows Text (empty = "[<Name> Heard]").
        Wait = 4,            // Duration seconds.
        WaitReach = 5,       // Actor (empty = player) reaches Target (marker or actor; a marker with a Collider = inside it, else within Value m, 0 = 2).
                             //   Duration > 0 = time limit. Text = variable set to 1 (reached) / 0 (timed out). Timed out + Node = go to Node.
        MoveTo = 6,          // Actor walks (Run = runs) to Target (marker or actor). Text = actor to keep facing (walk backward / aim).
                             //   Wait = hold until there (Value = arrive radius, 0 = 1.2). Keep Following = follow a moving actor until Stop.
        Stop = 7,            // Actor stops a MoveTo.
        Face = 8,            // Actor turns toward Target.
        Show = 9,            // Actor's object on (SetActive true).
        Hide = 10,           // Actor's object off.
        Place = 11,          // Actor snaps to Target (marker or actor) position + rotation.
        PlayAnim = 12,       // Actor's Animator cross-fades to state Text on layer Target (empty = any layer that has it). Value > 0 = animator speed
                             //   for Duration (0 = 0.6 s). Missing state = a "[Anim needed]" placeholder popup.
        DrawHandgun = 13,    // PlayAnim with state Text (empty = "Equip") on layer Target (empty = "Ranged Weapon"); placeholder popup if missing.
        HolsterHandgun = 14, // Same with "Unequip".
        Attach = 15,         // Prop Target (e.g. "Sack Sab") goes into Actor's right hand (or onto the actor). Rigidbody goes kinematic.
        Detach = 16,         // Prop Target is let go; Text = marker / actor to drop it at (empty = where it is).
        Kill = 17,           // Actor dies (CharacterHealth.Die); no health = hidden.
        Meter = 18,          // Actor ("Sab", "Squad", ...) temperament: Text = word (Bold, Cautious, Merciful, Ruthless, Selfless, Selfish,
                             //   Trusting, Suspicious), Value = points (+5). Squad / companions: Bold / Cautious only. Shows the corner popup.
                             //   2026-11-05: any other word (Planner, Community, Hopeful, Individualistic, Assertive, Honest, Pragmatic ...)
                             //   goes to CharacterStats' prototype scales (points, not -1..+1). Companion steps with If Variable
                             //   "CompanionDrift" may use any word (runner Companion Drift toggle, off by default).
        SetVariable = 19,    // Runner variable Text = Value.
        AddVariable = 20,    // Runner variable Text += Value.
        HistoryFlag = 21,    // HistoryManager.SetFlag(Text) (only if a HistoryManager is in the scene).
        CameraFocus = 22,    // GameCamera follows Actor.
        CameraReturn = 23,   // GameCamera back to who it followed before.
        ScreenFade = 24,     // Fade to black, Text = popup on black (e.g. "[Vista Map]"), Target = marker the squad moves to (optional), fade back. Duration 0 = 2 s.
        SlowMotion = 25,     // Value = speed of scripted movers (bird) 0.1 = 10 %, 1 = normal; screen dims while below 1. Time.timeScale untouched.
        RestrictTowardHouse = 26, // Value 1 = on: the player cannot move toward Target (the house); they face the runner's Restrict Face Marker
                             //   and Actor says Text (cooldown). Value 0 = off.
        HoldPlayer = 27,     // Value > 0 = the player cannot leave Value m of Target (keeps the farmhouse on screen). 0 = off.
        WaitOffscreen = 28,  // Wait until Actor is off camera (GameCamera.InView). Duration = time limit (0 = 10 s).
        GoTo = 29,           // Go to Node (use the condition for a branch).
        End = 30,            // The event ends here.
        Result = 31,         // Result summary popup (Text) in the corner list + log. Duration 0 = 5 s.
        Stress = 32,         // 2026-11-05 Claude (Sean's Farm stress table): Actor's Stress += Value (CharacterStats.AddStress, 0-100; negative
                             //   lowers it). Groups work ("Squad", "Companions"). Event values are exact per character - Stress Resistance is
                             //   NOT applied on top (Sean's numbers already include it). Shows the corner popup ("Lucy: Stress +8").
    }

    [Serializable]
    public class EventStep
    {
        public EventStepType type = EventStepType.Stage;
        [Tooltip("Who: a cast role (Sab, Lucy, Bex, Kay, MrHill, Sally, Bird) or a group (Squad = everyone in the squad, Companions = squad minus the player). Empty = the player.")]
        public string actor = "";
        [Tooltip("Dialogue line, popup text, animation state, temperament word or variable name (see the step type).")]
        [TextArea(1, 4)] public string text = "";
        [Tooltip("Line: who is talking (portrait, font, bubble style). Empty = the cast entry's profile.")]
        public SpeakerProfile speaker;
        [Tooltip("Line: bubble (game runs) or full conversation (game pauses, portrait box).")]
        public LineDelivery delivery = LineDelivery.DiscussionBubble;
        [Tooltip("Line: stable id (e.g. farm.hill.sally_stop) so Ink can supply the text later. Empty = use Text.")]
        public string lineId = "";
        [Tooltip("Line (Full Conversation): camera focuses the speaker while the line is up.")]
        public bool focusCamera = false;
        [Tooltip("Marker / actor / prop / sound field / animator layer (see the step type).")]
        public string target = "";
        public float value = 0f;
        [Min(0f)] public float duration = 0f;
        [Tooltip("MoveTo: run instead of walk.")] public bool run = false;
        [Tooltip("Hold the event until this step finishes (MoveTo, Line, Sound, PlayAnim).")] public bool wait = true;
        [Tooltip("MoveTo: keep following a moving actor until a Stop step.")] public bool keepFollowing = false;
        [Tooltip("MoveTo for objects without SurvivorMovement (bird, truck): metres per second. 0 = 4.")] [Min(0f)] public float speed = 0f;
        [Tooltip("Sound: also emit a game Noise (infected / fears hear it) of this kind and radius. Radius 0 = no noise.")]
        public NoiseKind noise = NoiseKind.Impact;
        [Min(0f)] public float noiseRadius = 0f;
        [Tooltip("GoTo / WaitReach timeout: the node to jump to.")] public HistoryEventNode node;
        [Tooltip("Only run this step when runner variable If Variable passes If Compare If Value. Empty = always.")]
        public string ifVariable = "";
        public Compare ifCompare = Compare.AtLeast;
        public float ifValue = 1f;
    }

    [Serializable]
    public class EventChoice
    {
        public EventButton button = EventButton.X;
        public string label = "";
        [Tooltip("Where this choice goes. Empty = the node's Next (or the end).")]
        public HistoryEventNode next;
    }

    [CreateAssetMenu(menuName = "Ztopia/History Event Node", fileName = "New Event Node")]
    public class HistoryEventNode : ScriptableObject
    {
        public string nodeId = "";
        public string title = "";
        [TextArea(2, 6)] public string notes = "";
        public List<EventStep> steps = new List<EventStep>();
        [Tooltip("Shown after the steps (always Full Conversation: the game pauses). Empty = go straight to Next.")]
        public List<EventChoice> choices = new List<EventChoice>();
        [Tooltip("Seconds before Timeout Choice is picked automatically. 0 = wait for the player.")]
        [Min(0f)] public float choiceTimeout = 0f;
        [Tooltip("Index into Choices picked on timeout (-1 = none).")]
        public int timeoutChoice = -1;
        [Tooltip("Portrait / name on the choice box. Empty = the player's cast profile.")]
        public SpeakerProfile choiceSpeaker;
        [Tooltip("Actor the camera focuses on while the choice is up. Empty = no change.")]
        public string choiceFocus = "";
        [Tooltip("After the steps when there are no choices. Empty = the event ends.")]
        public HistoryEventNode next;
    }
}
