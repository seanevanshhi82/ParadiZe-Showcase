using System.Collections;
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Scriptables;
using UnityEngine;
using UnityEngine.AI;

namespace ParadiZe.Combat
{
    /// <summary>
    /// ParadiZe (Lois 2026-11-18). Lives on the root of a ragdolled character (set up by
    /// Tools > ParadiZe > Infected Ragdoll Setup).
    /// While alive: ragdoll bones stay kinematic and follow the animation; each bone has an MDamageable
    /// (Root = the root MDamageable) so Malbers weapons hit the bones, with a per-bone multiplier (head x2).
    /// Damage: the Malbers "Health" stat on the root Stats is a mirror of InfectedBehavior.Health. Every drop
    /// of that stat is forwarded to InfectedBehavior.TakeDamage (which plays the hit reactions and the death).
    /// Several bones hit by the same attacker within Multi Hit Window only count once (the biggest hit).
    /// Death: InfectedBehavior.OnDied (or, on a character without InfectedBehavior, the Health stat emptying)
    /// turns the ragdoll on: Animator, NavMeshAgent, Malbers animal/AI scripts and the root capsule off,
    /// bones non-kinematic, optional push from the last hit.
    /// </summary>
    [DefaultExecutionOrder(100)]   // after InfectedBehavior.Start rolled its health
    [DisallowMultipleComponent]
    public class RagdollDeathSwitch : MonoBehaviour
    {
        [Header("Ragdoll (filled by the setup tool)")]
        public List<Rigidbody> bones = new();
        [Tooltip("Hips rigidbody (gets the death push if no bone is near the hit).")]
        public Rigidbody hips;

        [Header("Health")]
        [Tooltip("Malbers Stats on this root.")]
        public Stats stats;
        [Tooltip("Stat used for damage (Malbers 'Health' StatID).")]
        public StatID healthStat;
        [Tooltip("Root MDamageable (bones point to it as their Root).")]
        public MDamageable rootDamageable;
        [Tooltip("Forward Malbers damage to InfectedBehavior.TakeDamage and keep the Malbers Health stat in sync with InfectedBehavior.Health.")]
        public bool bridgeToInfectedBehavior = true;
        [Tooltip("Melee only (sword, fists...): hits from the same attacker inside this time count once (the biggest one), so one swing through 3 bones is one hit. Guns are never merged.")]
        public float multiHitWindow = 0.25f;

        [Header("Death")]
        public bool ragdollOnDeath = true;
        [Tooltip("Seconds to wait after death before going ragdoll (0 = at once, >0 lets the start of the death clip play).")]
        public float ragdollDelay = 0f;
        [Header("Head Shot (Claude 2026-11-19)")]
        [Tooltip("A gun bullet that hits the head bone kills at once and plays the Animator 'Head Shot' state.")]
        public bool gunHeadShotKills = true;
        [Tooltip("Seconds of the Head Shot clip before the ragdoll takes over.")]
        public float headShotRagdollDelay = 0.6f;
        [Tooltip("Impulse added at the hit point on death, along the last hit direction.")]
        public float deathPush = 60f;
        [Tooltip("Turn off the root capsule / collider(s) on this object when the ragdoll takes over.")]
        public bool disableRootColliders = true;
        [Tooltip("Behaviours (by type name) turned off on death, anywhere on this character.")]
        public string[] disableTypeNames = { "MAnimal", "MAnimalAIControl", "AIBrain", "MWeaponManager", "MalbersInput" };
        [Tooltip("Extra Behaviours to turn off on death.")]
        public List<Behaviour> extraToDisable = new();

        [Header("State")]
        [SerializeField] private bool isDead;
        [SerializeField] private bool isRagdoll;
        public bool IsDead => isDead;
        public bool IsRagdoll => isRagdoll;

        InfectedBehavior ib;
        MDamageable lastHitBone;
        int lastHitFrame = -1;
        Transform headBone;
        readonly List<MDamageable> boneDamageables = new();
        Stat stat;
        float lastStatValue;
        bool syncing, needsSync;
        GameObject windowAttacker;
        float windowStart = -999f, windowMax;
        readonly List<Collider> rootColliders = new();

