// 2026-12-08 (Claude): keeps Final IK foot grounding from fighting the rest of the game.
// Added by Tools > Final IK > Add Feet Grounding (FinalIKGroundingSetup.cs) next to the Grounder + IK.
//  - Animator off (ragdoll / RagdollDeathSwitch / death) -> IK switched off at once (else IK snaps the ragdoll bones).
//  - MAnimal not grounded or not in Idle/Locomotion (ladder, climb, jump, fall, swim, death...) -> grounding fades out.
//    (Malbers' own "Ladder" IK set drives the feet on ladders; Final IK runs later and would win.)
//  - No MAnimal (Infected): a short sphere cast down decides "grounded".
//  - Farther than cullDistance from the main camera -> IK off (saves CPU in hordes).
// When the weight reaches 0 the Grounder and IK components are disabled, so they cost nothing.
using UnityEngine;
using RootMotion;
using RootMotion.FinalIK;
using MalbersAnimations.Controller;

[DisallowMultipleComponent]
public class FinalIKGroundingBridge : MonoBehaviour
{
    public Grounder grounder;
    public SolverManager ik;           // FullBodyBipedIK or BipedIK
    public Animator animator;
    public MAnimal animal;             // optional

    [Tooltip("Grounding weight when everything allows it.")]
    [Range(0f, 1f)] public float maxWeight = 1f;
    [Tooltip("Weight change per second when fading in/out.")]
    public float fadeSpeed = 4f;
    [Tooltip("Malbers state IDs where feet are grounded (0 Idle, 1 Locomotion). Anything else fades grounding out.")]
    public int[] groundedStateIDs = { 0, 1 };
    [Tooltip("No IK beyond this distance from the main camera (0 = never cull).")]
    public float cullDistance = 40f;

    Camera cam;
    float camRefresh;

    void Reset() => FindRefs();

    void Awake()
    {
        FindRefs();
        if (grounder != null) grounder.weight = 0f;
    }

    void FindRefs()
    {
        if (grounder == null) grounder = GetComponent<Grounder>();
        if (ik == null) { var fb = GetComponent<FullBodyBipedIK>(); ik = fb != null ? (SolverManager)fb : GetComponent<BipedIK>(); }
        if (animator == null) animator = GetComponent<Animator>();
        if (animal == null) animal = GetComponentInParent<MAnimal>();
    }

    void Update()
    {
        if (grounder == null || ik == null) return;

        // Ragdoll / death: cut immediately.
        if (animator == null || !animator.isActiveAndEnabled)
        {
            grounder.weight = 0f;
            SetIKEnabled(false);
            return;
        }

        float target = WantsGrounding() ? maxWeight : 0f;
        float w = Mathf.MoveTowards(grounder.weight, target, fadeSpeed * Time.deltaTime);
        grounder.weight = w;
        SetIKEnabled(w > 0f || target > 0f);
    }

    bool WantsGrounding()
    {
        if (cullDistance > 0f)
        {
            if (cam == null || Time.time > camRefresh) { cam = Camera.main; camRefresh = Time.time + 2f; }
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > cullDistance * cullDistance) return false;
        }

        if (animal != null)
        {
            if (!animal.Grounded) return false;
            var id = animal.ActiveStateID;
            if (id == null) return true;
            for (int i = 0; i < groundedStateIDs.Length; i++) if (groundedStateIDs[i] == id.ID) return true;
            return false;
        }

        // No Malbers controller: is there ground just under the feet?
        float step = Mathf.Max(0.1f, grounder.solver.maxStep);
        Vector3 up = transform.up;
        return Physics.SphereCast(transform.position + up * step, 0.1f, -up, out _, step * 2.5f,
                                  grounder.solver.layers, QueryTriggerInteraction.Ignore);
    }

    void SetIKEnabled(bool on)
    {
        if (grounder.enabled != on) grounder.enabled = on;
        if (ik.enabled != on) ik.enabled = on;
    }
}
