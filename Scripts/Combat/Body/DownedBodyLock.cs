using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// ParadiZe (Claude 2026-11-30, Sean: "downed bodies slide when hit / get pushed when bumped").
    /// While the character is down (CorpseOnDeath corpse or knocked unconscious, or an InfectedBehavior corpse) the root is
    /// pinned on the ground plane: hit pushes (HitFeedback), physics bumps and leftover Malbers velocity can't move it.
    /// The death clip's own root motion is still followed for Settle Time, and gravity / height is never touched.
    /// Lets go on WakeUp, on turning into an infected, and when a ragdoll takes over. Ground kills and feeding don't move
    /// the victim, so they're unaffected. A jump bigger than Teleport Distance in one frame is treated as a script
    /// teleport and re-pins there. Other scripts that need to move a downed body can call Suspend(seconds).
    /// Put it on the character root (Character Setup adds it).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Downed Body Lock")]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]   // after HitFeedback / MAnimal so the pin is what gets rendered
    public class DownedBodyLock : MonoBehaviour
    {
        [Tooltip("Seconds after going down during which the death / knockout clip's root motion still moves the body.")]
        public float settleTime = 1.5f;
        [Tooltip("A one-frame move bigger than this (m) is a script teleport: accepted and re-pinned.")]
        public float teleportDistance = 2f;

        CorpseOnDeath cod;
        InfectedBehavior ib;
        RagdollDeathSwitch ragdoll;
        Animator anim;
        Rigidbody rb;
        bool locked;
        Vector3 pin;
        float downAt, suspendUntil;

        public bool IsLocked => locked;

        /// <summary> Let another script move the downed body for a while (drag, carry, cutscene). </summary>
        public void Suspend(float seconds) { suspendUntil = Time.time + seconds; }

        void Awake()
        {
            cod = GetComponent<CorpseOnDeath>();
            ragdoll = GetComponent<RagdollDeathSwitch>();
            anim = GetComponent<Animator>();
            rb = GetComponent<Rigidbody>();
        }

        bool IsDown()
        {
            if (ragdoll != null && ragdoll.IsRagdoll) return false;
            if (cod != null && (cod.IsCorpse || cod.IsUnconscious)) return true;
            if (ib == null) ib = GetComponent<InfectedBehavior>();   // added at death by MakeCorpse
            return ib != null && ib.IsCorpse && !ib.IsTurning;
        }

        void LateUpdate()
        {
            bool down = IsDown() && Time.time >= suspendUntil;
            if (!down) { locked = false; return; }
            Vector3 p = transform.position;
            if (!locked) { locked = true; pin = p; downAt = Time.time; }
            else
            {
                Vector3 d = p - pin; d.y = 0f;
                if (d.sqrMagnitude > teleportDistance * teleportDistance) pin = p;   // teleported by a script
                else if (Time.time - downAt < settleTime && anim != null)
                { Vector3 rm = anim.deltaPosition; pin.x += rm.x; pin.z += rm.z; }   // death clip root motion
            }
            if (Mathf.Abs(p.x - pin.x) > 0.0001f || Mathf.Abs(p.z - pin.z) > 0.0001f)
            {
                var np = new Vector3(pin.x, p.y, pin.z);
                transform.position = np;
                if (rb != null && !rb.isKinematic) rb.position = np;
            }
            if (rb != null && !rb.isKinematic) { var v = rb.linearVelocity; rb.linearVelocity = new Vector3(0f, Mathf.Min(v.y, 0f), 0f); }
        }
    }
}
