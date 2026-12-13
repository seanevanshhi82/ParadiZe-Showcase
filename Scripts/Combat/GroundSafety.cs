using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-27, Sean: Fran clipped through the floor when hit mid-swing.) Safety net for Malbers characters: if the feet
    /// end up more than Max Sink below the ground right under them for a couple of physics steps, put them back on top and stop the
    /// fall. Does nothing while climbing, on a ladder, swimming, ledge-grabbing or wall-running.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Ground Safety")]
    [DefaultExecutionOrder(1000)]
    public class GroundSafety : MonoBehaviour
    {
        [Tooltip("Empty = the Malbers Animal's Ground Layer.")]
        public LayerMask groundLayers;
        [Tooltip("How far (m) the feet may sit under the ground before they are pushed back up.")]
        public float maxSink = 0.12f;
        [Tooltip("Ray starts this high above the feet (finds the floor after sinking up to this far).")]
        public float probeHeight = 1.4f;
        public bool debugLog = true;

        MAnimal animal;
        Rigidbody rb;
        int sunkSteps;

        void Awake()
        {
            animal = GetComponent<MAnimal>();
            rb = GetComponent<Rigidbody>();
            if (groundLayers.value == 0 && animal != null) groundLayers = animal.GroundLayer;
            if (groundLayers.value == 0) groundLayers = 1;
        }

        bool Skip()
        {
            if (animal == null) return false;
            var s = animal.ActiveState;
            return s is Climb || s is MalbersAnimations.Ladder || s is WallRunVertical || s is Swim || s is SwimUnderwater || s is LedgeGrab || s is WallRun;
        }

        void FixedUpdate()
        {
            if (Skip()) { sunkSteps = 0; return; }
            Vector3 feet = rb != null ? rb.position : transform.position;
            if (!Physics.Raycast(feet + Vector3.up * probeHeight, Vector3.down, out var hit, probeHeight + 0.5f, groundLayers, QueryTriggerInteraction.Ignore)
                || hit.collider.transform.IsChildOf(transform)) { sunkSteps = 0; return; }
            float sink = hit.point.y - feet.y;
            if (sink <= maxSink) { sunkSteps = 0; return; }
            if (++sunkSteps < 2) return;
            Vector3 fixedPos = new Vector3(feet.x, hit.point.y, feet.z);
            if (rb != null)
            {
                rb.position = fixedPos;
                var v = rb.linearVelocity; if (v.y < 0f) { v.y = 0f; rb.linearVelocity = v; }
            }
            transform.position = fixedPos;
            sunkSteps = 0;
            if (debugLog) Debug.Log($"[GroundSafety] {name} was {sink:0.00} m under '{hit.collider.name}', put back on top (state {(animal != null && animal.ActiveState != null ? animal.ActiveState.GetType().Name : "?")}).", this);
        }
    }
}
