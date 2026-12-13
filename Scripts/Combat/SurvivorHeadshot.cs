using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-19, Sean) A gun bullet in the head of a survivor who is holding a rifle (any drawn gun that isn't a pistol)
    /// plays the Malbers "Headshot" mode as a knockdown: ability 1 Headshot Front Rifle, 2 Headshot Back Rifle, 3 Headshot Crouch
    /// Front Rifle (crouched, hit from the front). Damage is not changed (not always a kill; Essential characters still get
    /// knocked out by CorpseOnDeath at 0 Health). Head = within Head Radius of the "Target Point Head" marker.
    /// Added by Character Setup (Survivor) together with the Headshot mode on MAnimal (Editor\HeadshotSetup.cs).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Survivor Headshot")]
    public class SurvivorHeadshot : MonoBehaviour
    {
        public const int ModeNumber = 121;
        public const int AbilityFront = 1, AbilityBack = 2, AbilityCrouchFront = 3;

        [Tooltip("How close (m) to the Target Point Head the bullet must hit.")]
        public float headRadius = 0.22f;
        [Tooltip("Only when a rifle / long gun is drawn (Sean). Off = any survivor.")]
        public bool onlyWithRifle = true;
        public bool debugLog;

        MAnimal animal;
        MDamageable damageable;
        MWeaponManager wm;
        Transform head;

        void Awake()
        {
            animal = GetComponentInParent<MAnimal>();
            damageable = GetComponent<MDamageable>();
            wm = GetComponentInChildren<MWeaponManager>();
        }

        void OnEnable() { if (damageable != null) damageable.events.OnReceivingDamage.AddListener(OnDamage); }
        void OnDisable() { if (damageable != null) damageable.events.OnReceivingDamage.RemoveListener(OnDamage); }

        bool HoldingRifle()
        {
            if (wm == null) wm = GetComponentInChildren<MWeaponManager>();
            if (wm == null || !(wm.Weapon is MShootable gun)) return false;
            var feel = gun.GetComponent<Feel.GunFeel>();
            if (feel != null && feel.preset != Feel.GunPreset.Custom) return feel.preset != Feel.GunPreset.Pistol;
            return gun.WeaponType == null || gun.WeaponType.ID != 300;   // Malbers Pistol = 300
        }

        static bool FromGun(GameObject damager)
        {
            if (damager == null) return false;
            if (damager.GetComponent<MProjectile>() != null) return true;
            var w = damager.GetComponentInParent<MWeaponManager>();
            return w != null && w.Weapon is MShootable;
        }

        void OnDamage(float _)
        {
            if (animal == null || damageable == null) return;
            if (!FromGun(damageable.Damager)) return;
            if (onlyWithRifle && !HoldingRifle()) return;
            if (head == null) head = AI.Vision.TargetPoints.Head(transform);
            if (head == null) return;
            if ((damageable.HitPosition - head.position).sqrMagnitude > headRadius * headRadius) return;

            Vector3 from = damageable.Damager != null ? damageable.Damager.transform.position : damageable.HitPosition - damageable.HitDirection;
            Vector3 dir = from - transform.position; dir.y = 0f;
            bool behind = dir.sqrMagnitude > 0.0001f && Vector3.Dot(transform.forward, dir) < 0f;   // shooter behind its facing
            bool crouched = animal.ActiveStance != null && animal.ActiveStance.ID != null && animal.ActiveStance.ID.name == "Crouch";
            int ability = behind ? AbilityBack : crouched ? AbilityCrouchFront : AbilityFront;
            bool ok = animal.Mode_ForceActivate(ModeNumber, ability);
            if (debugLog) Debug.Log($"[SurvivorHeadshot] {name}: headshot from {(behind ? "behind" : "front")}{(crouched ? " (crouched)" : "")} -> ability {ability} {(ok ? "" : "(mode missing?)")}", this);
        }
    }
}
