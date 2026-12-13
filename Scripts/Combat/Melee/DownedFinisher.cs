using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-19, Sean: "once a target is Down all Attacks go over its head ... if an opponent is down within your
    /// Attack Range you should play an animation that does a low attack (it should be a kill shot or at least very often").
    ///
    /// When RT or RB is pressed with a downed enemy within reach (lock-on target first, else the closest), this plays the
    /// Malbers "Finisher" mode (ID 120) instead of the normal swing: ability 1 unarmed, 2 blades (katana / daggers / swords),
    /// 3 heavy (axes / two-handed), 4 one-handed sword. Down = the target's head bone is less than Down Head Height above its
    /// feet (knocked down, crawling). At Hit Time the strike kills outright (Kill Chance), otherwise deals Damage Multiplier x
    /// the weapon's damage. If the Finisher mode / ability is missing on this character it does nothing (normal attacks run).
    /// Put it on the character root (Fran).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Downed Finisher")]
    [DefaultExecutionOrder(-50)]
    public class DownedFinisher : MonoBehaviour
    {
        public MAnimal animal;
        public MWeaponManager weaponManager;
        public DirectionalTargetSelector selector;
        [Tooltip("RT (Malbers Action1) and RB (Action4).")]
        public InputActionReference[] attackActions;

        [Header("Finisher")]
        public int finisherModeID = 120;
        [Tooltip("Reach (m) from this character to the downed target's hips.")]
        public float reach = 1.9f;
        [Tooltip("A target is down when its head is lower than this (m) above its feet.")]
        public float downHeadHeight = 0.75f;
        [Range(0f, 1f)] public float killChance = 0.75f;
        public float damageMultiplier = 3f;
        [Tooltip("Seconds after the finisher starts that the strike lands (per ability 1..4).")]
        public float[] hitTime = { 0.55f, 0.6f, 0.65f, 0.55f };
        [Tooltip("Unarmed finisher damage (no weapon).")]
        public float unarmedDamage = 10f;
        [Tooltip("Turn to face the downed target when the finisher starts.")]
        public bool faceTarget = true;

        [Header("Ground Kill (2026-11-19, Sean's Ground Kills sub-states)")]
        [Tooltip("Play ability Ground Kill Ability of the weapon's OWN mode (Katana 110, Melee 100, unarmed Attack1...) instead of " +
                 "the separate Finisher mode. ParadiZe > Combat > Ground Kill > Wire Everything sets this up.")]
        public bool useWeaponModes = false;
        public int groundKillAbility = 50;
        [Tooltip("Mode used with no weapon drawn (Malbers Attack1).")]
        public int unarmedModeID = 1;
        [Tooltip("Victim states (front / back) cross-faded on the victim's Animator when the stab lands, if it has them.")]
        public string victimFaceDownState = "FaceDown_GetStab", victimFaceUpState = "FaceUp_GetStab";
        [Tooltip("With a victim animation, the kill is applied this long after the stab (lets the reaction play first).")]
        [Min(0f)] public float killDelay = 1.2f;
        public bool debugLog;

        Transform pendingTarget; float hitAt = -1f; int pendingAbility; int pendingMode;
        Transform dyingTarget; float killAt = -1f; float dyingDamage;
        static readonly Collider[] s_Hits = new Collider[24];

        void Awake()
        {
            if (animal == null) animal = GetComponentInParent<MAnimal>();
            if (weaponManager == null) weaponManager = GetComponentInParent<MWeaponManager>();
            if (selector == null) selector = GetComponentInChildren<DirectionalTargetSelector>();
        }

        void OnEnable()
        {
            if (attackActions != null) foreach (var a in attackActions) if (a != null && a.action != null) a.action.Enable();
        }

        void Update()
        {
            if (animal == null || !animal.enabled || Time.timeScale <= 0f) return;

            if (hitAt > 0f && Time.time >= hitAt) { hitAt = -1f; Strike(); }
            if (killAt > 0f && Time.time >= killAt) { killAt = -1f; Kill(dyingTarget, dyingDamage, true); dyingTarget = null; }

            if (!AttackPressedThisFrame()) return;
            if (animal.IsPlayingMode && (animal.ActiveModeID == finisherModeID || (useWeaponModes && animal.ActiveMode != null && animal.ActiveMode.AbilityIndex == groundKillAbility))) return;
            var t = FindDowned();
            if (t == null) return;
            int modeId = finisherModeID, ability = AbilityForWeapon();
            if (useWeaponModes)
            {
                var w = weaponManager != null && weaponManager.CombatMode ? weaponManager.Weapon : null;
                modeId = w is MMelee && w.WeaponType != null ? w.WeaponType.ID : (w == null ? unarmedModeID : -1);
                ability = groundKillAbility;
                if (modeId < 0) return;                                       // gun / bow out: no ground kill
            }
            var mode = animal.Mode_Get(modeId);
            if (mode == null || !mode.Active) return;
            if (!mode.Abilities.Exists(a => a != null && a.Index.Value == ability)) return;   // no clip for this weapon yet -> normal attack
            if (animal.IsPlayingMode) animal.Mode_Interrupt();               // the normal swing may already have started this frame
            if (!animal.Mode_TryActivate(modeId, ability)) { if (debugLog) Debug.Log("[DownedFinisher] mode refused", this); return; }
            pendingMode = modeId;
            if (faceTarget)
            {
                Vector3 to = t.position - animal.transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.001f) animal.transform.rotation = Quaternion.LookRotation(to);
            }
            pendingTarget = t; pendingAbility = ability;
            hitAt = Time.time + (hitTime != null && ability >= 1 && ability - 1 < hitTime.Length ? hitTime[ability - 1] : hitTime != null && hitTime.Length > 1 ? hitTime[1] : 0.6f);
            if (debugLog) Debug.Log($"[DownedFinisher] finisher {ability} on {t.name}", this);
        }

        InputAction[] fallbackActions;
        bool AttackPressedThisFrame()
        {
            if (!ParadiZe.Combat.PlayerOnlyInputs.IsPlayerControlled(this)) return false;   // squad: only the player presses
            bool any = false;
            if (attackActions != null) foreach (var a in attackActions) if (a != null && a.action != null) { any = true; if (a.action.WasPressedThisFrame()) return true; }
            if (any) return false;
            if (fallbackActions == null)   // no references set: RT (Action1) + RB (Action4) on this character's PlayerInput
            {
                var pi = GetComponentInParent<PlayerInput>(); if (pi == null) pi = GetComponentInChildren<PlayerInput>();
                fallbackActions = pi != null && pi.actions != null
                    ? new[] { pi.actions.FindAction("Action1", false), pi.actions.FindAction("Action4", false) }
                    : new InputAction[0];
            }
            foreach (var a in fallbackActions) if (a != null && a.WasPressedThisFrame()) return true;
            return false;
        }

        int AbilityForWeapon()
        {
            var w = weaponManager != null && weaponManager.CombatMode ? weaponManager.Weapon : null;
            if (w == null || !(w is MMelee)) return 1;
            int type = w.WeaponType != null ? w.WeaponType.ID : 0;
            switch (type)
            {
                case 110: case 111: case 112: case 116: return 2;    // katana, twin daggers, duel swords, reverse blades
                case 102: case 113: case 114: case 115: return 3;    // 2-hand axe, two-handed, two axes, greatsword
                default: return 4;                                   // other one-handed melee
            }
        }

        /// <summary> The lock-on target if it is down and in reach, else the closest downed enemy in reach. </summary>
        public Transform FindDowned()
        {
            if (selector != null && selector.IsLocked && IsDownAndInReach(selector.CurrentTarget)) return selector.CurrentTarget;
            int mask = AI.Vision.LineOfSight.MaskAllNamed("Infected", "Enemy", "Hostile");
            int n = Physics.OverlapSphereNonAlloc(animal.transform.position, reach + 1f, s_Hits, mask, QueryTriggerInteraction.Ignore);
            Transform best = null; float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var root = AI.Vision.LineOfSight.ResolveRoot(s_Hits[i]);
                if (root == null || root == animal.transform || !IsDownAndInReach(root)) continue;
                float d = (root.position - animal.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = root; }
            }
            return best;
        }

        bool IsDownAndInReach(Transform t)
        {
            if (t == null || AI.Vision.VisionCone.IsDead(t)) return false;
            var head = AI.Vision.LineOfSight.FindHead(t);
            if (head == null) return false;
            float headUp = head.position.y - t.position.y;
            if (headUp > downHeadHeight) return false;
            Vector3 hips = AI.Vision.LineOfSight.GetBodyPoints(t).Chest;
            Vector3 d = hips - animal.transform.position; d.y = 0f;
            return d.magnitude <= reach;
        }

        void Strike()
        {
            var t = pendingTarget; pendingTarget = null;
            if (t == null || AI.Vision.VisionCone.IsDead(t)) return;
            Vector3 d = t.position - animal.transform.position; d.y = 0f;
            if (d.magnitude > reach + 0.6f) return;                           // it got away

            bool kill = Random.value < killChance;
            float dmg = unarmedDamage;
            var w = weaponManager != null && weaponManager.CombatMode ? weaponManager.Weapon : null;
            if (w != null) dmg = w.MaxDamage;
            dmg *= damageMultiplier;

            // victim reaction (on its front / back), then the kill once it has played
            if (kill && PlayVictimReaction(t) && killDelay > 0f)
            {
                dyingTarget = t; dyingDamage = dmg; killAt = Time.time + killDelay;
                if (debugLog) Debug.Log($"[DownedFinisher] stab landed on {t.name}, kill in {killDelay:0.0}s", this);
                return;
            }
            Kill(t, dmg, kill);
        }

        /// <summary> Cross-fade the victim into FaceDown / FaceUp _GetStab if its Animator has that state. </summary>
        bool PlayVictimReaction(Transform t)
        {
            var anim = t.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isActiveAndEnabled || anim.runtimeAnimatorController == null) return false;
            var hips = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            Vector3 front = hips != null ? hips.forward : t.forward;           // Mixamo / Humanoid hips face the body's front
            bool onBack = Vector3.Dot(front, Vector3.up) > 0f;
            string st = onBack ? victimFaceUpState : victimFaceDownState;
            int hash = Animator.StringToHash(st);
            for (int l = 0; l < anim.layerCount; l++)
                if (anim.HasState(l, hash)) { anim.CrossFadeInFixedTime(hash, 0.1f, l); if (debugLog) Debug.Log($"[DownedFinisher] victim {t.name} on its {(onBack ? "back" : "front")} -> {st}", this); return true; }
            return false;
        }

        void Kill(Transform t, float dmg, bool kill)
        {
            if (t == null || AI.Vision.VisionCone.IsDead(t)) return;

            var inf = t.GetComponent<InfectedBehavior>();
            if (inf != null)
            {
                if (kill) inf.TakeDamage(Mathf.Max(inf.Health, 1f) + 1f, animal.transform.position, 5f, animal.gameObject);
                else inf.TakeDamage(dmg, animal.transform.position, 0f, animal.gameObject);
            }
            else
            {
                var dmgable = t.GetComponentInChildren<MDamageable>();
                var stats = t.GetComponentInChildren<Stats>();
                var hp = stats != null ? stats.Stat_Get("Health") : null;
                if (dmgable != null && hp != null)
                {
                    float amount = kill ? hp.Value + 1f : dmg;
                    var mod = new StatModifier { ID = hp.ID, modify = StatOption.SubstractValue, Value = amount };
                    Vector3 dir = (t.position - animal.transform.position).normalized;
                    dmgable.ReceiveDamage(dir, t.position, animal.gameObject, mod, false, default, false, null, false);
                }
            }
            if (debugLog) Debug.Log($"[DownedFinisher] {(kill ? "KILL" : dmg + " dmg")} on {t.name}", this);
        }
    }
}
