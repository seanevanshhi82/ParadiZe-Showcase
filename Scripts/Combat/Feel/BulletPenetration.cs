using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-19, Sean) Penetration Power of a fired bullet. GunFeel arms it on every Malbers projectile.
    /// Defaults by Gun Feel preset: Pistol 1, Rifle 1.5, Shotgun slug 3 up close fading to 0 at range, Sniper 3 at all ranges
    /// (override per gun on GunFeel). Every collider the bullet hits takes some power away (its Durability, see Durability.cs). While power is left after a hit, the bullet carries on along the same line and
    /// damages the next character with the same Malbers damage x min(1, power left).
    /// The first hit is Malbers' own; this only adds what comes after it.
    /// </summary>
    [DisallowMultipleComponent]
    public class BulletPenetration : MonoBehaviour
    {
        const float MaxCarry = 80f;                 // how far a penetrating bullet keeps going (m)

        [Tooltip("Power when it left the muzzle.")] public float startPower;
        [Tooltip("Shotgun-style falloff: full power up to X m, 0 at Y m (0,0 = no falloff).")] public Vector2 falloff;

        MProjectile mp;
        Vector3 firedFrom;
        static readonly RaycastHit[] s_Hits = new RaycastHit[24];
        static readonly HashSet<Object> s_Done = new();

        /// <summary> Called by GunFeel right after the shot. </summary>
        public static void Arm(GameObject projectile, float power, Vector2 falloff)
        {
            if (projectile == null) return;
            var mp = projectile.GetComponent<MProjectile>();
            if (mp == null) return;
            var p = projectile.GetComponent<BulletPenetration>();
            if (p == null) { p = projectile.AddComponent<BulletPenetration>(); p.mp = mp; mp.OnRayCastHit.AddListener(p.OnHit); }
            p.startPower = power; p.falloff = falloff; p.firedFrom = projectile.transform.position;
        }

        /// <summary> Default power for a Gun Feel preset (shotgun falloff 6 m -> 25 m). </summary>
        public static float PresetPower(Feel.GunPreset preset, out Vector2 falloff)
        {
            falloff = Vector2.zero;
            switch (preset)
            {
                case Feel.GunPreset.Rifle: return 1.5f;
                case Feel.GunPreset.Shotgun: falloff = new Vector2(6f, 25f); return 3f;
                case Feel.GunPreset.Sniper: return 3f;
                case Feel.GunPreset.Heavy: return 0f;   // (2026-12-10) heavy rounds stop on the first hit and blast
                default: return 1f;
            }
        }

        /// <summary> Power at a distance from the muzzle (falloff applied). </summary>
        public float PowerAt(float distance)
        {
            if (falloff.y <= falloff.x || falloff.y <= 0f) return startPower;
            return startPower * (1f - Mathf.Clamp01((distance - falloff.x) / (falloff.y - falloff.x)));
        }

        static Object Key(Collider c, out IMDamage dmg)
        {
            dmg = c.GetComponentInParent<IMDamage>();
            return Durability.RootOf(c);   // one object = one durability charge, however many of its colliders are hit
        }

        void OnHit(RaycastHit first)
        {
            if (mp == null || startPower <= 0f) return;
            Vector3 dir = mp.Velocity.sqrMagnitude > 0.0001f ? mp.Velocity.normalized : transform.forward;
            float power = PowerAt(Vector3.Distance(firedFrom, first.point));
            s_Done.Clear();
            var key = Key(first.collider, out var firstDmg);
            if (key != null) s_Done.Add(key);
            power -= Durability.Of(first.collider);   // what it hit takes its Durability off
            if (power <= 0f) return;

            var owner = mp.UserGo != null ? mp.UserGo.transform : null;
            int n = Physics.RaycastNonAlloc(first.point + dir * 0.02f, dir, s_Hits, MaxCarry, mp.Layer, mp.TriggerInteraction);
            System.Array.Sort(s_Hits, 0, n, Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance)));
            for (int i = 0; i < n && power > 0f; i++)
            {
                var h = s_Hits[i];
                if (h.collider == null || h.collider == first.collider) continue;
                if (MalbersAnimations.SensorTriggers.IsSensor(h.collider)) continue;   // (Claude 2026-11-27) sensors never take damage
                if (owner != null && h.collider.transform.IsChildOf(owner)) continue;
                var k = Key(h.collider, out var dmg);
                if (k != null && !s_Done.Add(k)) continue;              // same object (another bone / collider): no second charge
                // falloff keeps working past the first hit (shotgun)
                power = Mathf.Min(power, PowerAt(Vector3.Distance(firedFrom, h.point)));
                if (power <= 0f) break;
                if (dmg != null)
                {
                    var stat = new StatModifier(mp.statModifier);
                    stat.Value *= Mathf.Min(1f, power);
                    dmg.ReceiveDamage(dir, h.point, mp.UserGo, stat, false, null, false, mp.element, false);
                }
                power -= Durability.Of(h.collider);
            }
        }
    }
}
