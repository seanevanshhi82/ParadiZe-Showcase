using System.Collections.Generic;
using MalbersAnimations;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-19, Sean) Durability of anything with a collider: a bullet that hits it loses this much Penetration Power
    /// (power 1 into durability 1 = bullet stops). Put this on an object (or a parent) to set its value; every other collider
    /// uses Durability Defaults (Resources/Durability Defaults.asset): the value for the root object's TAG, else Default (1).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Durability")]
    public class Durability : MonoBehaviour
    {
        [Min(0f)] public float durability = 1f;

        /// <summary> Durability of what a collider belongs to. </summary>
        public static float Of(Collider c)
        {
            if (c == null) return 0f;
            var d = c.GetComponentInParent<Durability>();
            if (d != null) return d.durability;
            var root = RootOf(c);
            string tag = root is Component rc ? rc.gameObject.tag : c.gameObject.tag;
            return DurabilityDefaults.Instance.ForTag(tag);   // the ROOT object's tag, not the bone / sub-collider's
        }

        /// <summary> The object a collider belongs to: its Durability component, else the Malbers damageable root (character),
        /// else the top-most parent that still has a collider. Each bullet charges an object's durability once. </summary>
        public static Object RootOf(Collider c)
        {
            if (c == null) return null;
            var d = c.GetComponentInParent<Durability>();
            if (d != null) return d;
            var md = c.GetComponentInParent<MDamageable>();
            if (md != null) return md.Root != null ? md.Root : md;
            Transform top = c.transform;
            for (var t = c.transform.parent; t != null; t = t.parent) if (t.GetComponent<Collider>() != null) top = t;
            return top;
        }
    }
}
