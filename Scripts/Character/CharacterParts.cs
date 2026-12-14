// CharacterParts (ported from ZTopia 2026-12-13 Claude, Sean: "Port over the Trait Definitions, Fears, Wounds / Afflictions /
// Remedies and Character Stats"). Replaces the small stand-in that lived in EventCompat.cs.
// One lookup for the character components (CharacterStats, FearSensor, Wounds, Afflictions) from any part of a character:
// the root, a bone, a weapon in hand. In ParadiZe a character root is its Malbers MAnimal (survivors, Fran, animals with a
// controller), an InfectedBehavior, or a ParadiZe animal (AnimalBrain / DogCompanion / CharacterHealth).
// ZTopia's optional "Character" child is still honoured if a prefab has one; new components go on the root.
//   Get<T>(c)    : this object, then each parent (and a "Character" child at each level), then anything under the root.
//                  Asking for CharacterStats on a character (MAnimal root) that has none adds it (the old stand-in did this
//                  for the farm event, which reads the cast's stress / temperament through it).
//   Root(c)      : the character root (see above), else the nearest Rigidbody, else the object itself.
//   Home(c)      : where a missing component is added (the "Character" child if there is one, else the root).
//   GetOrAdd<T>  : Get, or add it on Home.
using System;
using System.Collections.Generic;
using MalbersAnimations.Controller;
using ParadiZe.Animals;
using UnityEngine;

namespace ItsNotSoBad
{
    public static class CharacterParts
    {
        /// <summary> Name of the optional child that holds the character components (ZTopia survivors). </summary>
        public const string ChildName = "Character";

        private static readonly Dictionary<(Component, Type), Component> cache = new Dictionary<(Component, Type), Component>();
        private static readonly Dictionary<(Component, Type), float> misses = new Dictionary<(Component, Type), float>();
        private const float MissSeconds = 1f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetCache() { cache.Clear(); misses.Clear(); }
        public static void ClearCache() { cache.Clear(); misses.Clear(); }

        // ------------------------------------------------------------------ roots
        private static bool IsCharacterRoot(Transform t) =>
            t.GetComponent<MAnimal>() != null || t.GetComponent<InfectedBehavior>() != null || t.GetComponent<AnimalBrain>() != null
            || t.GetComponent<DogCompanion>() != null || t.GetComponent<CharacterHealth>() != null;

        /// <summary> The character root (see header). Null for null. </summary>
        public static Transform Root(Component part)
        {
            if (part == null) return null;
            for (var t = part.transform; t != null; t = t.parent) if (IsCharacterRoot(t)) return t;
            var rb = part.GetComponentInParent<Rigidbody>(true); if (rb != null) return rb.transform;
            return RootOf(part);
        }
        public static Transform Root(GameObject part) => part != null ? Root(part.transform) : null;

        /// <summary> Root of a component that may sit on the "Character" child: its parent, else its own transform. </summary>
        public static Transform RootOf(Component c)
        {
            if (c == null) return null;
            var t = c.transform;
            return t.parent != null && t.name == ChildName ? t.parent : t;
        }
        public static GameObject RootObject(Component c) { var r = RootOf(c); return r != null ? r.gameObject : null; }
        public static T OnRoot<T>(Component c) where T : Component { var r = Root(c); return r != null ? r.GetComponent<T>() : null; }
        /// <summary> The character's name (the root's). </summary>
        public static string NameOf(Component c) { var r = Root(c); return r != null ? r.name : ""; }

        public static bool IsSameCharacter(Transform t, Component of)
        {
            if (t == null || of == null) return false;
            var r = Root(of); return r != null && (t == r || t.IsChildOf(r));
        }

        /// <summary> True for a person-like character (an MAnimal that is not an infected). </summary>
        public static bool IsSurvivor(Component part)
        {
            var r = Root(part); return r != null && r.GetComponent<MAnimal>() != null && r.GetComponent<InfectedBehavior>() == null;
        }

        // ------------------------------------------------------------------ the optional "Character" child
        public static Transform ChildOf(Transform root) => root != null ? root.Find(ChildName) : null;
        public static Transform Child(Component part) => ChildOf(Root(part));
        public static GameObject HostFor(Transform root) { if (root == null) return null; var ch = ChildOf(root); return ch != null ? ch.gameObject : root.gameObject; }
        /// <summary> Where a new character component goes: the "Character" child if the root has one, else the root. </summary>
        public static GameObject Home(Component part) => HostFor(Root(part));

        // ------------------------------------------------------------------ lookups
        public static T Get<T>(GameObject g) where T : Component => g != null ? Get<T>(g.transform) : null;

        /// <summary> The character component T for this part (see header). Null if none. </summary>
        public static T Get<T>(Component c) where T : Component
        {
            if (c == null) return null;
            var key = (c, typeof(T));
            if (cache.TryGetValue(key, out var hit))
            {
                if (hit != null && IsSameCharacter(hit.transform, c)) return (T)hit;
                cache.Remove(key);
            }
            bool playing = Application.isPlaying;
            T found = null;
            if (!(playing && misses.TryGetValue(key, out float until) && Time.realtimeSinceStartup < until))
            {
                found = Find<T>(c.transform);
                if (found == null)
                {
                    var root = Root(c);
                    if (root != null) foreach (var x in root.GetComponentsInChildren<T>(true)) if (x != null && Root(x) == root) { found = x; break; }
                }
            }
            // the old EventCompat stand-in added CharacterStats on demand; keep that for real characters (not props / scenery)
            if (found == null && typeof(T) == typeof(CharacterStats))
            {
                var root = Root(c);
                if (root != null && root.GetComponent<MAnimal>() != null) { found = Home(c).AddComponent<T>(); }
            }
            if (found != null) { if (cache.Count > 4096) cache.Clear(); cache[key] = found; misses.Remove(key); }
            else if (playing) { if (misses.Count > 4096) misses.Clear(); misses[key] = Time.realtimeSinceStartup + MissSeconds; }
            return found;
        }

        public static T GetOrChildren<T>(Component c) where T : Component
        {
            var x = Get<T>(c); if (x != null || c == null) return x;
            var r = Root(c); return r != null ? r.GetComponentInChildren<T>(true) : null;
        }

        public static List<T> All<T>(Component part) where T : Component
        {
            var list = new List<T>(); var root = Root(part); if (root == null) return list;
            foreach (var x in root.GetComponentsInChildren<T>(true)) if (x != null && Root(x) == root) list.Add(x);
            return list;
        }

        /// <summary> Cache a component just added. </summary>
        public static void Remember(Component c) { if (c != null) { cache[(c, c.GetType())] = c; misses.Clear(); } }

        public static T GetOrAdd<T>(Component part) where T : Component
        {
            if (part == null) return null;
            var c = Get<T>(part); if (c != null) return c;
            var home = Home(part); if (home == null) return null;
            c = home.AddComponent<T>(); Remember(c); return c;
        }

        private static T Find<T>(Transform t) where T : Component
        {
            for (; t != null; t = t.parent)
            {
                var x = t.GetComponent<T>(); if (x != null) return x;
                if (t.name == ChildName) continue;
                var ch = t.Find(ChildName);
                if (ch != null) { x = ch.GetComponent<T>(); if (x != null) return x; }
            }
            return null;
        }
    }
}
