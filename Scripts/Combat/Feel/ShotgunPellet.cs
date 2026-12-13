// ParadiZe shotgun pellet (Claude 2026-11-18). One small fast projectile of a shotgun blast (Gun Feel fires 12-24 of them
// in a cone when the gun's Shotgun Ammo is Buckshot). Each pellet sweeps a thin sphere ahead every frame, damages the first
// Malbers MDamageable it touches (the infected's bone damageables pass it to the root, so Hit Feedback / blood / InfectedBehavior
// all react), loses damage with distance, and leaves a short trail. The prefab is Assets/-Scripts/-Combat/Feel/Resources/Pellet.prefab.
using System.Collections.Generic;
using MalbersAnimations;
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    [AddComponentMenu("ParadiZe/Combat/Shotgun Pellet")]
    public class ShotgunPellet : MonoBehaviour
    {
        [Tooltip("Radius of the sweep (m).")]
        [Min(0.005f)] public float radius = 0.03f;
        [Tooltip("Optional dust / spark spawned where a pellet hits something that isn't a character.")]
        public GameObject wallImpactPrefab;
        [Min(0.1f)] public float wallImpactLife = 1.2f;

        // set by Fire()
        Vector3 velocity; float travelled, range, fullDamageRange, damage; StatID stat; LayerMask mask; QueryTriggerInteraction triggers;
        GameObject shooter; Transform shooterRoot; bool flying; TrailRenderer trail;
        readonly HashSet<MDamageable> hitOnce = new HashSet<MDamageable>();

        /// <summary> Pellets that have hit a character since start (for tests / debug). </summary>
        public static int CharacterHits { get; private set; }
        static readonly Stack<ShotgunPellet> pool = new Stack<ShotgunPellet>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { pool.Clear(); CharacterHits = 0; }

        /// <summary> Fire one pellet (pooled per prefab name). </summary>
        public static ShotgunPellet Fire(ShotgunPellet prefab, Vector3 from, Vector3 dir, float speed, float range, float fullDamageRange,
            float damage, StatID stat, LayerMask mask, QueryTriggerInteraction triggers, GameObject shooter)
        {
            ShotgunPellet p = null;
            while (pool.Count > 0 && p == null) p = pool.Pop();
            if (p == null) { p = Instantiate(prefab); p.name = prefab.name; }
            p.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
            p.gameObject.SetActive(true);
            p.velocity = dir.normalized * speed; p.travelled = 0f; p.range = range; p.fullDamageRange = fullDamageRange;
            p.damage = damage; p.stat = stat; p.mask = mask; p.triggers = triggers;
            p.shooter = shooter; p.shooterRoot = shooter != null ? ParadiZe.CharacterRoot.Of(shooter.transform) : null; p.hitOnce.Clear();
            if (p.trail == null) p.trail = p.GetComponentInChildren<TrailRenderer>();
            if (p.trail != null) { p.trail.Clear(); p.trail.emitting = true; p.trail.AddPosition(from); }
            p.flying = true;
            return p;
        }

        void Update()
        {
            if (!flying) return;
            float step = velocity.magnitude * Time.deltaTime;
            if (step <= 0f) return;
            Vector3 dir = velocity.normalized;
            var hits = Physics.SphereCastAll(transform.position, radius, dir, step, mask, triggers);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (MalbersAnimations.SensorTriggers.IsSensor(h.collider)) continue;   // (Claude 2026-11-27) sensors never take damage
                if (shooterRoot != null && ParadiZe.CharacterRoot.Of(h.collider.transform) == shooterRoot) continue;   // never the shooter
                var d = h.collider.GetComponentInParent<MDamageable>();
                Vector3 point = h.point == Vector3.zero ? transform.position : h.point;
                if (d != null)
                {
                    var root = d.Root != null ? d.Root : d;
                    if (hitOnce.Add(root) && d.enabled)
                    {
                        CharacterHits++;
                        float dist = travelled + h.distance;
                        float k = dist <= fullDamageRange ? 1f : Mathf.Clamp01(1f - (dist - fullDamageRange) / Mathf.Max(0.01f, range - fullDamageRange));
                        float amount = damage * Mathf.Lerp(0.25f, 1f, k);
                        if (stat != null && amount > 0f)
                            d.ReceiveDamage(dir, point, shooter, new StatModifier { ID = stat, modify = StatOption.SubstractValue, Value = amount }, false, null, false, null, false);
                    }
                }
                else if (wallImpactPrefab != null) CombatFeel.Spawn(wallImpactPrefab, point, Quaternion.LookRotation(h.normal.sqrMagnitude > 0f ? h.normal : -dir), wallImpactLife);
                transform.position = point;
                Stop();
                return;
            }
            transform.position += dir * step;
            travelled += step;
            if (travelled >= range) Stop();
        }

        void Stop()
        {
            flying = false;
            if (trail != null) trail.emitting = false;
            Invoke(nameof(Recycle), trail != null ? trail.time : 0f);   // let the streak fade
        }

        void Recycle() { gameObject.SetActive(false); pool.Push(this); }
    }
}

