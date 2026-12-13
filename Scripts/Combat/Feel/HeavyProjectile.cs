// ParadiZe Heavy Weapons round (Claude 2026-12-10, Sean: "fire much slower, much larger projectile often with AOE damage").
// Added at runtime by Gun Feel (preset Heavy) to every projectile it fires. Makes the round bigger and slower, and on impact
// deals area damage (Gun Balance > Heavy Weapons: radius, centre damage, edge falloff, knockback) to infected and survivors
// around it (not the shooter). The direct hit still does the normal Malbers bullet damage (Gun Balance > heavy.damage).
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    public class HeavyProjectile : MonoBehaviour
    {
        MProjectile proj;
        GunBalance bal;
        GameObject owner;
        Vector3 baseScale; bool haveBase;
        bool armed;
        static readonly HashSet<Transform> s_Done = new();

        public static void Arm(GameObject projectile, GunFeel from, GunBalance balance)
        {
            if (projectile == null || balance == null) return;
            var h = projectile.GetComponent<HeavyProjectile>();
            if (h == null) h = projectile.AddComponent<HeavyProjectile>();
            h.Setup(from, balance);
        }

        void Setup(GunFeel from, GunBalance balance)
        {
            bal = balance; armed = true;
            var anim = from.GetComponentInParent<Animator>();
            owner = anim != null ? anim.gameObject : from.gameObject;
            if (!haveBase) { baseScale = transform.localScale; haveBase = true; }   // pooled rounds: never compound the scale
            transform.localScale = baseScale * bal.heavyProjectileScale;
            if (proj == null)
            {
                proj = GetComponent<MProjectile>();
                if (proj != null) proj.OnHitPosition.AddListener(Blast);
            }
            if (proj != null) proj.Velocity *= bal.heavyProjectileSpeed;
        }

        void Blast(Vector3 at)
        {
            if (!armed || bal == null) return;
            armed = false;
            if (bal.heavyBlastEffect != null) Destroy(Instantiate(bal.heavyBlastEffect, at, Quaternion.identity), 6f);
            float r = bal.heavyBlastRadius;
            if (r <= 0f || bal.heavyBlastDamage <= 0f) return;

            s_Done.Clear();
            foreach (var c in Physics.OverlapSphere(at, r, ~0, QueryTriggerInteraction.Ignore))
            {
                var inf = c.GetComponentInParent<InfectedBehavior>();
                Transform root = inf != null ? inf.transform : (c.GetComponentInParent<MDamageable>() is MDamageable d ? d.transform.root : null);
                if (root == null || !s_Done.Add(root)) continue;
                if (owner != null && root.IsChildOf(owner.transform.root)) continue;   // never the shooter
                if (AI.Vision.VisionCone.IsDead(root)) continue;

                float t = Mathf.Clamp01(Vector3.Distance(at, c.ClosestPoint(at)) / r);
                float dmg = bal.heavyBlastDamage * Mathf.Lerp(1f, bal.heavyBlastEdge, t);
                if (inf != null) { inf.TakeDamage(dmg, at, bal.heavyBlastForce * (1f - t), owner); continue; }

                var dmgable = root.GetComponentInChildren<MDamageable>();
                var stats = root.GetComponentInChildren<Stats>();
                var hp = stats != null ? stats.Stat_Get("Health") : null;
                if (dmgable == null || hp == null) continue;
                var mod = new StatModifier { ID = hp.ID, modify = StatOption.SubstractValue, Value = dmg };
                Vector3 dir = (root.position - at); dir.y = 0f; dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
                dmgable.ReceiveDamage(dir, root.position, owner, mod, false, default, false, null, false);
            }
        }
    }
}
