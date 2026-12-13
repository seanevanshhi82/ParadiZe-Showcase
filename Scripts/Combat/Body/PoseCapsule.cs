using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-19, Sean: "the capsule collider should shrink when the character is crouching, and rotate when laying down,
    /// prone or crawling - anytime the mesh gets smaller so should the collider, oriented the right way")
    /// Follows the animated body instead of per-state presets, so it works for every state / clip / character:
    ///  - Upright (hips->head within Lying Angle of straight up): the capsule top follows the head (+ Head Room); the bottom stays
    ///    where it was set up (Malbers keeps it above the feet for steps), so crouching only lowers the top.
    ///  - Lying / prone / crawling: the capsule turns along the body (local X or Z, whichever matches better), centred between
    ///    hips and head, length = body length. Its height above the ground only drops to the body when nothing pushes it
    ///    (kinematic Rigidbody, MAnimal off - knock-outs) or the capsule already reached the ground (the infected).
    /// Root CapsuleCollider only; restored when disabled. Added by Character Setup (Survivor + Basic Infected).
    /// </summary>
    [DefaultExecutionOrder(31000)]
    [AddComponentMenu("ParadiZe/Combat/Pose Capsule")]
    public class PoseCapsule : MonoBehaviour
    {
        public CapsuleCollider capsule;
        [Tooltip("Space above the head bone (m).")] public float headRoom = 0.18f;
        [Tooltip("Body tilt from vertical (deg) that counts as lying / crawling.")] [Range(20f, 85f)] public float lyingAngle = 55f;
        [Tooltip("Blend speed (per second).")] public float smoothing = 10f;
        [Tooltip("Never shorter than this (m) while upright.")] public float minUprightHeight = 0.7f;

        Animator anim;
        MAnimal animal;
        Rigidbody body;
        Transform head, hips;
        Vector3 c0; float h0, r0; int d0;      // set-up values
        float bottom0;                          // local Y of the set-up bottom
        bool ready;

        void Awake()
        {
            if (capsule == null) capsule = GetComponent<CapsuleCollider>();
            anim = GetComponentInChildren<Animator>();
            animal = GetComponent<MAnimal>();
            body = GetComponent<Rigidbody>();
            if (capsule == null || anim == null || !anim.isHuman) { enabled = false; return; }
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (head == null || hips == null) { enabled = false; return; }
            c0 = capsule.center; h0 = capsule.height; r0 = capsule.radius; d0 = capsule.direction;
            bottom0 = d0 == 1 ? c0.y - Mathf.Max(h0 * 0.5f, r0) : c0.y - r0;
            ready = true;
        }

        void OnDisable() { if (ready && capsule != null) { capsule.center = c0; capsule.height = h0; capsule.radius = r0; capsule.direction = d0; } }

        void LateUpdate()
        {
            if (!ready || !capsule.enabled) return;
            Vector3 hipL = transform.InverseTransformPoint(hips.position);
            Vector3 headL = transform.InverseTransformPoint(head.position);
            Vector3 bodyL = headL - hipL;
            float tilt = Vector3.Angle(bodyL, Vector3.up);
            float k = 1f - Mathf.Exp(-smoothing * Time.deltaTime);

            Vector3 center; float height; int dir;
            if (tilt < lyingAngle)
            {
                float top = Mathf.Min(headL.y + headRoom, c0.y + h0 * 0.5f);         // never taller than set up
                top = Mathf.Max(top, bottom0 + Mathf.Max(minUprightHeight, 2f * r0));
                height = top - bottom0; dir = 1;
                center = new Vector3(c0.x, bottom0 + height * 0.5f, c0.z);
            }
            else
            {
                Vector3 flat = new Vector3(bodyL.x, 0f, bodyL.z);
                dir = Mathf.Abs(flat.z) >= Mathf.Abs(flat.x) ? 2 : 0;
                float len = flat.magnitude + headRoom + 0.25f;                         // hips->head plus head room + legs' share
                height = Mathf.Max(len + r0, 2f * r0);
                Vector3 mid = (hipL + headL) * 0.5f;
                bool free = (body != null && body.isKinematic) || (animal != null && !animal.enabled) || bottom0 <= r0 + 0.05f;
                float y = free ? Mathf.Max(r0, mid.y) : Mathf.Max(bottom0 + r0, mid.y);
                center = new Vector3(mid.x, y, mid.z);
            }

            if (capsule.direction != dir) { capsule.direction = dir; capsule.height = height; capsule.center = center; return; }
            capsule.height = Mathf.Lerp(capsule.height, height, k);
            capsule.center = Vector3.Lerp(capsule.center, center, k);
        }
    }
}
