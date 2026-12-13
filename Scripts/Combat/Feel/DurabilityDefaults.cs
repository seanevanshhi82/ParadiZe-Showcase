using System.Collections.Generic;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary> (Claude 2026-11-19) Default durability values, see <see cref="Durability"/>. Asset: Resources/Durability Defaults. </summary>
    [CreateAssetMenu(menuName = "ParadiZe/Combat/Durability Defaults")]
    public class DurabilityDefaults : ScriptableObject
    {
        [System.Serializable] public struct TagValue { public string tag; [Min(0f)] public float durability; }

        [Tooltip("Any tag not in the list below (Untagged included).")]
        [Min(0f)] public float defaultDurability = 1f;
        [Tooltip("Per tag (the ROOT object's tag counts). A Durability component on the object wins over this.")]
        public List<TagValue> tags = new();

        static DurabilityDefaults s_Inst;
        Dictionary<string, float> map;

        public static DurabilityDefaults Instance
        {
            get
            {
                if (s_Inst == null) s_Inst = Resources.Load<DurabilityDefaults>("Durability Defaults");
                if (s_Inst == null) { s_Inst = CreateInstance<DurabilityDefaults>(); s_Inst.hideFlags = HideFlags.HideAndDontSave; }
                return s_Inst;
            }
        }

        void OnValidate() => map = null;

        public float ForTag(string tag)
        {
            if (map == null) { map = new Dictionary<string, float>(); foreach (var t in tags) if (!string.IsNullOrEmpty(t.tag)) map[t.tag] = t.durability; }
            return tag != null && map.TryGetValue(tag, out float v) ? v : defaultDurability;
        }
    }
}
