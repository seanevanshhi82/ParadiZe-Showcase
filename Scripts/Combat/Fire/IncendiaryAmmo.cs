using Ignis;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-12-01, Sean: flaming arrows / incendiary rounds.) Put on a bow, crossbow or gun (next to its MShootable).
    /// While 'incendiary' is on, every projectile it fires carries flames and sets what it hits on fire:
    ///  - infected (Ignis FlammableObject) catch fire and burn / spread as usual,
    ///  - survivors (Fire Damage, no FlammableObject) burn for 'burnSeconds' with flames,
    ///  - flammable props (crates etc.) near the impact ignite.
    /// Fire damage itself comes from Fire Damage, so the target needs that (Character Setup adds it).
    /// Toggle at runtime with SetIncendiary / ToggleIncendiary (e.g. from an input or ammo pickup).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Incendiary Ammo")]
    public class IncendiaryAmmo : MonoBehaviour
    {
        [Tooltip("Projectiles fired now are flaming.")]
        public bool incendiary = true;
        [Tooltip("Seconds a survivor (no Ignis FlammableObject) burns after a hit.")]
        public float burnSeconds = 5f;
        [Tooltip("Flammable objects within this radius of the impact are lit.")]
        public float igniteRadius = 0.6f;
        [Tooltip("Seconds the flames stay on an arrow stuck in a wall / the ground.")]
        public float stuckFlameSeconds = 4f;
        public bool debugLog = false;

        MShootable gun;

        public void SetIncendiary(bool on) => incendiary = on;
        public void ToggleIncendiary() => incendiary = !incendiary;

        void OnEnable()
        {
            gun = GetComponentInParent<MShootable>();
            if (gun == null) gun = GetComponentInChildren<MShootable>();
            if (gun != null) gun.OnFireProjectile.AddListener(OnFired);
            else Debug.LogWarning($"[IncendiaryAmmo] {name}: no MShootable on this weapon", this);
        }

        void OnDisable() { if (gun != null) gun.OnFireProjectile.RemoveListener(OnFired); }

        void OnFired(GameObject projectile)
        {
            if (!incendiary || projectile == null) return;
            var ip = projectile.GetComponent<IncendiaryProjectile>();
            if (ip == null) ip = projectile.AddComponent<IncendiaryProjectile>();
            ip.Arm(this);
        }
    }

    /// <summary> Runtime piece added to a fired projectile by IncendiaryAmmo. </summary>
    public class IncendiaryProjectile : MonoBehaviour
    {
        IncendiaryAmmo src;
        MProjectile proj;
        GameObject fx;
        Transform hitT;
        bool armed;

        public void Arm(IncendiaryAmmo from)
        {
            src = from; armed = true; hitT = null;
            if (proj == null)
            {
                proj = GetComponent<MProjectile>();
                if (proj != null) { proj.OnHit.AddListener(t => hitT = t); proj.OnHitPosition.AddListener(OnHitAt); }
            }
            if (fx != null) Destroy(fx);
            fx = FireVisuals.Make(transform, new Bounds(transform.position, new Vector3(0.15f, 0.2f, 0.15f)), false);
            fx.name = "Incendiary Flames";
            var l = fx.GetComponent<Light>(); if (l != null) { l.range = 2.5f; l.intensity = 1.5f; }
        }

        void OnHitAt(Vector3 at)
        {
            if (!armed || src == null) return;
            armed = false;
            GameObject owner = src.GetComponentInParent<Animator>() != null ? src.GetComponentInParent<Animator>().gameObject : src.gameObject;

            FireDamage fd = hitT != null ? hitT.GetComponentInParent<FireDamage>() : null;
            if (fd != null) fd.Ignite(src.burnSeconds, owner);
            else if (hitT != null) { var f = hitT.GetComponentInParent<FlammableObject>(); if (f != null) f.TryToSetOnFireIgniteProgressIncrease(at, f.ignitionTime + 1f); }

            if (src.igniteRadius > 0f)
                foreach (var c in Physics.OverlapSphere(at, src.igniteRadius, ~0, QueryTriggerInteraction.Collide))
                {
                    var f = c.GetComponentInParent<FlammableObject>();
                    if (f != null && !f.onFire && (fd == null || f.gameObject != fd.gameObject)) f.TryToSetOnFireIgniteProgressIncrease(at, f.ignitionTime + 1f);
                }

            if (src.debugLog) Debug.Log($"[IncendiaryAmmo] hit '{(hitT != null ? hitT.name : "?")}' at {at} (burn target: {(fd != null ? fd.name : "none")})", this);
            if (fx != null) StopAfter(fx, src.stuckFlameSeconds);
            fx = null;
        }

        // keep burning a few seconds on the stuck arrow, then fade (no coroutine: the projectile may be disabled on impact)
        static void StopAfter(GameObject go, float t)
        {
            var ps = go.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                var m = ps.main; m.loop = false; m.duration = Mathf.Max(0.1f, t);
                ps.Play();
            }
            Destroy(go, t + 1.2f);
        }
    }
}
