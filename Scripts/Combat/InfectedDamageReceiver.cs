using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Utilities;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// ParadiZe (Claude 2026-11-18). Lets infected hurt a Malbers character (Fran, players, NPCs).
    /// InfectedBehavior deals damage with SendMessage("ApplyDamage", float) and then raises
    /// InfectedBehavior.AttackLanded (victim, damage, attacker). Malbers characters have no ApplyDamage method,
    /// so without this the hits did nothing. This component catches both, merges them per frame, and passes the
    /// damage to the character's MDamageable on the Health stat, so the normal Malbers hit reaction, Health UI and
    /// Death state all run. Put it on the same object as MAnimal / MDamageable (the one with the Animator).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Infected Damage Receiver")]
    [DisallowMultipleComponent]
    public class InfectedDamageReceiver : MonoBehaviour
    {
        [Tooltip("The character's root MDamageable (auto-found on this object).")]
        public MDamageable damageable;
        [Tooltip("Stat the infected damage comes off (Malbers 'Health' StatID).")]
        public StatID healthStat;
        [Tooltip("Scales every infected hit on this character.")]
        public float damageMultiplier = 1f;
        [Tooltip("Play the MDamageable damage reaction (Damage mode) on each hit.")]
        public bool react = true;
        public bool debugLog;

        [Header("This character's melee hitting infected")]
        [Tooltip("Fists, kicks and melee weapons also hit the infected's body capsule (Infected layers), not only its thin " +
                 "ragdoll bones. Malbers' shared 'Hit Layer' has no Infected layer, so most swings passed between the bones. " +
                 "Runtime only (per damager, the shared Hit Layer asset is not changed). Several parts hit by one swing still count once.")]
        public bool meleeHitsInfectedBody = true;
        [Tooltip("Layers added to this character's melee hit masks.")]
        public string[] infectedLayerNames = { "Infected" };
        [Tooltip("Radius of the chest-to-strike check that catches infected standing inside the character's reach (0 = off).")]
        public float closeRangeRadius = 0.2f;
        public float closeRangeChestHeight = 1.1f;

        static readonly System.Reflection.FieldInfo s_ProxyLayer =
            typeof(TriggerProxy).GetField("hitLayer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        int infectedMask;
        float nextMeleeScan;

        /// <summary> Total infected damage taken (read only, for tests / UI). </summary>
        public float TotalDamageTaken { get; private set; }
        public int HitsTaken { get; private set; }
        public GameObject LastAttacker { get; private set; }

        float pending;
        GameObject pendingAttacker;

        void Awake()
        {
            if (damageable == null) damageable = GetComponent<MDamageable>();
            if (healthStat == null)
            {
                var stats = GetComponent<Stats>();
                if (stats != null)
                    foreach (var s in stats.stats)
                        if (s != null && s.ID != null && s.ID.name == "Health") { healthStat = s.ID; break; }
            }
            if (damageable == null || healthStat == null)
                Debug.LogWarning($"[InfectedDamageReceiver] {name}: needs an MDamageable and a Health StatID - infected hits will be ignored.", this);
        }

        void OnEnable() => InfectedBehavior.AttackLanded += OnAttackLanded;
        void OnDisable() => InfectedBehavior.AttackLanded -= OnAttackLanded;

        /// <summary> SendMessage target used by InfectedBehavior (and anything else that sends ApplyDamage). </summary>
        public void ApplyDamage(float amount)
        {
            if (amount > 0f) pending += amount;
        }

        void OnAttackLanded(GameObject victim, float amount, InfectedBehavior attacker)
        {
            if (victim != gameObject || attacker == null) return;
            pendingAttacker = attacker.gameObject;
        }

        void Update()
        {
            if (!meleeHitsInfectedBody || Time.time < nextMeleeScan) return;
            nextMeleeScan = Time.time + 0.5f;          // weapons are spawned / swapped at runtime, so keep checking
            WidenMeleeMasks();
        }

        readonly System.Collections.Generic.List<TriggerProxy> meleeProxies = new();
        readonly System.Collections.Generic.List<Collider> meleeColliders = new();
        static readonly Collider[] s_Overlap = new Collider[16];

        /// <summary> Adds the Infected layers to every melee damager (attack triggers + melee weapons) under this character,
        /// and remembers their trigger proxies for the body check in FixedUpdate. </summary>
        public void WidenMeleeMasks()
        {
            if (infectedMask == 0) infectedMask = ParadiZe.AI.Vision.LineOfSight.MaskAllNamed(infectedLayerNames);
            if (infectedMask == 0) return;
            meleeProxies.Clear(); meleeColliders.Clear();
            foreach (var d in GetComponentsInChildren<MDamager>(true))
            {
                if (d == null) continue;
                bool melee = d is MAttackTrigger || d is MalbersAnimations.Weapons.MMelee;
                if (!melee) continue;
                int cur = d.Layer;
                bool widen = (cur & infectedMask) != infectedMask;
                if (widen) d.m_hitLayer = new MalbersAnimations.Scriptables.LayerReference(cur | infectedMask);   // own constant, the shared asset is untouched
                foreach (var proxy in d.GetComponentsInChildren<TriggerProxy>(true))
                {
                    if ((proxy.Layer & infectedMask) != infectedMask)
                        s_ProxyLayer?.SetValue(proxy, new MalbersAnimations.Scriptables.LayerReference(proxy.Layer | infectedMask));   // own constant too
                    var col = proxy.GetComponent<Collider>();
                    if (col != null && !meleeProxies.Contains(proxy)) { meleeProxies.Add(proxy); meleeColliders.Add(col); }
                }
                if (widen && debugLog) Debug.Log($"[InfectedDamageReceiver] {name}: {d.name} now hits Infected layers.", d);
            }
        }

        /// <summary>
        /// Melee triggers are forced onto the Ignore Raycast layer by Malbers, and the physics matrix has Ignore Raycast vs Infected
        /// switched off, so Unity never reports the infected's body capsule. While a strike is live we look for it ourselves and hand
        /// it to the Malbers proxy, which applies the normal hit (damage, reaction, effects) and still counts each body once per swing.
        /// </summary>
        void FixedUpdate()
        {
            if (!meleeHitsInfectedBody || infectedMask == 0) return;
            for (int i = 0; i < meleeProxies.Count; i++)
            {
                var proxy = meleeProxies[i]; var col = meleeColliders[i];
                if (proxy == null || col == null || !proxy.isActiveAndEnabled || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                int n = OverlapOf(col, s_Overlap);
                for (int k = 0; k < n; k++) Feed(proxy, s_Overlap[k]);

                // an infected hugging the character (they don't collide with the Player layer) sits between the body and the
                // fist / blade, so the strike lands past it: also check the line from the chest out to the strike
                if (closeRangeRadius > 0f)
                {
                    Vector3 chest = transform.position + transform.up * closeRangeChestHeight;
                    n = Physics.OverlapCapsuleNonAlloc(chest, col.bounds.center, closeRangeRadius, s_Overlap, infectedMask, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++) Feed(proxy, s_Overlap[k]);
                }
            }
        }

        void Feed(TriggerProxy proxy, Collider other)
        {
            if (other == null || other.isTrigger || other.transform.IsChildOf(transform)) return;
            proxy.OnTriggerEnter(other);                          // TrueConditions + one hit per body per swing are Malbers'
        }

        int OverlapOf(Collider c, Collider[] buffer)
        {
            var t = c.transform;
            switch (c)
            {
                case BoxCollider b:
                    return Physics.OverlapBoxNonAlloc(t.TransformPoint(b.center), Vector3.Scale(b.size * 0.5f, Abs(t.lossyScale)), buffer, t.rotation, infectedMask, QueryTriggerInteraction.Ignore);
                case SphereCollider s:
                    return Physics.OverlapSphereNonAlloc(t.TransformPoint(s.center), s.radius * MaxAbs(t.lossyScale), buffer, infectedMask, QueryTriggerInteraction.Ignore);
                case CapsuleCollider cap:
                {
                    Vector3 axis = cap.direction == 0 ? Vector3.right : cap.direction == 1 ? Vector3.up : Vector3.forward;
                    float r = cap.radius * MaxAbs(t.lossyScale);
                    float half = Mathf.Max(0f, cap.height * 0.5f * Mathf.Abs(Vector3.Scale(axis, t.lossyScale).magnitude) - r);
                    Vector3 c0 = t.TransformPoint(cap.center), dir = t.TransformDirection(axis).normalized;
                    return Physics.OverlapCapsuleNonAlloc(c0 - dir * half, c0 + dir * half, r, buffer, infectedMask, QueryTriggerInteraction.Ignore);
                }
                default:
                    var bb = c.bounds;
                    return Physics.OverlapBoxNonAlloc(bb.center, bb.extents, buffer, Quaternion.identity, infectedMask, QueryTriggerInteraction.Ignore);
            }
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        static float MaxAbs(Vector3 v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));

        void LateUpdate()
        {
            if (pending <= 0f) return;
            float amount = pending * damageMultiplier;
            GameObject attacker = pendingAttacker;
            pending = 0f; pendingAttacker = null;
            if (damageable == null || healthStat == null || !damageable.enabled) return;

            Vector3 dir = attacker != null ? (transform.position - attacker.transform.position) : -transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = -transform.forward;
            dir.Normalize();

            var mod = new StatModifier { ID = healthStat, modify = StatOption.SubstractValue, Value = amount };
            if (react)
                damageable.ReceiveDamage(dir, transform.position + Vector3.up, attacker, mod, false, default, false, null, false);
            else
                mod.ModifyStat(damageable.stats);

            TotalDamageTaken += amount; HitsTaken++; LastAttacker = attacker;
            if (debugLog) Debug.Log($"[InfectedDamageReceiver] {name} took {amount:0.#} from {(attacker ? attacker.name : "?")} (total {TotalDamageTaken:0.#}).", this);
        }
    }
}
