// ParadiZe animals support (Claude 2026-11-29, Sean: port the ZTopia animal scripts from Salvage\ZTopia_Salvage_2026-11-24.zip).
// The salvaged AnimalBrain / PigFeeder / DogCompanion leaned on ZTopia-only systems (IDamageReceiver, Noise, squads).
// This file gives them small ParadiZe stand-ins:
//  - IDamageReceiver / HitInfo / DamageReceivers: who can be hurt and how. Animals = CharacterHealth. People = InfectedBehavior
//    or Malbers characters (Fran, survivors), reached through a PersonDamageAdapter that sends "ApplyDamage" like the infected do
//    (InfectedDamageReceiver passes it to the Malbers Health stat).
//  - Noise: a tiny event bus. Gunshots (GunFeel.AnyFired) emit Gunshot noises, animals emit their own calls. Lying animals wake on it.
using System;
using MalbersAnimations;
using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.Animals
{
    public struct HitInfo
    {
        public Transform Attacker;
        public Vector3 Point;
        public float Amount;
        public HitInfo(Transform attacker, Vector3 point, float amount) { Attacker = attacker; Point = point; Amount = amount; }
    }

    /// <summary> Something animals can hurt / be hurt by. Implemented by Components (CharacterHealth, PersonDamageAdapter). </summary>
    public interface IDamageReceiver
    {
        bool IsDead { get; }
        Transform transform { get; }
        T GetComponent<T>();
        event Action<float, HitInfo> OnDamaged;
        event Action OnDied;
        void TakeDamage(float amount, Vector3 point, Transform attacker, float force);
    }

    public static class DamageReceivers
    {
        public static IDamageReceiver Of(Component c) => c == null ? null : Of(c.transform);

        /// <summary> The receiver for this object: an animal's CharacterHealth, else an infected / Malbers character (adapter added on demand). </summary>
        public static IDamageReceiver Of(Transform t)
        {
            if (t == null) return null;
            var h = t.GetComponentInParent<CharacterHealth>();
            if (h != null) return h;
            GameObject root = null;
            var inf = t.GetComponentInParent<InfectedBehavior>();
            if (inf != null) root = inf.gameObject;
            else { var a = t.GetComponentInParent<MAnimal>(); if (a != null) root = a.gameObject; }
            if (root == null) return null;
            var ad = root.GetComponent<PersonDamageAdapter>();
            return ad != null ? ad : root.AddComponent<PersonDamageAdapter>();
        }
    }

    /// <summary> Lets animals bite people: InfectedBehavior / Malbers characters (ApplyDamage message, like infected hits). Added at runtime. </summary>
    [AddComponentMenu("")]
    public class PersonDamageAdapter : MonoBehaviour, IDamageReceiver
    {
        InfectedBehavior inf; Stats stats; Stat hp;
        public event Action<float, HitInfo> OnDamaged;
        public event Action OnDied;
        bool dead;

        void Awake()
        {
            inf = GetComponent<InfectedBehavior>();
            stats = GetComponent<Stats>();
            if (stats != null) foreach (var s in stats.stats) if (s != null && s.ID != null && s.ID.name == "Health") { hp = s; break; }
        }

        public bool IsDead
        {
            get
            {
                bool d = inf != null ? inf.IsDead : hp != null && hp.Value <= 0f;
                if (d && !dead) { dead = true; OnDied?.Invoke(); }
                return d;
            }
        }

        public void TakeDamage(float amount, Vector3 point, Transform attacker, float force)
        {
            if (IsDead) return;
            SendMessage("ApplyDamage", amount, SendMessageOptions.DontRequireReceiver);
            OnDamaged?.Invoke(amount, new HitInfo(attacker, point, amount));
        }
    }

    public enum NoiseKind { Ambient, Footstep, Voice, Animal, Whistle, Impact, Gunshot, Explosion, Firecracker, Fireworks }

    public struct NoiseEvent
    {
        public Vector3 Position; public NoiseKind Kind; public float Radius; public GameObject Source;
    }

    public static class Noise
    {
        public static event Action<NoiseEvent> Heard;

        /// <summary> How alarming a kind is, 0-60 (max at the source). </summary>
        public static (float min, float max) AlertFor(NoiseKind k)
        {
            switch (k)
            {
                case NoiseKind.Explosion: return (30f, 60f);
                case NoiseKind.Gunshot: return (20f, 50f);
                case NoiseKind.Firecracker: case NoiseKind.Fireworks: return (15f, 40f);
                case NoiseKind.Impact: return (5f, 20f);
                case NoiseKind.Voice: case NoiseKind.Whistle: return (2f, 10f);
                case NoiseKind.Animal: return (2f, 8f);
                case NoiseKind.Footstep: return (0.5f, 3f);
                default: return (0f, 1f);
            }
        }

        public static void Emit(Vector3 pos, NoiseKind kind, float radius, GameObject source)
        {
            HookGuns();
            Heard?.Invoke(new NoiseEvent { Position = pos, Kind = kind, Radius = radius, Source = source });
        }

        static bool hooked;
        /// <summary> Gunshots from the ParadiZe guns become Gunshot noises (60 m). Called by Emit and by each AnimalBrain. </summary>
        public static void HookGuns()
        {
            if (hooked) return;
            hooked = true;
            ParadiZe.Combat.Feel.GunFeel.AnyFired += (g, p) => Emit(p, NoiseKind.Gunshot, 60f, g != null ? g.gameObject : null);
        }
    }
}

