using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// RB (Malbers Action4) = Light attack. Calls MWeaponManager.SecondAttack (combo branch 1) while a melee weapon
    /// or no weapon (fists) is out. With a ranged weapon or bow out it does nothing, so LB + RB (Arrow Rain) and
    /// the guns are not affected. RT (Action1) stays on the Malbers MainAttack = Strong (branch 0).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Melee Light Attack Input")]
    public class MeleeLightAttackInput : MonoBehaviour
    {
        public MWeaponManager weaponManager;
        [Tooltip("RB. Malbers Inputs / Gameplay / Action4.")]
        public InputActionReference lightAttackAction;
        [Tooltip("Also do light attacks with fists (no weapon drawn).")]
        public bool unarmed = true;

        private bool down;
        private InputAction action; // the character's own copy (PlayerInput clones the asset per player)

        // Claude 2026-11-30: the referenced asset action is disabled at runtime (PlayerInput works on its own copy of
        // Malbers Inputs), so RB never read as pressed. Use the PlayerInput's copy of the same action when there is one.
        private InputAction Action
        {
            get
            {
                if (action != null) return action;
                if (lightAttackAction == null || lightAttackAction.action == null) return null;
                var pi = GetComponentInParent<UnityEngine.InputSystem.PlayerInput>();
                if (pi == null) pi = GetComponentInChildren<UnityEngine.InputSystem.PlayerInput>();
                InputAction found = null;
                if (pi != null && pi.actions != null) found = pi.actions.FindAction(lightAttackAction.action.id) ?? pi.actions.FindAction(lightAttackAction.action.name);
                if (found != null && found != lightAttackAction.action) action = found; // cache only the per-player copy
                return found ?? lightAttackAction.action;
            }
        }

        private void Awake()
        {
            if (weaponManager == null) weaponManager = GetComponentInParent<MWeaponManager>();
            if (weaponManager == null) weaponManager = GetComponentInChildren<MWeaponManager>();
        }

        private void OnEnable()
        {
            // No PlayerInput on this character: enable the asset action ourselves (PlayerInput enables its own copy).
            if (GetComponentInParent<UnityEngine.InputSystem.PlayerInput>() == null && GetComponentInChildren<UnityEngine.InputSystem.PlayerInput>() == null
                && lightAttackAction != null && lightAttackAction.action != null) lightAttackAction.action.Enable();
        }

        private void Update()
        {
            var a = Action;
            if (weaponManager == null || a == null || Time.timeScale <= 0f) return;
            bool pressed = a.enabled && a.IsPressed();
            if (pressed == down) return;
            down = pressed;

            var w = weaponManager.Weapon;
            bool melee = w is MMelee && weaponManager.CombatMode;
            bool fists = unarmed && (w == null || !weaponManager.CombatMode);
            if (!melee && !fists) return;

            weaponManager.SecondAttack(pressed);
        }
    }
}
