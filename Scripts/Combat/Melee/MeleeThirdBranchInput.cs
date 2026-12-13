// ParadiZe LB combo chain (Claude 2026-11-19). LB (Malbers Inputs / Gameplay / Action3) = melee combo branch 2, next to
// RT (branch 0, Strong) and RB (branch 1, Light). Works with a melee weapon drawn or with fists, like the RB light attack.
// With a bow / gun out it does nothing, so LB + RB Arrow Rain is unaffected. The chains themselves are Combo Manager
// sequences with Branch 2 per weapon combo; until those are added, LB simply doesn't start an attack.
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Melee Third Branch Input")]
    public class MeleeThirdBranchInput : MonoBehaviour
    {
        public MWeaponManager weaponManager;
        [Tooltip("Optional. Empty = the 'Action3' action on this character's PlayerInput (LB).")]
        public InputActionReference action;
        public string actionName = "Action3";
        [Tooltip("Combo Manager branch this button plays.")]
        [Min(0)] public int branch = 2;
        public bool unarmed = true;

        InputAction act; bool down;

        void Awake()
        {
            if (weaponManager == null) weaponManager = GetComponentInChildren<MWeaponManager>();
            if (weaponManager == null) weaponManager = GetComponentInParent<MWeaponManager>();
        }

        void Start()
        {
            if (action != null && action.action != null) { act = action.action; act.Enable(); }
            else
            {
                var pi = GetComponentInParent<PlayerInput>(); if (pi == null) pi = GetComponentInChildren<PlayerInput>();
                if (pi != null && pi.actions != null) act = pi.actions.FindAction(actionName, false);
            }
        }

        void Update()
        {
            if (weaponManager == null || act == null || Time.timeScale <= 0f) return;
            bool pressed = act.IsPressed();
            if (pressed == down) return;
            down = pressed;

            var w = weaponManager.Weapon;
            bool melee = w is MMelee && weaponManager.CombatMode;
            bool fists = unarmed && (w == null || !weaponManager.CombatMode);
            if (!melee && !fists) return;

            if (pressed) weaponManager.MainAttack(branch);
            else weaponManager.MainAttackReleased();
        }
    }
}
