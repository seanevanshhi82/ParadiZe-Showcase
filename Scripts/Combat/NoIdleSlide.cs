// No Idle Slide (2026-11-18 Claude, Sean: "Character should never change its X or Z position while in any non moving animation").
// Some idle-type animations carry root motion: the V6 handgun idles / draw (HandGun_*_Root), weapon draw / holster, block. With no
// movement input they slid the character up to ~0.6 m. While the character stands still (no movement input, grounded Idle state)
// and is either playing no mode or one of Locked Modes (Block, Weapon Draw / Store, Pick Up), this pins X and Z to where she stood.
// Attacks, dodges, damage / knock back and any input movement are not touched. Put it on the character root (next to MAnimal).
using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.Combat
{
    [AddComponentMenu("ParadiZe/Combat/No Idle Slide")]
    [DefaultExecutionOrder(1000)]
    public class NoIdleSlide : MonoBehaviour
    {
        public MAnimal animal;
        [Tooltip("Malbers mode IDs that never move the character on their own (9 Block, 98 Weapon Store, 99 Weapon Draw, 7 Pick Up).")]
        public int[] lockedModes = { 9, 98, 99, 7 };
        [Tooltip("Malbers state IDs counted as standing (0 Idle).")]
        public int[] standingStates = { 0 };

        private Rigidbody rb;
        private Vector3 anchor;
        private bool pinned;

        private void Awake()
        {
            if (animal == null) animal = GetComponentInParent<MAnimal>();
            if (animal == null) animal = GetComponentInChildren<MAnimal>();
            rb = animal != null ? animal.GetComponent<Rigidbody>() : null;
        }

        private bool ShouldPin()
        {
            if (animal == null || !animal.enabled) return false;
            if (animal.MovementDetected) return false;                       // the player / AI is asking to move
            int state = animal.ActiveStateID != null ? animal.ActiveStateID.ID : -1;
            if (System.Array.IndexOf(standingStates, state) < 0) return false;
            if (!animal.IsPlayingMode) return true;
            return System.Array.IndexOf(lockedModes, animal.ActiveModeID) >= 0;
        }

        private void FixedUpdate() => Hold();
        private void LateUpdate() => Hold();

        private void Hold()
        {
            if (!ShouldPin()) { pinned = false; return; }
            var t = animal.transform;
            if (!pinned) { anchor = t.position; pinned = true; return; }
            Vector3 p = t.position;
            if (Mathf.Approximately(p.x, anchor.x) && Mathf.Approximately(p.z, anchor.z)) return;
            p.x = anchor.x; p.z = anchor.z;                                   // keep Y (ground / steps)
            t.position = p;
            if (rb != null) { rb.position = p; if (!rb.isKinematic) { var v = rb.linearVelocity; v.x = 0f; v.z = 0f; rb.linearVelocity = v; } }
        }
    }
}
