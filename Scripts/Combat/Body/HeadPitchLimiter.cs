using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-19, Sean: "her head still gets stuck aimed downward ... put in some constraints that limit how far it can bend")
    /// Runs after the Animator, IK and Malbers Aim / LookAt (very late LateUpdate) and clamps where the HEAD faces:
    /// at most Max Down degrees below and Max Up degrees above the horizon, and at most Max From Chest degrees away from where
    /// the chest faces. Only the head bone is turned back, so the body animation / aim of the arms is untouched.
    /// (Avatar muscle limits don't help here: they only apply to humanoid retargeting, not to IK or bone rotations from scripts.)
    /// Added by Character Setup (Survivor).
    /// </summary>
    [DefaultExecutionOrder(32500)]
    [AddComponentMenu("ParadiZe/Combat/Head Pitch Limiter")]
    public class HeadPitchLimiter : MonoBehaviour
    {
        [Range(0f, 90f)] public float maxDown = 35f;
        [Range(0f, 90f)] public float maxUp = 40f;
        [Tooltip("Largest angle between where the face points and where the chest points.")]
        [Range(0f, 120f)] public float maxFromChest = 55f;

        Animator anim;
        Transform head, chest;
        Vector3 faceLocal, chestFaceLocal;
        Quaternion headInChest;              // head's rotation relative to the chest at start (neutral)   // the character's forward in head / chest space, taken at start (standing)
        bool ready;

        void Start()
        {
            anim = GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) { enabled = false; return; }
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine);
            if (head == null) { enabled = false; return; }
            Vector3 fwd = transform.forward;
            faceLocal = Quaternion.Inverse(head.rotation) * fwd;
            if (chest != null) { chestFaceLocal = Quaternion.Inverse(chest.rotation) * fwd; headInChest = Quaternion.Inverse(chest.rotation) * head.rotation; }
            ready = true;
        }

        void LateUpdate()
        {
            if (!ready || !anim.isActiveAndEnabled) return;
            // 0) whole-head limit against the chest (catches bends to the side / backwards and rolls, not just pitch):
            //    the head may turn at most Max From Chest away from its neutral pose on the chest
            if (chest != null)
            {
                Quaternion neutral = chest.rotation * headInChest;
                if (Quaternion.Angle(neutral, head.rotation) > maxFromChest)
                    head.rotation = Quaternion.RotateTowards(neutral, head.rotation, maxFromChest);
            }
            Vector3 up = Vector3.up;
            Vector3 face = head.rotation * faceLocal;
            Vector3 want = face;

            // 1) up / down against the horizon
            float pitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(face, up), -1f, 1f)) * Mathf.Rad2Deg;
            if (pitch < -maxDown || pitch > maxUp)
            {
                Vector3 flat = Vector3.ProjectOnPlane(face, up);
                if (flat.sqrMagnitude < 0.0001f) flat = Vector3.ProjectOnPlane(transform.forward, up);
                flat.Normalize();
                float p = Mathf.Clamp(pitch, -maxDown, maxUp) * Mathf.Deg2Rad;
                want = flat * Mathf.Cos(p) + up * Mathf.Sin(p);
            }
            // 2) not too far from the chest
            if (chest != null)
            {
                Vector3 cf = chest.rotation * chestFaceLocal;
                float a = Vector3.Angle(cf, want);
                if (a > maxFromChest) want = Vector3.Slerp(cf, want, maxFromChest / a);
            }
            if (Vector3.Angle(face, want) > 0.1f) head.rotation = Quaternion.FromToRotation(face, want) * head.rotation;
        }
    }
}
