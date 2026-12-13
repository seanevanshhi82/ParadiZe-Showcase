using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Values of the AC Human v6 "RangedWeaponType" animator parameter.
    /// Each value picks one ranged sub-state machine in the "Modes (Full Body)" layer.
    /// </summary>
    public enum V6RangedType
    {
        None = 0,          // not a v6 ranged weapon (melee, throwables, unarmed) -> Malbers modes drive it
        Handgun = 1,
        TwoHandguns = 2,
        Shotgun = 3,
        SemiAutoRifle = 4,
        AutoRifle = 5,
        Sniper = 6,
        Bow = 7,           // Archery sub-state (loaded / unloaded, quick shot, enhanced shot)
        Crossbow = 8       // (Claude 2026-11-30, Sean) Crossbow sub-state: quick / aimed / charged shots, cover, Reload1
    }

    /// <summary>
    /// Put this on a Malbers weapon (MShootable / MBow prefab) to say which AC Human v6 ranged
    /// sub-state it uses. Without it, <see cref="V6RangedAnimatorBridge.ResolveType"/> falls back to:
    /// Malbers Pistol (300) -> Handgun, Malbers Rifle (301) -> AutoRifle if the weapon's "Automatic"
    /// box is ticked, otherwise SemiAutoRifle. Everything else (bow, throwables, melee) stays on Malbers modes.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/V6 Ranged Weapon")]
    public class V6RangedWeapon : MonoBehaviour
    {
        [Tooltip("Which v6 ranged sub-state machine this weapon uses (RangedWeaponType).")]
        public V6RangedType type = V6RangedType.Handgun;

        [Tooltip("RangedFireMode when drawn. Auto Rifle: 0 = full-auto, 1 = burst. Two Handguns: 0 = normal, 1 = strong shot. Others: 0.")]
        [Range(0, 1)] public int defaultFireMode = 0;

        [Tooltip("Seconds into the v6 equip clip before the weapon jumps from the holster to the hand. -1 = use the V6 Weapon Manager default.")]
        public float equipDelay = -1f;

        [Tooltip("Seconds into the v6 holster clip before the weapon jumps from the hand to the holster. -1 = use the V6 Weapon Manager default.")]
        public float holsterDelay = -1f;

        [Header("Auto Rifle burst (RangedFireMode 1)")]
        [Tooltip("Shots per trigger pull while an Auto Rifle is in burst mode.")]
        [Min(1)] public int burstCount = 3;
        [Tooltip("Seconds between bullets in a burst or while holding full-auto / looping fire. Long enough that each bullet is visible without overlapping.")]
        [Min(0.02f)] public float projectileSpacing = 0.12f;

        [Header("Bow (type 7)")]
        [Tooltip("Seconds Aim must be held while locked on a target before the shot becomes the Enhanced (charged) shot.")]
        [Min(0f)] public float enhancedAfter = 0.75f;
        [Tooltip("Damage multiplier of the Enhanced shot.")]
        [Min(1f)] public float enhancedDamageMultiplier = 2f;
        [Tooltip("Projectile speed multiplier of the Enhanced shot.")]
        [Min(1f)] public float enhancedSpeedMultiplier = 1.5f;

        private void Reset()
        {
            // Pick a sensible default from the Malbers weapon on the same object.
            var w = GetComponent<MWeapon>();
            if (w != null) type = (V6RangedType)V6RangedAnimatorBridge.ResolveType(w, out _, ignoreComponent: true);
            if (type == V6RangedType.None) type = V6RangedType.Handgun;
        }
    }
}