        void Awake()
        {
            ib = GetComponent<InfectedBehavior>();
            if (stats == null) stats = GetComponent<Stats>();
            if (rootDamageable == null) rootDamageable = GetComponent<MDamageable>();
            bones.RemoveAll(b => b == null);

            GetComponents(rootColliders);
            rootColliders.RemoveAll(c => c == null || c.isTrigger);

            // bones never collide with this character's own root capsule(s)
            foreach (var b in bones)
                foreach (var bc in b.GetComponents<Collider>())
                    foreach (var rc in rootColliders) Physics.IgnoreCollision(bc, rc, true);

            SetKinematic(true);

            if (ib != null) ib.OnDied.AddListener(OnInfectedDied);

            foreach (var b in bones)
            {
                var d = b.GetComponent<MDamageable>();
                if (d == null) continue;
                boneDamageables.Add(d);
                var captured = d;
                d.events.OnReceivingDamage.AddListener(_ => { lastHitBone = captured; lastHitFrame = Time.frameCount; });
            }
        }

        void OnDestroy()
        {
            if (ib != null) ib.OnDied.RemoveListener(OnInfectedDied);
            if (stat != null) { stat.OnValueChange.RemoveListener(OnStatChanged); stat.OnStatEmpty.RemoveListener(OnStatEmpty); }
        }

        void Start()
        {
            if (stats != null && healthStat != null) stat = stats.Stat_Get(healthStat);
            if (stat != null)
            {
                SyncStatFromInfected();
                lastStatValue = stat.Value;
                stat.OnValueChange.AddListener(OnStatChanged);
                stat.OnStatEmpty.AddListener(OnStatEmpty);
            }
            else if (stats != null)
                Debug.LogWarning($"[RagdollDeathSwitch] {name}: no '{(healthStat ? healthStat.name : "Health")}' stat on Stats - Malbers weapons can't damage it.", this);
        }

        void LateUpdate()
        {
            if (stat == null || ib == null || !bridgeToInfectedBehavior) return;
            // keep the Malbers stat a mirror of InfectedBehavior (feeding heals, new health on turning...)
            if (needsSync || !Mathf.Approximately(stat.Value, Mathf.Max(0f, ib.Health)) || !Mathf.Approximately(stat.MaxValue, Mathf.Max(1f, ib.StartingHealth)))
                SyncStatFromInfected();
            if (isRagdoll && !ib.IsDead && !ib.IsCorpse) { isRagdoll = false; isDead = false; }  // turned (InfectedBehavior put the bones back to kinematic)
        }

        void SyncStatFromInfected()
        {
            needsSync = false;
            if (stat == null || ib == null || !bridgeToInfectedBehavior) return;
            syncing = true;
            try
            {
                float max = Mathf.Max(1f, ib.StartingHealth > 0f ? ib.StartingHealth : ib.MaxHealth);
                if (!Mathf.Approximately(stat.MaxValue, max)) stat.MaxValue = max;
                stat.Value = Mathf.Clamp(ib.IsDead ? 0f : ib.Health, 0f, max);
                lastStatValue = stat.Value;
            }
            finally { syncing = false; }
        }

        void OnStatChanged(float newValue)
        {
            if (syncing) return;
            float delta = lastStatValue - newValue;
            lastStatValue = newValue;
            if (delta <= 0f || ib == null || !bridgeToInfectedBehavior) return;
            if (ib.IsDead || ib.IsCorpse) { needsSync = true; return; }

            GameObject attacker = rootDamageable != null ? rootDamageable.Damager : null;
            bool melee = IsMeleeAttacker(attacker);
            if (melee && attacker == windowAttacker && Time.time - windowStart <= multiHitWindow)
            {
                float extra = delta - windowMax;          // only the part bigger than what this swing already did
                windowMax = Mathf.Max(windowMax, delta);
                needsSync = true;
                if (extra <= 0f) return;
                delta = extra;
            }
            else { windowAttacker = attacker; windowStart = Time.time; windowMax = delta; }

            Vector3 src = transform.position + transform.forward;
            if (attacker != null) src = attacker.transform.position;
            else if (lastHitBone != null && lastHitBone.HitDirection.sqrMagnitude > 0.0001f) src = lastHitBone.HitPosition - lastHitBone.HitDirection.normalized;
            if (!melee && gunHeadShotKills && IsHeadBoneHit())
            {
                float mult = lastHitBone.Default.Multiplier; if (mult <= 0.01f) mult = 1f;
                Vector3 toShooter = src - transform.position; toShooter.y = 0f;
                bool behind = toShooter.sqrMagnitude > 0.0001f && Vector3.Dot(transform.forward, toShooter) < 0f;   // shooter behind its facing
                ib.HeadShot(src, attacker, delta / mult, behind);
                needsSync = true; return;
            }
            ib.TakeDamage(delta, src, 0f, attacker);
            needsSync = true;
        }

