// Speaker profile (2026-11-03 Sarge, Sean approved): how one character's event lines look. Used by HistoryEventRunner lines
// (EventStep.speaker, or the runner's cast entry profile). Assets: Assets/-Data/Events/Speakers. Every field is optional:
// empty name = the cast display name, no portrait = the box without a picture, no font = the default GUI font.
//   Bubble Style picks the look of the bubble / box (Normal, Shout, Whisper, Thought, Radio) plus the two colours.
//   Talk Frequency (0-1) = chance an AmbientBubble line is said at all (chatter); Discussion / Full Conversation lines always show.
using TMPro;
using UnityEngine;

namespace ItsNotSoBad
{
    public enum BubbleStyle { Normal = 0, Shout = 1, Whisper = 2, Thought = 3, Radio = 4 }

    [CreateAssetMenu(menuName = "Ztopia/Speaker Profile", fileName = "New Speaker")]
    public class SpeakerProfile : ScriptableObject
    {
        [Tooltip("Name on lines and the conversation box. Empty = the cast display name.")]
        public string speakerName = "";
        [Tooltip("Full Conversation box picture. Empty = no portrait.")]
        public Sprite portrait;
        [Tooltip("TextMeshPro font asset (its source font is used by the test UI). Empty = default font.")]
        public TMP_FontAsset font;
        public BubbleStyle bubbleStyle = BubbleStyle.Normal;
        public Color boxColor = new Color(0.08f, 0.08f, 0.08f, 0.85f);
        public Color textColor = Color.white;
        [Tooltip("Chance (0-1) an AmbientBubble line is spoken. Discussion / Full Conversation lines always play.")]
        [Range(0f, 1f)] public float talkFrequency = 0.7f;
        [Tooltip("Bubble height above the character's root (metres).")]
        [Min(0f)] public float bubbleHeight = 2.1f;

        /// <summary> Name to show: Speaker Name, else the fallback (null-safe). </summary>
        public static string NameOf(SpeakerProfile p, string fallback) => p != null && !string.IsNullOrEmpty(p.speakerName) ? p.speakerName : fallback ?? "";
    }
}
