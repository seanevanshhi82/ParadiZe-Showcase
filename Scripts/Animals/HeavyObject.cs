// HeavyObject (Claude 2026-11-29, lean ParadiZe port of the ZTopia HeavyObject from the Salvage zip).
// ZTopia's version let survivors push / carry / tip props through its carry and interaction systems, which ParadiZe doesn't have.
// This keeps the saved settings and sets the prop's physics up from them (mass, friction, physics material, rest-then-sleep),
// so it behaves as a heavy physics object. Carrying / pushing by survivors = to do when ParadiZe gets a carry system.
using UnityEngine;

namespace ParadiZe.Animals
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/World/Heavy Object")]
    public class HeavyObject : MonoBehaviour
    {
        public int kind = 0;
        public float massKg = 20f;
        public bool carriable = true;
        public bool tipsOver = false;
        public int requiredPushers = 1;
        public float maxPushSpeed = 1.3f;
        [Range(0f, 1f)] public float friction = 0.55f;
        public PhysicsMaterial physicsMaterial;
        [Tooltip("Seconds of resting before the body sleeps (stops jittering).")]
        public float restBeforeLock = 0.5f;
        public float restLinearSpeed = 0.15f;
        public float restAngularSpeed = 0.2f;

        Rigidbody rb; float restFor;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (rb != null) rb.mass = Mathf.Max(0.1f, massKg);
            if (physicsMaterial == null)
            {
                physicsMaterial = new PhysicsMaterial(name + " (Heavy)") { dynamicFriction = friction, staticFriction = friction };
            }
            foreach (var c in GetComponentsInChildren<Collider>())
                if (!c.isTrigger && c.sharedMaterial == null) c.sharedMaterial = physicsMaterial;
        }

        void FixedUpdate()
        {
            if (rb == null || rb.isKinematic || rb.IsSleeping()) return;
            if (rb.linearVelocity.magnitude < restLinearSpeed && rb.angularVelocity.magnitude < restAngularSpeed)
            {
                restFor += Time.fixedDeltaTime;
                if (restFor >= restBeforeLock) { rb.Sleep(); restFor = 0f; }
            }
            else restFor = 0f;
        }
    }
}
