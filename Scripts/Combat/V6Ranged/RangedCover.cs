using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-30, Sean) Cover for the v6 ranged weapons (Shotgun, Semi Automatic Rifle, Crossbow).
    /// Player only. Push the move stick into a wall or obstacle for Enter After seconds with one of those weapons drawn:
    /// the character takes cover (animator bool "Cover"; crouched = the Crouch cover states, standing = the Stand ones).
    /// In cover: RT shoots from the right or left side of the cover ("CoverSide" 0 = right, 1 = left). The side follows
    /// the stick (left / right along the wall), otherwise the side the lock-on target is on. The shot leaves the gun on the
    /// cover clip's animation event (frame 18). Cover shots count as Aimed shots.
    /// Leave cover: push the stick away from the wall, holster or switch weapon. Leaving crouch cover stands up.
    /// Added at runtime by V6RangedAnimatorBridge, so every v6 character has it.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Ranged Cover")]
    public class RangedCover : MonoBehaviour
    {
        [Tooltip("Ranged weapon types that can take cover.")]
        public V6RangedType[] coverTypes = { V6RangedType.Shotgun, V6RangedType.SemiAutoRifle, V6RangedType.Crossbow };
        [Tooltip("Height of the wall check above the feet.")]
        public float checkHeight = 0.6f;
        [Tooltip("How close the wall has to be.")]
        public float reach = 0.8f;
        public float radius = 0.2f;
        [Tooltip("Seconds of pushing into the wall before taking cover.")]
        public float enterAfter = 0.25f;
        [Tooltip("Seconds of pushing away from the wall before leaving cover.")]
        public float exitAfter = 0.15f;
        [Tooltip("What counts as cover. Nothing = everything except characters, animals, infected, water and triggers.")]
        public LayerMask coverLayers;
        public bool debugLog;

        private V6RangedAnimatorBridge bridge;
        private MAnimal animal;
        private InputAction move;
        private Vector3 wallNormal;
        private float push, away, faceTime;
        private int side;
        private bool crouchCover, lockedMovement;

        public bool InCover => bridge != null && bridge.InCover;

        private void Awake()
        {
            bridge = GetComponent<V6RangedAnimatorBridge>();
            animal = GetComponentInParent<MAnimal>();
            if (animal == null) animal = GetComponentInChildren<MAnimal>();
            if (coverLayers.value == 0)
            {
                int m = Physics.DefaultRaycastLayers;
                foreach (var n in new[] { "Player", "Animal", "Animals", "Infected", "Wildlife", "Water", "Ignore Raycast", "UI", "Projectile", "Ragdoll" })
                {
                    int l = LayerMask.NameToLayer(n);
                    if (l >= 0) m &= ~(1 << l);
                }
                coverLayers = m;
            }
        }

        private InputAction Move
        {
            get
            {
                if (move != null) return move;
                var pi = GetComponentInParent<PlayerInput>();
                if (pi == null) pi = GetComponentInChildren<PlayerInput>();
                if (pi != null && pi.actions != null) move = pi.actions.FindAction("Move", false);
                return move;
            }
        }

        private void OnDisable() { if (InCover) Exit(); }

        private void Update()
        {
            if (bridge == null || animal == null) return;
            bool player = PlayerOnlyInputs.IsPlayerControlled(this);
            bool allowed = player && bridge.Drawn && !bridge.Suspended && System.Array.IndexOf(coverTypes, (V6RangedType)bridge.CurrentType) >= 0;
            Vector3 dir = StickWorld();

            if (!InCover)
            {
                if (!allowed) { push = 0f; return; }
                if (dir.sqrMagnitude > 0.25f && FindWall(dir, out var n))
                {
                    push += Time.deltaTime;
                    if (push >= enterAfter) Enter(n);
                }
                else push = 0f;
                return;
            }

            if (!allowed) { Exit(); return; }

            if (dir.sqrMagnitude > 0.25f && Vector3.Dot(dir.normalized, wallNormal) > 0.5f)
            {
                away += Time.deltaTime;
                if (away >= exitAfter) { Exit(); return; }
            }
            else away = 0f;

            Vector3 f = -wallNormal;
            Vector3 right = Vector3.Cross(Vector3.up, f).normalized;
            float lr = Vector3.Dot(dir, right);
            if (lr > 0.5f) side = 0;
            else if (lr < -0.5f) side = 1;
            else
            {
                var t = bridge.targetSelector != null ? bridge.targetSelector.CurrentTarget : null;
                if (t != null) side = Vector3.Dot(t.position - transform.position, right) >= 0f ? 0 : 1;
            }
            bridge.SetCover(true, side);

            if (faceTime > 0f)
            {   // turn to face the wall during the enter clip
                faceTime -= Time.deltaTime;
                animal.transform.rotation = Quaternion.Slerp(animal.transform.rotation, Quaternion.LookRotation(f, Vector3.up), Time.deltaTime * 12f);
            }
        }

        private bool FindWall(Vector3 dir, out Vector3 normal)
        {
            normal = Vector3.zero;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return false;
            dir.Normalize();
            Vector3 o = animal.transform.position + Vector3.up * checkHeight;
            var hits = Physics.SphereCastAll(o, radius, dir, reach, coverLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(animal.transform)) continue;
                if (Mathf.Abs(h.normal.y) > 0.5f || h.distance <= 0f) continue;
                if (h.distance < best) { best = h.distance; normal = h.normal; }
            }
            if (best == float.MaxValue) return false;
            normal.y = 0f;
            normal.Normalize();
            return Vector3.Dot(dir, -normal) > 0.6f;   // pushing roughly into it
        }

        private void Enter(Vector3 normal)
        {
            wallNormal = normal;
            push = 0f; away = 0f; faceTime = 0.4f;
            crouchCover = bridge.Crouched;
            side = 0;
            var t = bridge.targetSelector != null ? bridge.targetSelector.CurrentTarget : null;
            if (t != null) side = Vector3.Dot(t.position - transform.position, Vector3.Cross(Vector3.up, -normal)) >= 0f ? 0 : 1;
            bridge.SetCover(true, side);
            if (!animal.LockMovement) { animal.LockMovement = true; lockedMovement = true; }
            if (debugLog) Debug.Log($"[Ranged Cover] {name}: cover ({(crouchCover ? "crouch" : "stand")})", this);
        }

        private void Exit()
        {
            bridge.SetCover(false, side);
            if (lockedMovement && animal != null) animal.LockMovement = false;
            lockedMovement = false;
            if (crouchCover && animal != null) animal.Stance_Reset();   // the crouch cover exit clip stands up
            crouchCover = false;
            away = 0f;
            if (debugLog) Debug.Log($"[Ranged Cover] {name}: left cover", this);
        }

        private Vector3 StickWorld()
        {
            var a = Move;
            if (a == null || !a.enabled) return Vector3.zero;
            Vector2 v = a.ReadValue<Vector2>();
            var cam = Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 rgt = cam != null ? cam.transform.right : Vector3.right;
            fwd.y = 0f; rgt.y = 0f;
            fwd.Normalize(); rgt.Normalize();
            return Vector3.ClampMagnitude(fwd * v.y + rgt * v.x, 1f);
        }
    }
}
