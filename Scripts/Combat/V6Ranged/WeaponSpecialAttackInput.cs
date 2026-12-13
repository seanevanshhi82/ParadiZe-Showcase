using MalbersAnimations;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-30, Sean) RB + LB held together with a weapon drawn = that weapon's special move.
    /// Pulses the animator trigger "SpecialAttack". The animator plays the weapon sub-state's "Special Attack..." state
    /// (wired by ParadiZe > Combat > Wire Special Attacks; run it again after adding a new Special Attack state).
    /// The Bow is left to Arrow Rain Skill (its own RB + LB hold, Arrow Rain is bow only).
    /// Player only. Added at runtime by V6RangedAnimatorBridge.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Weapon Special Attack Input")]
    public class WeaponSpecialAttackInput : MonoBehaviour
    {
        [Tooltip("LB (Malbers Inputs / Gameplay).")] public string lbAction = "Action3";
        [Tooltip("RB (Malbers Inputs / Gameplay).")] public string rbAction = "Action4";
        [Tooltip("Both buttons held this long = special move.")] [Min(0f)] public float holdTime = 0.1f;
        public string animatorTrigger = "SpecialAttack";
        public bool debugLog;

        private V6RangedAnimatorBridge bridge;
        private MWeaponManager wm;
        private InputAction lb, rb;
        private float both;
        private bool fired;

        private void Awake()
        {
            bridge = GetComponent<V6RangedAnimatorBridge>();
            wm = GetComponentInParent<MWeaponManager>();
            if (wm == null) wm = GetComponentInChildren<MWeaponManager>();
        }

        private bool Resolve()
        {
            if (lb != null && rb != null) return true;
            var pi = GetComponentInParent<PlayerInput>();
            if (pi == null) pi = GetComponentInChildren<PlayerInput>();
            if (pi == null || pi.actions == null) return false;
            lb = pi.actions.FindAction(lbAction, false);
            rb = pi.actions.FindAction(rbAction, false);
            return lb != null && rb != null;
        }

        private void Update()
        {
            if (bridge == null || wm == null || Time.timeScale <= 0f || !PlayerOnlyInputs.IsPlayerControlled(this) || !Resolve()) return;
            bool down = lb.enabled && rb.enabled && lb.IsPressed() && rb.IsPressed();
            if (!down) { both = 0f; fired = false; return; }
            both += Time.deltaTime;
            if (fired || both < holdTime) return;
            fired = true;
            bool armed = wm.Weapon != null && wm.CombatMode;
            bool bow = bridge.Drawn && bridge.CurrentType == (int)V6RangedType.Bow;
            if (!armed || bow) return;
            bridge.PulseAnimatorTrigger(animatorTrigger);
            if (debugLog) Debug.Log($"[Special Attack] {name}: {wm.Weapon.name}", this);
        }
    }
}
