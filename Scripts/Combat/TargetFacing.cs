using MalbersAnimations;
using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Turns the character to face the lock-on target (DirectionalTargetSelector), only:
    ///  - while LT (Aim / Guard = Block) is held, or
    ///  - while idle (no movement input, no mode playing, grounded).
    /// Moving without LT never turns to the target. The turn is capped (degrees per second) and skipped under
    /// <see cref="deadAngle"/> so the feet do not skate; while idle it only starts once the angle passes
    /// <see cref="idleStartAngle"/> (small drifts are ignored).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Target Facing")]
    [DefaultExecutionOrder(500)]
    public class TargetFacing : MonoBehaviour
    {
        public MAnimal animal;
        public DirectionalTargetSelector selector;
        [Tooltip("LT. Malbers Inputs / Gameplay / Action2 (Aim with a gun / bow, Guard with melee).")]
        public InputActionReference aimOrGuardAction;

        [Header("Turning")]
        [Tooltip("Degrees per second while LT is held.")]
        public float combatTurnSpeed = 540f;
        [Tooltip("Degrees per second while idle.")]
        public float idleTurnSpeed = 220f;
        [Tooltip("Stop turning inside this angle.")]
        public float deadAngle = 3f;
        [Tooltip("Idle: only start turning when the target is more than this far off.")]
        public float idleStartAngle = 20f;
        [Tooltip("Malbers State IDs that count as idle / standing (0 Idle, 1 Locomotion).")]
        public int[] idleStates = { 0, 1 };

        private bool idleTurning;

        private void Awake()
        {
            if (animal == null) animal = GetComponentInParent<MAnimal>();
            if (selector == null) selector = GetComponentInParent<DirectionalTargetSelector>();
            if (selector == null) selector = GetComponentInChildren<DirectionalTargetSelector>();
        }

        private void OnEnable()
        {
            if (aimOrGuardAction != null && aimOrGuardAction.action != null) aimOrGuardAction.action.Enable();
        }

        private void LateUpdate()
        {
            if (animal == null || selector == null || !selector.IsLocked || Time.deltaTime <= 0f) { idleTurning = false; return; }

            bool lt = aimOrGuardAction != null && aimOrGuardAction.action != null && aimOrGuardAction.action.IsPressed();
            int state = animal.ActiveStateID != null ? animal.ActiveStateID.ID : -1;
            bool idle = !animal.MovementDetected && !animal.IsPlayingMode && idleStates != null && System.Array.IndexOf(idleStates, state) >= 0;
            if (!lt && !idle) { idleTurning = false; return; }

            var t = animal.transform;
            Vector3 to = selector.CurrentTarget.position - t.position;
            to = Vector3.ProjectOnPlane(to, animal.UpVector);
            if (to.sqrMagnitude < 0.0001f) return;

            float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(t.forward, animal.UpVector), to, animal.UpVector);
            float abs = Mathf.Abs(angle);
            if (!lt)
            {
                if (!idleTurning && abs < idleStartAngle) return;
                idleTurning = abs > deadAngle;
            }
            if (abs <= deadAngle) return;

            float step = Mathf.Min(abs, (lt ? combatTurnSpeed : idleTurnSpeed) * Time.deltaTime) * Mathf.Sign(angle);
            t.rotation = Quaternion.AngleAxis(step, animal.UpVector) * t.rotation;
        }
    }
}
