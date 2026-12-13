// Animal health (Claude 2026-11-29, Sean: port the ZTopia CharacterHealth for the animals pack).
// The salvaged ZTopia CharacterHealth (survivors + animals: afflictions, loot, arrows, stamina, skills) depended on ZTopia's whole
// survivor framework, so this is a lean ParadiZe rebuild that keeps the same field names (the animal prefabs' saved values load)
// and does what the animals need:
//  - Total health plus head / torso / legs pools (zone from where it was hit). Total or head at 0 = dead.
//  - Hit by Malbers weapons (IMDamage, like MDamageable), by infected ("ApplyDamage" message / InfectedBehavior.AttackLanded),
//    and by other animals (IDamageReceiver.TakeDamage).
//  - Regenerates Regen Per Second after Regen Delay, up to Regen Cap of max.
//  - Infected bites: Bitten Turn Chance to be infected; it dies Turn Time later (turning into an infected animal is not in ParadiZe
//    yet, OnTurned fires so it can be added later).
//  - Essential = can't die (stays at 1). Start Dead = spawns as a body.
// Not ported (no ParadiZe system yet): loot drops, meat / feeders, stamina, stuck arrows, afflictions / remedies.
using System;
using MalbersAnimations;
using MalbersAnimations.Reactions;
using UnityEngine;

namespace ParadiZe.Animals
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Animals/Character Health")]
    public class CharacterHealth : MonoBehaviour, IDamageReceiver, IMDamage
    {
        [Header("Health")]
        public float totalMax = 100f;
        public float headMax = 25f, torsoMax = 50f, legsMax = 25f;
        [Tooltip("Hits at or below this are shrugged off (a thick hide).")]
        public float impactResistance = 0f;
        [Tooltip("Hits this big play the Hit reaction (below = no flinch).")]
        public float mediumAt = 15f;
        public float heavyAt = 30f;
        public float knockdownAt = 9999f;
        [Tooltip("Can't die (stays at 1 health).")]
        public bool Essential;
        [Tooltip("Spawns already dead (a body).")]
        public bool StartDead;

        [Header("Infection")]
        [Range(0f, 1f)] public float bittenTurnChance = 0.8f;
        [Tooltip("Seconds from an infecting bite to death (random in range).")]
        public Vector2 turnTime = new Vector2(60f, 240f);
        [SerializeField] bool bitten, willTurn;
        [SerializeField] float turnTimeLeft;

        [Header("Regen")]
        public float regenPerSecond = 0f;
        public float regenDelay = 8f;
        [Range(0f, 1f)] public float regenCap = 0.6f;

        [Header("Body (kept from ZTopia, not used yet)")]
        public float meat = 0f;
        public int maxFeeders = 3;

        [Header("Live (read only)")]
        [SerializeField] float total = -1f, head = -1f, torso = -1f, legs = -1f;

        public event Action<float, HitInfo> OnDamaged;
        public event Action OnDied;
        public event Action OnTurned;

        public bool IsDead { get; private set; }
        public bool IsBitten => bitten;
        public float Total => total;
        public float Fraction => totalMax > 0f ? total / totalMax : 0f;
        float lastHit = -999f;

        void Awake()
        {
            if (total < 0f) { total = totalMax; head = headMax; torso = torsoMax; legs = legsMax; }
        }

        void Start() { if (StartDead) Die(); }

        void OnEnable() => InfectedBehavior.AttackLanded += OnInfectedHit;
        void OnDisable() => InfectedBehavior.AttackLanded -= OnInfectedHit;

        void Update()
        {
            if (IsDead) return;
            if (willTurn)
            {
                turnTimeLeft -= Time.deltaTime;
                if (turnTimeLeft <= 0f) { OnTurned?.Invoke(); Die(); return; }
            }
            if (regenPerSecond > 0f && Time.time - lastHit >= regenDelay && total < totalMax * regenCap)
                total = Mathf.Min(totalMax * regenCap, total + regenPerSecond * Time.deltaTime);
        }

        // ------------------------------------------------------------------ damage in

        public void TakeDamage(float amount, Vector3 point, Transform attacker, float force)
        {
            if (IsDead || amount <= impactResistance) return;
            lastHit = Time.time;
            // zone from hit height inside the body bounds: top quarter head, bottom quarter legs
            float h01 = 0.5f;
            var r = GetComponentInChildren<Renderer>();
            if (r != null) { var b = r.bounds; h01 = Mathf.InverseLerp(b.min.y, b.max.y, point.y); }
            if (h01 > 0.75f) head -= amount; else if (h01 < 0.25f) legs -= amount; else torso -= amount;
            total -= amount;
            if (Essential) { total = Mathf.Max(1f, total); head = Mathf.Max(1f, head); }
            // small hits don't make it flinch / flee (the brain listens to OnDamaged)
            if (amount >= mediumAt || total <= 0f || attacker != null) OnDamaged?.Invoke(amount, new HitInfo(attacker, point, amount));
            if (total <= 0f || head <= 0f) Die();
        }

        /// <summary> InfectedBehavior hits send this (no attacker known here; AttackLanded below adds the bite). </summary>
        public void ApplyDamage(float amount) => TakeDamage(amount, transform.position + Vector3.up * 0.5f, null, 1f);

        void OnInfectedHit(GameObject victim, float dmg, InfectedBehavior by)
        {
            if (IsDead || victim == null || (victim != gameObject && !victim.transform.IsChildOf(transform))) return;
            if (!bitten)
            {
                bitten = true;
                if (!Essential && UnityEngine.Random.value < bittenTurnChance) { willTurn = true; turnTimeLeft = UnityEngine.Random.Range(turnTime.x, turnTime.y); }
            }
            if (by != null) OnDamaged?.Invoke(0f, new HitInfo(by.transform, transform.position, 0f));   // tell the brain who did it
        }

        public void Die()
        {
            if (IsDead) return;
            IsDead = true; total = 0f;
            OnDied?.Invoke();
        }

        // ------------------------------------------------------------------ Malbers weapons (IMDamage)

        public Vector3 HitDirection { get; set; }
        public Vector3 HitPosition { get; private set; }
        public Transform Transform => transform;
        public GameObject Damager { get; set; }
        public GameObject Damagee => gameObject;
        public Collider HitCollider { get; set; }
        public ForceMode LastForceMode { get; set; }
        public SurfaceID Surface => null;

        public void ReceiveDamage(Vector3 Direction, Vector3 Position, GameObject Damager, StatModifier stat, bool IsCritical,
                                  Reaction2 custom, bool ignoreDamageeM, StatElement element, bool missed)
        {
            if (missed) return;
            HitDirection = Direction; HitPosition = Position; this.Damager = Damager;
            float amount = stat.Value * (IsCritical ? 1.5f : 1f);
            TakeDamage(amount, Position, Damager != null ? Damager.transform.root : null, 1f);
        }

        public void ReceiveDamage(StatID stat, float amount) => TakeDamage(amount, transform.position + Vector3.up * 0.5f, null, 1f);
        public void Profile_Set(string name) { }
        public void Profile_Restore() { }
    }
}