        /// <summary> (Claude 2026-11-19) The hit this frame landed on the head bone (or a bone under it). </summary>
        bool IsHeadBoneHit()
        {
            if (lastHitBone == null || Time.frameCount - lastHitFrame > 1) return false;
            if (headBone == null)
            {
                var anim = GetComponentInChildren<Animator>();
                if (anim != null && anim.isHuman) headBone = anim.GetBoneTransform(HumanBodyBones.Head);
                if (headBone == null) foreach (var b in bones) if (b != null && b.name.ToLowerInvariant().Contains("head")) { headBone = b.transform; break; }
            }
            if (headBone == null) return false;
            var t = lastHitBone.transform;
            return t == headBone || t.IsChildOf(headBone);
        }

        static bool IsMeleeAttacker(GameObject attacker)
        {
            if (attacker == null) return true;
            var wm = attacker.GetComponentInParent<MWeaponManager>();
            if (wm == null) return true;                      // not a Malbers weapon user: treat as melee
            var w = wm.Weapon;
            return w == null || w is MalbersAnimations.Weapons.MMelee;   // unarmed (fists) or a melee weapon
        }

        void OnStatEmpty()
        {
            if (ib != null && bridgeToInfectedBehavior) return;   // InfectedBehavior decides death
            Die();
        }

        void OnInfectedDied() => Die();

        /// <summary>Kill switch: call from any death code.</summary>
        public void Die()
        {
            if (isDead) return;
            isDead = true;
            if (!ragdollOnDeath) return;
            float delay = ib != null && ib.DiedFromHeadShot ? Mathf.Max(ragdollDelay, headShotRagdollDelay) : ragdollDelay;
            if (delay > 0f) StartCoroutine(RagdollLater(delay));
            else GoRagdoll();
        }

        IEnumerator RagdollLater(float delay)
        {
            yield return new WaitForSeconds(delay);
            GoRagdoll();
        }

        [ContextMenu("Go Ragdoll (test)")]
        public void GoRagdoll()
        {
            if (isRagdoll) return;
            isRagdoll = true; isDead = true;

            foreach (var a in GetComponentsInChildren<Animator>()) a.enabled = false;
            var agent = GetComponent<NavMeshAgent>(); if (agent != null) agent.enabled = false;

            foreach (var mb in GetComponentsInChildren<Behaviour>())
            {
                if (mb == null || mb == this) continue;
                string tn = mb.GetType().Name;
                foreach (var n in disableTypeNames) if (tn == n) { mb.enabled = false; break; }
            }
            foreach (var b in extraToDisable) if (b != null) b.enabled = false;

            var rootBody = GetComponent<Rigidbody>();
            if (rootBody != null && !bones.Contains(rootBody)) { rootBody.linearVelocity = Vector3.zero; rootBody.isKinematic = true; }
            if (disableRootColliders) foreach (var c in rootColliders) if (c != null) c.enabled = false;

            SetKinematic(false);

            // push from the last hit
            var hitSrc = lastHitBone != null ? lastHitBone : rootDamageable;
            if (deathPush > 0f && hitSrc != null && hitSrc.HitDirection.sqrMagnitude > 0.0001f)
            {
                Vector3 p = hitSrc == rootDamageable && hips != null ? hips.worldCenterOfMass : hitSrc.HitPosition;
                Rigidbody best = hips; float bestD = float.MaxValue;
                foreach (var b in bones)
                {
                    float d = (b.worldCenterOfMass - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = b; }
                }
                if (best != null) best.AddForceAtPosition(hitSrc.HitDirection.normalized * deathPush, p, ForceMode.Impulse);
            }
        }

        public void SetKinematic(bool kinematic)
        {
            foreach (var b in bones)
            {
                if (b == null) continue;
                b.isKinematic = kinematic;
                b.interpolation = kinematic ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
                b.collisionDetectionMode = kinematic ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousSpeculative;
                if (!kinematic) b.WakeUp();
            }
        }
    }
}
