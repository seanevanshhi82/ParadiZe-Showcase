using Ignis;
using MalbersAnimations;
using UnityEngine;
using UnityEngine.Events;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Sarge 2026-11-24 (Sean t934u). Hooks Ignis fire into our health path.
    /// Standing in a fire volume (IInteractWithFire) or burning on a FlammableObject deals
    /// damage per second, without a hit reaction so a burning infected can keep chasing.
    /// Infected use InfectedBehavior; survivors use the Malbers Health stat.
    /// UnityEvents are for later sound / VFX / animation hooks.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Fire Damage")]
    [DisallowMultipleComponent]
    public class FireDamage : MonoBehaviour, IInteractWithFire
    {
        [Tooltip("Damage dealt each second while standing in fire or burning.")]
        public float damagePerSecond = 10f;
        [Tooltip("Log to the Console when this takes fire damage and what fire it came from.")]
        public bool debugLog = true;
        [Tooltip("Flames shown on the body while taking fire damage (skipped while it is burning: Fire Visuals shows that). Empty = built-in particle flames.")]
        public GameObject fireVisual;
        public float fireVisualScale = 0.6f;

        [Header("Hooks")]
        public UnityEvent onEnteredFire;
        public UnityEvent onExitedFire;
        public UnityEvent onIgnited;
        public UnityEvent onExtinguished;
        public UnityEvent<float> onFireDamage;

        public bool IsInFire => inFire;
        public bool IsBurning => (flam != null && flam.onFire && !flam.hasBurnedOut()) || Time.time < burnUntil;

        // (Claude 2026-12-01) timed burn for things with no FlammableObject (survivors), e.g. hit by a flaming arrow
        float burnUntil = -1f;
        /// <summary> Set this on fire. Uses Ignis when it has a FlammableObject, else burns (damage + flames) for 'seconds'. </summary>
        public void Ignite(float seconds, GameObject source = null)
        {
            if (source != null) lastFireSource = source;
            if (flam != null) { flam.TryToSetOnFireIgniteProgressIncrease(transform.position, flam.ignitionTime + 1f); if (flam.onFire) return; }
            burnUntil = Mathf.Max(burnUntil, Time.time + seconds);
        }

        FlammableObject flam;
        InfectedBehavior infected;
        Stat health;
        bool inFire;
        bool inFirePulse;
        bool wasBurning;
        GameObject lastFireSource;

        void Awake()
        {
            flam = GetComponent<FlammableObject>();
            infected = GetComponent<InfectedBehavior>();
            var stats = GetComponent<Stats>();
            if (stats != null) health = stats.Stat_Get("Health");
        }

        public void OnCollisionWithFire(GameObject burningObject)
        {
            lastFireSource = burningObject;
            inFirePulse = true;
            if (inFire) return;
            inFire = true;
            if (debugLog) Debug.Log($"[FireDamage] {name} is IN FIRE from '{(burningObject != null ? burningObject.name : "?")}' at {(burningObject != null ? burningObject.transform.position : Vector3.zero)}", burningObject);   // (Claude 2026-11-27)
            onEnteredFire.Invoke();
        }

        void FixedUpdate()
        {
            bool igBurning = flam != null && flam.onFire && !flam.hasBurnedOut();
            bool timed = Time.time < burnUntil;
            bool burning = igBurning || timed;
            if (burning && !wasBurning) { if (debugLog) Debug.Log($"[FireDamage] {name} CAUGHT FIRE", this); onIgnited.Invoke(); }
            if (!burning && wasBurning) onExtinguished.Invoke();
            wasBurning = burning;

            if (inFire && !inFirePulse)
            {
                inFire = false;
                onExitedFire.Invoke();
            }
            inFirePulse = false;

            if (damagePerSecond <= 0f) return;
            UpdateVisual((inFire && !igBurning) || timed);   // Ignis burning: FireVisuals shows that
            if (!inFire && !burning) return;
            Apply(damagePerSecond * Time.fixedDeltaTime);
        }

        // (Claude 2026-11-27) visible flames while standing in fire
        GameObject visual;
        float visualOffAt;
        void UpdateVisual(bool on)
        {
            if (on) visualOffAt = Time.time + 0.6f;
            bool want = Time.time < visualOffAt;
            if (want && visual == null)
            {
                if (fireVisual != null)
                {
                    var anim = GetComponentInChildren<Animator>();
                    Transform at = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : transform;
                    if (at == null) at = transform;
                    visual = Instantiate(fireVisual, at.position, Quaternion.identity, at);
                    visual.transform.localScale = Vector3.one * fireVisualScale / Mathf.Max(0.001f, at.lossyScale.x);
                }
                else
                {   // plain particle flames over the body (FireVisuals), shorter than the body so it reads as legs / torso burning
                    Bounds b = new Bounds(transform.position + Vector3.up * 0.9f, new Vector3(0.5f, 1.8f, 0.4f));
                    foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>()) { b = r.bounds; break; }
                    b.size = new Vector3(Mathf.Min(b.size.x, 0.7f), b.size.y * 0.8f, Mathf.Min(b.size.z, 0.7f)) * fireVisualScale / 0.6f;
                    visual = FireVisuals.Make(transform, b, true);
                }
                visual.name = "Fire Damage Flames";
            }
            else if (!want && visual != null) { FireVisuals.Stop(visual); visual = null; }
        }

        void OnDisable() { if (visual != null) Destroy(visual); visual = null; }

        void Apply(float amount)
        {
            if (amount <= 0f) return;
            Vector3 src = lastFireSource != null ? lastFireSource.transform.position : transform.position;
            if (infected != null)
            {
                if (infected.IsDead || infected.IsCorpse) return;
                infected.TakeDamage(amount, src, 0f, lastFireSource, false);
            }
            else if (health != null)
            {
                if (health.Value <= health.MinValue) return;
                health.Value = Mathf.Max(health.MinValue, health.Value - amount);
            }
            else return;

            onFireDamage.Invoke(amount);
        }
    }
}