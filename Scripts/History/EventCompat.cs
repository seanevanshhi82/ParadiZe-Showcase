// 2026-12-10 Claude: bridges the restored ZTopia farm event (HistoryEventRunner / HistoryEventNode) to ParadiZe.
// ZTopia had SurvivorMovement, CharacterStats, CharacterParts, HistoryManager and Relationships; ParadiZe characters are Malbers MAnimals.
// These are small stand-ins with only what the runner calls, so the event data and runner stay as they were.
//   SurvivorMovement: added at runtime to a cast member's MAnimal; scripted walks pause its AI control while they run.
//   CharacterStats:   event meters (four temperament scales, prototype scales, stress). Added at runtime when a meter / stress step needs it.
//   HistoryManager:   keeps flags and logs the event record (optional - put one in the scene to see flags in the Inspector).
using System;
using System.Collections.Generic;
using MalbersAnimations.Controller;
using ParadiZe.CameraSystem;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ItsNotSoBad
{
    [DisallowMultipleComponent]
    public class SurvivorMovement : MonoBehaviour
    {
        public MAnimal animal;
        /// <summary> Scripted facing while moving (null = face the way it walks). </summary>
        public Vector3? FacingGoal;

        private Vector3 scriptedDir; private bool scripted;
        private readonly List<Behaviour> pausedAI = new List<Behaviour>();
        private static readonly HashSet<object> lockers = new HashSet<object>();

        /// <summary> The movement bridge for a character (adds it to its MAnimal), or null for props (bird, truck). </summary>
        public static SurvivorMovement For(GameObject g)
        {
            if (g == null) return null;
            var a = g.GetComponentInParent<MAnimal>(); if (a == null) a = g.GetComponentInChildren<MAnimal>();
            if (a == null) return null;
            var m = a.GetComponent<SurvivorMovement>(); if (m == null) { m = a.gameObject.AddComponent<SurvivorMovement>(); m.animal = a; }
            return m;
        }

        /// <summary> Whoever is being played now. </summary>
        public static SurvivorMovement Player { get { var p = PlayerFocus.Player(); return p != null ? For(p) : null; } }

        /// <summary> True while this is the character the person controls. </summary>
        public bool HasControl { get { var p = PlayerFocus.Player(); return p != null && animal != null && p == animal.gameObject; } }

        /// <summary> Where the person is pushing the stick (world space, flat). </summary>
        public Vector3 MoveIntent
        {
            get { if (animal == null) return Vector3.zero; var v = animal.transform.TransformDirection(animal.MovementAxisRaw); v.y = 0f; return v; }
        }

        /// <summary> Gamepads to read event choices from. </summary>
        public IEnumerable<Gamepad> Pads => Gamepad.all;

        /// <summary> Freeze / unfreeze the played character (several owners may hold it). </summary>
        public static void LockMovement(object owner, bool on)
        {
            if (on) lockers.Add(owner); else lockers.Remove(owner);
            var p = Player; if (p != null && p.animal != null) p.animal.LockMovement = lockers.Count > 0;
        }

        /// <summary> Scripted move: world direction, 0..1 amount (above 0.9 runs). Zero stops and gives control back to its AI. </summary>
        public void SetMove(Vector3 dir, float amount, bool unused)
        {
            if (animal == null) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f || amount <= 0f)
            {
                if (scripted) { animal.MoveFromDirection(Vector3.zero); animal.Sprint = false; }
                else if (HasControl) animal.MoveFromDirection(Vector3.zero);   // blocks the stick this frame (event restrictions)
                scripted = false; ResumeAI();
                return;
            }
            if (!HasControl) PauseAI();
            scripted = true; scriptedDir = dir.normalized;
            animal.Sprint = amount > 0.9f;
            animal.MoveFromDirection(scriptedDir);
        }

        public void FaceDirection(Vector3 d)
        {
            d.y = 0f; if (d.sqrMagnitude < 0.0001f) return;
            var r = Quaternion.LookRotation(d.normalized);
            var rb = GetComponent<Rigidbody>(); if (rb != null) rb.rotation = r;
            transform.rotation = r;
        }

        private void PauseAI()
        {
            if (pausedAI.Count > 0) return;
            foreach (var b in GetComponentsInChildren<Behaviour>())
                if (b != null && b.enabled && b != this && b.GetType().Name.Contains("AIControl")) { b.enabled = false; pausedAI.Add(b); }
        }

        private void ResumeAI() { foreach (var b in pausedAI) if (b != null) b.enabled = true; pausedAI.Clear(); }

        private void OnDisable() { ResumeAI(); }
    }

    public enum Compare { AtLeast, AtMost, Above, Below, Equal, NotEqual }

    public enum Temperament { BoldCautious = 0, SelflessSelfish = 1, MercifulRuthless = 2, TrustingSuspicious = 3 }

    /// <summary> Event meters for one character (ZTopia's CharacterStats, cut to what the event uses). </summary>
    public class CharacterStats : MonoBehaviour
    {
        [Serializable] public class ScalePoints { public string name; public float points; public ScalePoints(string n, float p) { name = n; points = p; } }

        [Header("Temperament (-1..+1)")]
        [Range(-1f, 1f)] public float boldCautious, selflessSelfish, mercifulRuthless, trustingSuspicious;
        [Header("Prototype scales (points)")]
        public List<ScalePoints> prototypeScales = new List<ScalePoints>();
        [Header("Stress")]
        [Range(0f, 100f)] public float stress = 0f;
        [Min(0f)] public float stressResistance = 1f;
        [Min(0f)] public float stressRecovery = 1f;
        [Tooltip("Stress points lost per second when not held.")] [Min(0f)] public float recoveryPerSecond = 0.5f;
        [NonSerialized] public bool holdStressRecovery;

        public void AddStress(float by) { stress = Mathf.Clamp(stress + by, 0f, 100f); }

        private void Update()
        {
            if (!holdStressRecovery && stress > 0f) stress = Mathf.Max(0f, stress - recoveryPerSecond * stressRecovery * Time.deltaTime);
        }

        public float Get(Temperament t)
        {
            switch (t) { case Temperament.SelflessSelfish: return selflessSelfish; case Temperament.MercifulRuthless: return mercifulRuthless; case Temperament.TrustingSuspicious: return trustingSuspicious; default: return boldCautious; }
        }

        public void Set(Temperament t, float v)
        {
            v = Mathf.Clamp(v, -1f, 1f);
            switch (t) { case Temperament.SelflessSelfish: selflessSelfish = v; break; case Temperament.MercifulRuthless: mercifulRuthless = v; break; case Temperament.TrustingSuspicious: trustingSuspicious = v; break; default: boldCautious = v; break; }
        }

        public void Nudge(Temperament t, float by) => Set(t, Get(t) + by);

        public void NudgeScale(string word, float points)
        {
            if (string.IsNullOrEmpty(word)) return;
            string w = word.Trim();
            foreach (var e in prototypeScales) if (e != null && string.Equals(e.name, w, StringComparison.OrdinalIgnoreCase)) { e.points += points; return; }
            prototypeScales.Add(new ScalePoints(w, points));
        }

        public static bool TryParseLean(string word, out Temperament t, out float sign)
        {
            t = Temperament.BoldCautious; sign = 0f;
            switch ((word ?? "").Replace(" ", "").ToLowerInvariant())
            {
                case "bold": sign = -1f; return true;
                case "cautious": sign = 1f; return true;
                case "selfless": t = Temperament.SelflessSelfish; sign = -1f; return true;
                case "selfish": t = Temperament.SelflessSelfish; sign = 1f; return true;
                case "merciful": t = Temperament.MercifulRuthless; sign = -1f; return true;
                case "ruthless": t = Temperament.MercifulRuthless; sign = 1f; return true;
                case "trusting": t = Temperament.TrustingSuspicious; sign = -1f; return true;
                case "suspicious": t = Temperament.TrustingSuspicious; sign = 1f; return true;
            }
            return false;
        }
    }

    public static class CharacterParts
    {
        /// <summary> T on the character (its MAnimal root or anywhere under it). CharacterStats is added to the root when missing. </summary>
        public static T Get<T>(GameObject g) where T : Component
        {
            if (g == null) return null;
            var c = g.GetComponentInParent<T>(); if (c != null) return c;
            c = g.GetComponentInChildren<T>(); if (c != null) return c;
            if (typeof(T) == typeof(CharacterStats))
            {
                var a = g.GetComponentInParent<MAnimal>(); if (a == null) a = g.GetComponentInChildren<MAnimal>();
                return (a != null ? a.gameObject : g).AddComponent<T>();
            }
            return null;
        }
    }

    public static class Relationships
    {
        public static string IdOf(Transform t) => t != null ? t.name : "";
    }

    /// <summary> Stand-in for ZTopia's history: keeps flags and the last event records (no save yet). </summary>
    public class HistoryManager : MonoBehaviour
    {
        public List<string> flags = new List<string>();
        [TextArea] public List<string> records = new List<string>();

        public void SetFlag(string flag) { if (!string.IsNullOrEmpty(flag) && !flags.Contains(flag)) flags.Add(flag); }
        public bool HasFlag(string flag) => flags.Contains(flag);

        public void Record(string id, string name, string summary, List<string> witnesses, List<string> involved, Vector3 where, string place, int weight)
        {
            string r = name + " (" + id + ") at " + place + ": " + summary;
            records.Add(r);
            Debug.Log("[History] " + r);
        }
    }
}
