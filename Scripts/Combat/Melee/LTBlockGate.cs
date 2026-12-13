// LT Block Gate (2026-11-18 Claude, Sean: "LT should always only Block for Unarmed or Melee weapon types, or Aim for ranged weapon
// types. Never triggering an attack").
// Fran's Block mode (Malbers Mode ID 9) listens to Action2 (LT) and is held while LT is held. The AC Human v6 animator plays it on the
// "Both Arms" layer: Mode 9001 = Block_Disarmed (fists), 9002 = Block_Melee Start > Loop > Exit (melee weapon). This component:
//  - picks the ability: 1 (Disarmed) with fists, 2 (Melee) with a melee weapon drawn,
//  - switches Block off while a ranged weapon is drawn (LT then only aims, V6WeaponManager Aim = Action2).
// The V6 Guard bool (V6RangedAnimatorBridge) still runs with melee. TargetFacing turns to the locked target while LT is held.
// Put it on the character root.
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    [AddComponentMenu("ParadiZe/Combat/LT Block Gate")]
    public class LTBlockGate : MonoBehaviour
    {
        public MAnimal animal;
        public MWeaponManager weaponManager;
        [Tooltip("Malbers Block mode ID.")]
        public int blockModeID = 9;
        [Tooltip("Block ability index with fists (AC Human v6: 9001 = Block_Disarmed).")]
        public int unarmedAbility = 1;
        [Tooltip("Block ability index with a melee weapon (AC Human v6: 9002 = Block_Melee).")]
        public int meleeAbility = 2;

        private Mode block;

        private void Awake()
        {
            if (animal == null) animal = GetComponentInParent<MAnimal>();
            if (animal == null) animal = GetComponentInChildren<MAnimal>();
            if (weaponManager == null) weaponManager = GetComponentInParent<MWeaponManager>();
            if (weaponManager == null) weaponManager = GetComponentInChildren<MWeaponManager>();
        }

        private void Start() { if (animal != null) block = animal.Mode_Get(blockModeID); }

        /// <summary> A ranged weapon is out and in combat mode (LT aims instead of blocking). </summary>
        public bool RangedOut
        {
            get
            {
                if (weaponManager == null || !weaponManager.CombatMode) return false;
                var w = weaponManager.Weapon;
                return w != null && !(w is MMelee);
            }
        }

        /// <summary> A melee weapon is out and in combat mode (LT = V6 Guard). </summary>
        public bool MeleeOut => weaponManager != null && weaponManager.CombatMode && weaponManager.Weapon is MMelee;

        private void Update()
        {
            if (block == null) return;
            bool allow = !RangedOut;
            int ability = MeleeOut ? meleeAbility : unarmedAbility;
            if (block.AbilityIndex != ability && !(animal.IsPlayingMode && animal.ActiveModeID == blockModeID)) block.AbilityIndex = ability;
            if (block.Active == allow) return;
            if (!allow && animal.IsPlayingMode && animal.ActiveModeID == blockModeID) animal.Mode_Interrupt();
            block.Active = allow;
        }
    }
}
