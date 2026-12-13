using System.Collections;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// "Go unarmed" button (D-pad down). Puts away whatever the Malbers MWeaponManager has drawn,
    /// playing the normal store/holster animation.
    ///
    /// Malbers only holds one active weapon at a time, so this stores that one. If the character is
    /// aiming it exits aim first; if it is mid attack/reload/draw it waits (up to <see cref="waitTimeout"/>)
    /// for the weapon to be idle, then stores. Off-hand weapons are not a Malbers feature: hook your
    /// off-hand code to <see cref="OnUnarm"/> so it is put away at the same time.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Weapon Unarm Input")]
    public class WeaponUnarmInput : MonoBehaviour
    {
        [Tooltip("The character's Malbers Weapon Manager. Empty = search this object, its parents and children.")]
        public MWeaponManager weaponManager;

        [Tooltip("Button action that unarms (Malbers Inputs > Gameplay > Unarm, D-pad down).")]
        public InputActionReference unarmAction;

        [Tooltip("Enable the action in OnEnable. Leave on unless another system already enables the asset.")]
        public bool enableActionOnEnable = true;

        [Tooltip("Max seconds to wait for an attack/reload/draw to finish before giving up (or forcing, below).")]
        [Min(0f)] public float waitTimeout = 1.5f;

        [Tooltip("If the weapon is still busy after the timeout, put it away instantly (no store animation).")]
        public bool forceIfStillBusy = false;

        [Tooltip("Store instantly with no animation every time.")]
        public bool instant = false;

        [Header("Events")]
        [Tooltip("Fired on every unarm request (even with no Malbers weapon drawn). Use it to put away off-hand weapons.")]
        public UnityEvent OnUnarm = new UnityEvent();

        private Coroutine routine;

        private void Reset() => FindManager();

        private void Awake()
        {
            if (weaponManager == null) FindManager();
        }

        private void FindManager()
        {
            weaponManager = GetComponentInParent<MWeaponManager>();
            if (weaponManager == null) weaponManager = GetComponentInChildren<MWeaponManager>();
        }

        private void OnEnable()
        {
            if (unarmAction != null && unarmAction.action != null)
            {
                unarmAction.action.performed += OnUnarmPerformed;
                if (enableActionOnEnable) unarmAction.action.Enable();
            }
        }

        private void OnDisable()
        {
            if (unarmAction != null && unarmAction.action != null)
                unarmAction.action.performed -= OnUnarmPerformed;
            if (routine != null) { StopCoroutine(routine); routine = null; }
        }

        private void OnUnarmPerformed(InputAction.CallbackContext _)
        {
            if (Time.timeScale == 0f) return;
            if (lastUnarmFrame == Time.frameCount) return;
            lastUnarmFrame = Time.frameCount;
            Unarm();
        }

        // 2026-11-21: PlayerInput plays a per-player COPY of the actions, so the asset reference above may never fire for the
        // player. Also read the player's own "Unarm" action (Malbers Inputs > Gameplay > Unarm, D-pad Down).
        private PlayerInput playerInput; private InputAction ownUnarm; private int lastUnarmFrame = -1;
        private void Update()
        {
            if (playerInput == null) playerInput = GetComponentInParent<PlayerInput>();
            if (playerInput == null || !playerInput.isActiveAndEnabled || playerInput.actions == null) return;
            if (ownUnarm == null || ownUnarm.actionMap == null || ownUnarm.actionMap.asset != playerInput.actions) ownUnarm = playerInput.actions.FindAction("Unarm");
            if (ownUnarm == null || !ownUnarm.enabled || !ownUnarm.WasPressedThisFrame() || Time.timeScale == 0f) return;
            if (lastUnarmFrame == Time.frameCount) return;
            lastUnarmFrame = Time.frameCount;
            Unarm();
        }

        /// <summary>Put away every drawn weapon. Safe to call from code, UnityEvents or AI.</summary>
        public void Unarm()
        {
            OnUnarm.Invoke();

            if (weaponManager == null || weaponManager.Weapon == null) return; // already unarmed
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(UnarmRoutine());
        }

        private IEnumerator UnarmRoutine()
        {
            var wm = weaponManager;

            if (wm.Aim) wm.ExitAim();

            if (instant)
            {
                wm.UnEquip_Fast();
                routine = null;
                yield break;
            }

            // Store_Weapon() only works while the weapon action is Idle or None, so wait for that.
            float end = Time.time + waitTimeout;
            while (wm.Weapon != null && !IsIdle(wm) && Time.time < end)
            {
                if (wm.Aim) wm.ExitAim();
                yield return null;
            }

            if (wm.Weapon != null)
            {
                if (IsIdle(wm)) wm.Store_Weapon();
                else if (forceIfStillBusy) wm.UnEquip_Fast();
            }
            routine = null;
        }

        private static bool IsIdle(MWeaponManager wm)
            => wm.WeaponAction == Weapon_Action.Idle || wm.WeaponAction == Weapon_Action.None;
    }
}
