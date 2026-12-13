using System.Collections;
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Arrow Rain bow skill (reusable, player or AI).
    ///
    /// Player flow (default bindings, all Malbers Inputs actions, nothing new needed in the input asset):
    ///  1. Bow drawn (RangedWeaponType 7), skill off cooldown: hold LB (Action3) + RB (Action4) together for
    ///     <see cref="startHoldTime"/> seconds -> the skill starts (animator: ArrowRain trigger, ArrowRainActive true).
    ///  2. In the skill: RT (Action1) releases immediately, or press and hold LT (Action2) to hold the draw
    ///     (ArrowRainHold true) and release LT to fire. <see cref="maxHoldTime"/> auto-releases.
    ///  3. Release: ArrowRainRelease trigger; after <see cref="releaseDelay"/> the volley shoots
    ///     <see cref="arrowCount"/> arrows up, then after <see cref="volleyDelay"/> they fall on random points
    ///     inside <see cref="radius"/> around the target with <see cref="damageMultiplier"/> times the bow's max damage.
    ///  4. Cooldown <see cref="cooldown"/> seconds starts at release. Holstering / swapping cancels (no cooldown).
    /// While the skill runs, V6WeaponManager.BlockAttacks / BlockAim stop Malbers firing or aiming the bow with
    /// the same RT / LT presses. Code / AI can call <see cref="TryStart"/>, <see cref="Release"/>, <see cref="Cancel"/>.
    /// The arrows are the bow's own projectile (MShootable.Projectile) unless <see cref="arrowPrefab"/> is set.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Arrow Rain Skill")]
    public class ArrowRainSkill : MonoBehaviour
    {
        public enum Phase { Ready, Active, Holding, Releasing, Cooldown }

        [Header("References (empty = search this character)")]
        public MWeaponManager weaponManager;
        public V6RangedAnimatorBridge bridge;
        public DirectionalTargetSelector targetSelector;

        [Header("Input (Malbers Inputs actions)")]
        [Tooltip("LB. Held together with Start Right for Start Hold Time to begin the skill.")]
        public InputActionReference startLeft;
        [Tooltip("RB.")]
        public InputActionReference startRight;
        [Tooltip("RT: release the volley right away.")]
        public InputActionReference releaseAction;
        [Tooltip("LT: hold to keep the draw, release to fire.")]
        public InputActionReference holdAction;
        [Min(0f)] public float startHoldTime = 2f;
        [Tooltip("Enable the referenced actions on enable (Malbers normally does this already).")]
        public bool enableActions = true;

        [Header("Rules")]
        [Tooltip("Only usable while a v6 bow (RangedWeaponType 7) is drawn.")]
        public bool requireBow = true;
        [Tooltip("Seconds the skill can be held before it auto-releases.")]
        [Min(0.1f)] public float maxHoldTime = 4f;
        [Tooltip("Ignore RT for this long after the skill starts, so the start doesn't release by accident.")]
        [Min(0f)] public float inputGrace = 0.15f;
        [Min(0f)] public float cooldown = 15f;

        [Header("Volley")]
        [Min(1)] public int arrowCount = 5;
        [Min(0f)] public float radius = 5f;
        [Tooltip("Multiplier on the bow's MAX damage for each falling arrow (extra velocity).")]
        [Min(0f)] public float damageMultiplier = 2f;
        [Tooltip("Arrow prefab. Empty = the drawn bow's projectile.")]
        public GameObject arrowPrefab;
        [Tooltip("Seconds from the release trigger until the arrows leave the bow (match the release clip).")]
        [Min(0f)] public float releaseDelay = 0.25f;
        [Tooltip("Speed of the cosmetic arrows going up.")]
        [Min(1f)] public float launchSpeed = 35f;
        [Tooltip("Seconds the cosmetic arrows fly up before they disappear.")]
        [Min(0.05f)] public float riseTime = 0.6f;
        [Tooltip("Seconds between the launch and the first falling arrow.")]
        [Min(0f)] public float volleyDelay = 0.6f;
        [Tooltip("Seconds between falling arrows.")]
        [Min(0f)] public float dropInterval = 0.08f;
        [Tooltip("Height above the impact point the falling arrows spawn at.")]
        [Min(1f)] public float dropHeight = 25f;
        [Tooltip("Falling speed (m/s).")]
        [Min(1f)] public float dropSpeed = 40f;
        [Tooltip("Sideways offset of the falling arrows' spawn so they come in at an angle (m).")]
        [Min(0f)] public float dropSlant = 4f;
        [Tooltip("No target: aim this far in front of the character.")]
        [Min(0f)] public float fallbackDistance = 10f;
        [Tooltip("Snap the impact centre to the ground with a downward ray.")]
        public bool snapToGround = true;
        public LayerMask groundLayers = 1;
        [Tooltip("Safety destroy for arrows (Malbers projectiles without a pool never return).")]
        [Min(1f)] public float arrowLifetime = 10f;

        [Header("Animator (AC Human v6)")]
        public string startTrigger = "ArrowRain";
        public string activeBool = "ArrowRainActive";
        public string holdBool = "ArrowRainHold";
        public string releaseTrigger = "ArrowRainRelease";

        [Header("Events")]
        public UnityEvent OnSkillStarted = new UnityEvent();
        public UnityEvent<Vector3> OnVolleyReleased = new UnityEvent<Vector3>();
        public UnityEvent OnSkillCancelled = new UnityEvent();
        public UnityEvent OnCooldownReady = new UnityEvent();

        public bool debug;

        public Phase CurrentPhase { get; private set; } = Phase.Ready;
        public float CooldownRemaining { get; private set; }
        public bool IsReady => CurrentPhase == Phase.Ready;
        /// <summary>0..1 progress of the LB+RB start hold.</summary>
        public float StartProgress => startHoldTime <= 0f ? 0f : Mathf.Clamp01(startHeld / startHoldTime);

        private float startHeld, phaseTime;
        private Coroutine volley;
        private readonly List<GameObject> cosmetic = new List<GameObject>();

        private V6WeaponManager V6 => weaponManager as V6WeaponManager;

        private void Awake()
        {
            if (weaponManager == null) weaponManager = GetComponentInParent<MWeaponManager>();
            if (weaponManager == null) weaponManager = GetComponentInChildren<MWeaponManager>();
            if (bridge == null) bridge = GetComponentInParent<V6RangedAnimatorBridge>();
            if (bridge == null) bridge = GetComponentInChildren<V6RangedAnimatorBridge>();
            if (targetSelector == null) targetSelector = GetComponentInParent<DirectionalTargetSelector>();
            if (targetSelector == null) targetSelector = GetComponentInChildren<DirectionalTargetSelector>();
        }

        private void OnEnable()
        {
            if (!enableActions) return;
            foreach (var r in new[] { startLeft, startRight, releaseAction, holdAction })
                if (r != null && r.action != null) r.action.Enable();
        }

        private void OnDisable()
        {
            if (CurrentPhase == Phase.Active || CurrentPhase == Phase.Holding || CurrentPhase == Phase.Releasing) EndSkill(false);
        }

        // ---------------------------------------------------------------- conditions

        /// <summary>The drawn weapon (bow) if it is a Malbers shootable.</summary>
        public MShootable Bow => weaponManager != null ? weaponManager.Weapon as MShootable : null;

        public bool CanUse
        {
            get
            {
                if (weaponManager == null || Bow == null) return false;
                if (!requireBow) return true;
                return bridge != null && bridge.Drawn && bridge.CurrentType == (int)V6RangedType.Bow;
            }
        }

        // ---------------------------------------------------------------- update

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            phaseTime += Time.deltaTime;

            switch (CurrentPhase)
            {
                case Phase.Cooldown:
                    CooldownRemaining -= Time.deltaTime;
                    if (CooldownRemaining <= 0f)
                    {
                        CooldownRemaining = 0f;
                        SetPhase(Phase.Ready);
                        OnCooldownReady.Invoke();
                    }
                    break;

                case Phase.Ready:
                    if (Pressed(startLeft) && Pressed(startRight) && CanUse)
                    {
                        startHeld += Time.deltaTime;
                        if (startHeld >= startHoldTime) { startHeld = 0f; TryStart(); }
                    }
                    else startHeld = 0f;
                    break;

                case Phase.Active:
                    if (!CanUse) { Cancel(); break; }
                    if (phaseTime >= inputGrace && PressedThisFrame(releaseAction)) { Release(); break; }
                    if (PressedThisFrame(holdAction) || (phaseTime >= inputGrace && Pressed(holdAction)))
                    {
                        SetPhase(Phase.Holding);
                        Anim_Bool(holdBool, true);
                        break;
                    }
                    if (phaseTime >= maxHoldTime) Release();
                    break;

                case Phase.Holding:
                    if (!CanUse) { Cancel(); break; }
                    if (!Pressed(holdAction) || PressedThisFrame(releaseAction) || phaseTime >= maxHoldTime) Release();
                    break;

                case Phase.Releasing:
                    if (!CanUse && volley == null) EndSkill(false);
                    break;
            }
        }

        // ---------------------------------------------------------------- public API

        /// <summary>Start the skill now (no LB+RB hold). False if on cooldown / no bow.</summary>
        public bool TryStart()
        {
            if (CurrentPhase != Phase.Ready || !CanUse) return false;
            SetPhase(Phase.Active);
            if (V6 != null)
            {
                weaponManager.MainAttackReleased(); // drop any held shot first
                V6.BlockAttacks = true;
                V6.BlockAim = true;
            }
            if (weaponManager.Aim) weaponManager.Aim_Set(false);
            if (bridge != null) bridge.Suspended = true;
            Anim_Bool(activeBool, true);
            Anim_Bool(holdBool, false);
            Anim_Trigger(startTrigger);
            OnSkillStarted.Invoke();
            Log("Start");
            return true;
        }

        /// <summary>Fire the volley (from Active or Holding).</summary>
        public void Release()
        {
            if (CurrentPhase != Phase.Active && CurrentPhase != Phase.Holding) return;
            bool wasHolding = CurrentPhase == Phase.Holding;
            SetPhase(Phase.Releasing);
            Anim_Bool(holdBool, wasHolding); // stays true for a held release (Loop -> Enhance); cleared when the skill ends
            Anim_Trigger(releaseTrigger);
            CooldownRemaining = cooldown;
            if (volley != null) StopCoroutine(volley);
            volley = StartCoroutine(VolleyRoutine());
            Log("Release");
        }

        /// <summary>Abort without firing and without cooldown.</summary>
        public void Cancel()
        {
            if (CurrentPhase != Phase.Active && CurrentPhase != Phase.Holding) return;
            Log("Cancel");
            EndSkill(false);
            OnSkillCancelled.Invoke();
        }

        /// <summary>Clear the cooldown (debug / pickups).</summary>
        public void ResetCooldown()
        {
            CooldownRemaining = 0f;
            if (CurrentPhase == Phase.Cooldown) { SetPhase(Phase.Ready); OnCooldownReady.Invoke(); }
        }

        // ---------------------------------------------------------------- volley

        private IEnumerator VolleyRoutine()
        {
            var bow = Bow;
            var prefab = arrowPrefab != null ? arrowPrefab : (bow != null ? bow.Projectile : null);
            var ownerGo = weaponManager != null ? weaponManager.gameObject : gameObject;

            if (releaseDelay > 0f) yield return new WaitForSeconds(releaseDelay);

            Vector3 origin = LaunchOrigin(bow);
            Vector3 center = TargetCenter();
            OnVolleyReleased.Invoke(center);

            // 1. cosmetic arrows up
            if (prefab != null)
                for (int i = 0; i < arrowCount; i++)
                {
                    var up = (Vector3.up * 3f + (center - origin).normalized + Random.insideUnitSphere * 0.25f).normalized;
                    StartCoroutine(Rise(SpawnCosmetic(prefab, origin, up), up));
                }

            if (volleyDelay > 0f) yield return new WaitForSeconds(volleyDelay);

            // the skill animation is done once the arrows are up; give the controls back
            EndSkill(true);

            // 2. damaging arrows down (target refreshed: it may have moved)
            center = TargetCenter(center);
            for (int i = 0; i < arrowCount; i++)
            {
                var r = Random.insideUnitCircle * radius;
                var impact = center + new Vector3(r.x, 0f, r.y);
                var side = Random.insideUnitCircle.normalized * dropSlant;
                var spawn = impact + Vector3.up * dropHeight + new Vector3(side.x, 0f, side.y);
                var vel = (impact - spawn).normalized * dropSpeed;
                if (prefab != null) SpawnFalling(prefab, bow, ownerGo, spawn, vel);
                if (dropInterval > 0f) yield return new WaitForSeconds(dropInterval);
            }
            volley = null;
        }

        private Vector3 LaunchOrigin(MShootable bow)
        {
            if (bow != null)
            {
                if (bow.ProjectileParent != null) return bow.ProjectileParent.position;
                if (bow.AimOrigin != null) return bow.AimOrigin.position;
            }
            var t = weaponManager != null ? weaponManager.transform : transform;
            return t.position + Vector3.up * 1.6f;
        }

        /// <summary>Impact centre: locked target, then Malbers aim target, then in front of the character.</summary>
        public Vector3 TargetCenter(Vector3? fallback = null)
        {
            Transform t = null;
            if (targetSelector != null) t = targetSelector.CurrentTarget != null ? targetSelector.CurrentTarget : targetSelector.CurrentAimPoint;
            if (t == null && weaponManager != null && weaponManager.Aimer != null) t = weaponManager.Aimer.AimTarget;

            Vector3 p;
            if (t != null) p = t.position;
            else if (fallback.HasValue) p = fallback.Value;
            else
            {
                var o = weaponManager != null ? weaponManager.transform : transform;
                p = o.position + o.forward * fallbackDistance;
            }

            if (snapToGround && Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 50f, groundLayers, QueryTriggerInteraction.Ignore))
                p = hit.point;
            return p;
        }

        private GameObject SpawnCosmetic(GameObject prefab, Vector3 pos, Vector3 dir)
        {
            var go = Instantiate(prefab, pos, Quaternion.LookRotation(dir));
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>()) if (mb is IProjectile) mb.enabled = false;
            go.SetActive(true);
            cosmetic.Add(go);
            return go;
        }

        private IEnumerator Rise(GameObject go, Vector3 dir)
        {
            float t = 0f;
            while (go != null && t < riseTime)
            {
                go.transform.position += dir * launchSpeed * Time.deltaTime;
                t += Time.deltaTime;
                yield return null;
            }
            if (go != null) { cosmetic.Remove(go); Destroy(go); }
        }

        private void SpawnFalling(GameObject prefab, MShootable bow, GameObject ownerGo, Vector3 pos, Vector3 vel)
        {
            var go = Instantiate(prefab, pos, Quaternion.LookRotation(vel));
            go.SetActive(true);
            var proj = go.GetComponent<MProjectile>();
            if (proj == null)
            {
                Debug.LogWarning($"[Arrow Rain] {prefab.name} has no MProjectile, it will fall without damage.", this);
                var rb = go.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = false; rb.linearVelocity = vel; }
            }
            else
            {
                LayerMask layer = bow != null ? bow.Layer : (weaponManager != null ? weaponManager.Layer : (LayerMask)~0);
                var trig = bow != null ? bow.TriggerInteraction : QueryTriggerInteraction.Ignore;
                proj.Prepare(ownerGo, Physics.gravity, vel, layer, trig, null);
                if (bow != null)
                {
                    var dmg = new StatModifier(bow.statModifier) { Value = bow.MaxDamage };
                    proj.PrepareDamage(dmg, bow.CriticalChance, bow.CriticalMultiplier, bow.element);
                }
                proj.SetDamageMultiplier(damageMultiplier);
                proj.Fire();
            }
            Destroy(go, arrowLifetime);
        }

        // ---------------------------------------------------------------- internals

        private void EndSkill(bool startCooldown)
        {
            if (V6 != null) { V6.BlockAttacks = false; V6.BlockAim = false; }
            if (bridge != null) bridge.Suspended = false;
            Anim_Bool(holdBool, false);
            Anim_Bool(activeBool, false);
            if (!startCooldown)
            {
                if (volley != null) { StopCoroutine(volley); volley = null; }
                foreach (var go in cosmetic) if (go != null) Destroy(go);
                cosmetic.Clear();
            }
            if (startCooldown && cooldown > 0f) SetPhase(Phase.Cooldown);
            else if (CurrentPhase != Phase.Cooldown) SetPhase(Phase.Ready);
        }

        private void SetPhase(Phase p) { CurrentPhase = p; phaseTime = 0f; }

        private static bool Pressed(InputActionReference r) => r != null && r.action != null && r.action.IsPressed();
        private static bool PressedThisFrame(InputActionReference r) => r != null && r.action != null && r.action.WasPressedThisFrame();

        private void Anim_Trigger(string n)
        {
            if (string.IsNullOrEmpty(n) || bridge == null || !bridge.HasAnimatorParameter(n)) return;
            bridge.PulseAnimatorTrigger(n);
        }

        private void Anim_Bool(string n, bool v)
        {
            if (string.IsNullOrEmpty(n) || bridge == null) return;
            bridge.SetAnimatorBool(n, v);
        }

        private void Log(string m) { if (debug) Debug.Log($"<b>[Arrow Rain]</b> {m}", this); }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying) return;
            Gizmos.color = new Color(1f, 0.3f, 0f, 0.7f);
            var c = TargetCenter();
            const int seg = 32;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius);
            }
        }
#endif
    }
}
