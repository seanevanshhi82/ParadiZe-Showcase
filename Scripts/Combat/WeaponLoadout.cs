using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// The weapons this character carries, set in the inspector.
    /// ParadiZe rule: one ranged weapon on D-pad LEFT (Holster1) and melee on D-pad RIGHT (Holster2).
    /// At start the weapons are put in those Malbers holsters (prefab assets are instantiated by Malbers),
    /// before the Weapon Manager prepares its holsters. Where the weapon physically sits on the body
    /// (hip, back...) is the holster slot transform + the weapon's Holster Offset.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Weapon Loadout")]
    [DefaultExecutionOrder(-1000)]
    public class WeaponLoadout : MonoBehaviour
    {
        public MWeaponManager weaponManager;

        [Header("Equipped weapons")]
        [Tooltip("Ranged weapon (gun or bow) -> D-pad left (Holster1). Prefab or scene object with a Malbers MShootable.")]
        public MWeapon ranged;
        [Tooltip("Melee weapon -> D-pad right (Holster2). Prefab or scene object with a Malbers MMelee.")]
        public MWeapon melee;
        [Tooltip("Off-hand weapons for dual wield (not used yet; second press of D-pad left / right).")]
        public List<MWeapon> offhand = new List<MWeapon>();

        [Header("Holsters (Malbers Holster ID values)")]
        [Tooltip("Malbers HolsterID of D-pad left (Left Holster = 1).")]
        public int rangedHolsterID = 1;
        [Tooltip("Malbers HolsterID of D-pad right (Right Holster = 2).")]
        public int meleeHolsterID = 2;
        [Tooltip("Empty the other holsters (Back Holster etc.) so only this loadout is carried.")]
        public bool clearOtherHolsters = true;

        [Header("Start")]
        public StartWeapon drawAtStart = StartWeapon.None;
        public enum StartWeapon { None, Ranged, Melee }

        private void Awake()
        {
            if (weaponManager == null) weaponManager = GetComponentInParent<MWeaponManager>();
            if (weaponManager == null) weaponManager = GetComponentInChildren<MWeaponManager>();
            Apply();
        }

        private void Start()
        {
            if (weaponManager == null || drawAtStart == StartWeapon.None) return;
            int id = drawAtStart == StartWeapon.Ranged ? rangedHolsterID : meleeHolsterID;
            StartCoroutine(DrawLater(id));
        }

        private System.Collections.IEnumerator DrawLater(int id)
        {
            yield return new WaitForSeconds(0.2f); // after Malbers has placed the weapons
            weaponManager.Holster_Equip(id);
        }

        /// <summary>Write the loadout into the Malbers holsters. Call before the manager prepares its weapons.</summary>
        public void Apply()
        {
            if (weaponManager == null || weaponManager.holsters == null) return;
            foreach (var h in weaponManager.holsters)
            {
                int id = h.GetID;
                if (id == rangedHolsterID) h.Weapon = ranged;
                else if (id == meleeHolsterID) h.Weapon = melee;
                else if (clearOtherHolsters) h.Weapon = null;
            }
            if (ranged != null && !(ranged is MShootable)) Debug.LogWarning($"[WeaponLoadout] {name}: ranged '{ranged.name}' is not a Malbers MShootable.", this);
            if (melee != null && !(melee is MMelee)) Debug.LogWarning($"[WeaponLoadout] {name}: melee '{melee.name}' is not a Malbers MMelee.", this);
        }
    }
}
