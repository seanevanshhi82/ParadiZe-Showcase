using System.Collections;
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Drives the AC Human v6 full-body ranged parameters from the Malbers Weapon Manager.
    ///
    /// Contract (from the v6 wiring):
    ///  1. Draw    = set RangedWeaponType, RangedDrawn = true, then trigger RangedEquip.
    ///  2. Holster = RangedDrawn = false; RangedWeaponType goes back to 0 only after the holster clip
    ///               has finished (the layer is back on its "Empty" state, or a timeout).
    ///  3. Fire / Reload / Melee are triggers that are cleared again after <see cref="triggerLifetime"/>
    ///     so a trigger sent at the wrong moment can't sit queued and fire later.
    ///  4. Aim mirrors MWeaponManager.Aim; RangedFireHeld mirrors the main attack input being held.
    ///  5. Auto Rifle burst: RangedFireMode 1 stops the Malbers automatic fire after V6RangedWeapon.burstCount shots
    ///     per trigger pull (full-auto is plain Malbers Automatic fire).
    ///  6. Bow (type 7): BowLoaded mirrors "an arrow is nocked" (MShootable chamber &gt; 0 and not reloading;
    ///     Draw Arrow = the Malbers reload, so RangedReload plays it). BowEnhanced turns on after Aim has been
    ///     held for V6RangedWeapon.enhancedAfter seconds while locked on a target; the next arrow gets the
    ///     enhanced damage / speed. RangedFire with Aim false is the QuickShoot (hip shot).
    ///  Crouch is Malbers Stance 7 and speed is Malbers Vertical (walk 1 / run 3): MAnimal already sets those.
    ///
    /// Works with the stock MWeaponManager (event listening only) or with <see cref="V6WeaponManager"/>,
    /// which also stops Malbers' own Pistol/Rifle weapon modes from fighting the v6 states.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    [AddComponentMenu("ParadiZe/Combat/V6 Ranged Animator Bridge")]
    public class V6RangedAnimatorBridge : MonoBehaviour
    {
        [Header("References (empty = search this object)")]
        public MWeaponManager weaponManager;
        public Animator animator;

        [Header("Animator layout")]
        [Tooltip("Layer holding the v6 ranged sub-state machines.")]
        public string rangedLayerName = "Modes (Full Body)";
        [Tooltip("Idle state of that layer. When the layer is back here after a holster, RangedWeaponType is cleared.")]
        public string emptyStateName = "Empty";
        [Tooltip("Max seconds to wait for the holster clip before clearing RangedWeaponType anyway.")]
        [Min(0.1f)] public float holsterTimeout = 2f;
        [Tooltip("Seconds a fire / reload / melee / equip trigger stays set before it is cleared.")]
        [Min(0.02f)] public float triggerLifetime = 0.2f;

        [Header("Optional extra inputs (Malbers Inputs actions)")]
        [Tooltip("Button that plays the ranged melee (gun bash) while a v6 gun is drawn. Leave empty to call RangedMelee() from code.")]
        public InputActionReference rangedMeleeAction;
        [Tooltip("Button that toggles Auto Rifle full-auto / burst. Leave empty to call ToggleFireMode() from code.")]
        public InputActionReference fireModeToggleAction;
        [Tooltip("LT (Malbers Action2). Held with a melee weapon drawn = Guard (sets the 'Guard' animator bool).")]
        public InputActionReference guardAction;

        [Header("Bow")]
        [Tooltip("Lock-on used for the Enhanced shot. Empty = search this character.")]
        public DirectionalTargetSelector targetSelector;
        [Tooltip("(Claude 2026-12-01, Sean) While the bow is reloading / loaded / drawn, the arrow sits in the right hand, pointing at the bow.")]
        public bool arrowInRightHand = true;
        [Tooltip("Arrow offset from the right hand bone, along the arrow (m). + = towards the bow.")]
        public float arrowHandOffset = 0.05f;

        [Header("Aimed / Charged shots (Claude 2026-11-30, Sean)")]
        [Tooltip("Aimed shot damage multiplier. Aimed = Aim (LT) held, crouched, or shooting from cover.")]
        [Min(1f)] public float aimedDamageMultiplier = 1.25f;
        [Tooltip("Charged shot damage multiplier. Charged = Aim held Charge Time seconds before the shot.")]
        [Min(1f)] public float chargedDamageMultiplier = 1.5f;
        [Tooltip("Seconds Aim must be held before the next shot is Charged (not the bow: the bow has its own Enhanced shot).")]
        [Min(0.1f)] public float chargeTime = 3f;

        [Header("Projectile cadence")]
        [Tooltip("Seconds between bullets in a burst or while holding full-auto / looping fire, used when the current weapon has no V6RangedWeapon.projectileSpacing.")]
        [Min(0.02f)] public float projectileSpacing = 0.12f;

        [Header("Debug")]
        public bool debug;

        /// <summary>RangedWeaponType currently sent to the animator.</summary>
        public int CurrentType { get; private set; }
        /// <summary>True between draw and holster.</summary>
        public bool Drawn { get; private set; }
        /// <summary>RangedFireMode currently sent to the animator.</summary>
        public int FireMode { get; private set; }
        /// <summary>The Malbers weapon the v6 parameters are currently set for.</summary>
        public MWeapon CurrentWeapon { get; private set; }
        /// <summary>Bow: an arrow is nocked.</summary>
        public bool BowLoaded { get; private set; }
        /// <summary>Bow: the next arrow is the Enhanced (charged) shot.</summary>
        public bool BowEnhanced { get; private set; }
        /// <summary>Aim has been held long enough that the next shot is Charged (RangedCharged).</summary>
        public bool Charged { get; private set; }
        /// <summary>In cover (RangedCover sets it). Cover shots count as Aimed and are released by the cover clip's animation event.</summary>
        public bool InCover { get; private set; }
        /// <summary>The shot being fired now was Aimed / Charged (snapshot taken when the trigger was pulled).</summary>
        public bool LastShotAimed { get; private set; }
        public bool LastShotCharged { get; private set; }
        /// <summary>Damage multiplier of the shot being fired now (1, aimed, or charged).</summary>
        public float LastShotDamageMultiplier => LastShotCharged ? chargedDamageMultiplier : LastShotAimed ? aimedDamageMultiplier : 1f;
        /// <summary>Crouched (Malbers Stance 7).</summary>
        public bool Crouched => animator != null && present.Contains(H("Stance")) && animator.GetInteger(H("Stance")) == 7;
        /// <summary>The next shot counts as Aimed right now.</summary>
        public bool AimedNow => Drawn && ((weaponManager != null && weaponManager.Aim) || Crouched || InCover);

        /// <summary>True while something (e.g. a skill) owns the bow; QuickShoot / enhanced logic pauses.</summary>
        public bool Suspended { get; set; }

        // Animator parameter names (AC Human v6)
        public const string P_Type = "RangedWeaponType", P_Drawn = "RangedDrawn", P_Equip = "RangedEquip",
            P_Aim = "Aim", P_Fire = "RangedFire", P_FireHeld = "RangedFireHeld", P_FireMode = "RangedFireMode",
            P_Reload = "RangedReload", P_Melee = "RangedMelee",
            P_BowLoaded = "BowLoaded", P_BowEnhanced = "BowEnhanced", P_BowReloading = "BowReloading",
            P_Guard = "Guard",
            P_Charged = "RangedCharged", P_Cover = "Cover", P_CoverSide = "CoverSide", P_Special = "SpecialAttack";

        private readonly Dictionary<string, int> hashes = new Dictionary<string, int>();
        private readonly HashSet<int> present = new HashSet<int>();
        private readonly Dictionary<int, Coroutine> triggerResets = new Dictionary<int, Coroutine>();
        private Coroutine holsterRoutine, strongShotRoutine;
        private int rangedLayer = -1;
        private int emptyHash;

        // burst / bow runtime
        private int burstShots;
        private bool burstStopPending;
        private Coroutine cadenceRoutine;
        private bool cadenceActive;
        private bool cadenceBurstLock;
        private float aimLockedTime;
        private float aimHeldTime, chargedHoldUntil;
        private MShootable coverForcedShootable;   // ReleaseByAnimation forced on while in cover
        private MShootable hookedShootable;
        private bool forceScaled;
        private float savedMinForce, savedMaxForce;

        // ---------------------------------------------------------------- weapon -> type

        /// <summary>
        /// RangedWeaponType for a Malbers weapon. A <see cref="V6RangedWeapon"/> on the weapon wins;
        /// otherwise Pistol (300) = 1, Rifle (301) = 5 if Automatic else 4, everything else = 0.
        /// </summary>
        public static int ResolveType(MWeapon weapon, out V6RangedWeapon info, bool ignoreComponent = false)
        {
            info = null;
            if (weapon == null) return 0;
            if (!ignoreComponent)
            {
                info = weapon.GetComponent<V6RangedWeapon>();
                if (info != null) return (int)info.type;
            }
            var id = weapon.WeaponType;
            if (id == null) return 0;
            switch (id.ID)
            {
                case 300: return (int)V6RangedType.Handgun;
                case 301: return weapon.Automatic ? (int)V6RangedType.AutoRifle : (int)V6RangedType.SemiAutoRifle;
                default: return 0; // bow (200) stays on Malbers until v6 bow states exist; add V6RangedWeapon to opt in
            }
        }

        /// <summary>True if this weapon is animated by the v6 ranged states.</summary>
        public static bool IsV6Weapon(MWeapon weapon) => ResolveType(weapon, out _) > 0;

        // ---------------------------------------------------------------- lifecycle

        private void Awake()
        {
            if (weaponManager == null) weaponManager = GetComponentInParent<MWeaponManager>();
            if (weaponManager == null) weaponManager = GetComponentInChildren<MWeaponManager>();
            if (animator == null) animator = weaponManager != null && weaponManager.Anim != null ? weaponManager.Anim : GetComponentInParent<Animator>();
            if (targetSelector == null) targetSelector = GetComponentInParent<DirectionalTargetSelector>();
            if (targetSelector == null) targetSelector = GetComponentInChildren<DirectionalTargetSelector>();
            CacheAnimator();
            // (Claude 2026-11-30) cover + RB/LB special attack on every v6 character (both only act for the player)
            if (GetComponent<RangedCover>() == null) gameObject.AddComponent<RangedCover>();
            if (GetComponent<WeaponSpecialAttackInput>() == null) gameObject.AddComponent<WeaponSpecialAttackInput>();
        }

        private void CacheAnimator()
        {
            present.Clear();
            if (animator == null) return;
            foreach (var p in animator.parameters) present.Add(p.nameHash);
            rangedLayer = animator.GetLayerIndex(rangedLayerName);
            emptyHash = Animator.StringToHash(emptyStateName);
            if (debug && !present.Contains(H(P_Type)))
                Debug.LogWarning($"[V6 Bridge] Animator on {animator.name} has no {P_Type} parameter. Is it using AC Human v6?", this);
        }

        private void OnEnable()
        {
            if (weaponManager != null)
            {
                weaponManager.OnEquipWeapon.AddListener(OnEquipWeapon);
                weaponManager.OnUnequipWeapon.AddListener(OnUnequipWeapon);
                weaponManager.OnWeaponAction.AddListener(OnWeaponAction);
            }
            Hook(rangedMeleeAction, OnRangedMeleeInput, true);
            Hook(fireModeToggleAction, OnFireModeInput, true);
            if (guardAction != null && guardAction.action != null) guardAction.action.Enable();
        }

        private void OnDisable()
        {
            if (weaponManager != null)
            {
                weaponManager.OnEquipWeapon.RemoveListener(OnEquipWeapon);
                weaponManager.OnUnequipWeapon.RemoveListener(OnUnequipWeapon);
                weaponManager.OnWeaponAction.RemoveListener(OnWeaponAction);
            }
            Hook(rangedMeleeAction, OnRangedMeleeInput, false);
            Hook(fireModeToggleAction, OnFireModeInput, false);
            UnhookShootable();
            StopAllCoroutines();
            triggerResets.Clear();
            holsterRoutine = null;
            strongShotRoutine = null;
            cadenceRoutine = null;
            cadenceActive = false;
            cadenceBurstLock = false;
        }

        private static void Hook(InputActionReference r, System.Action<InputAction.CallbackContext> cb, bool add)
        {
            if (r == null || r.action == null) return;
            if (add) { r.action.performed += cb; r.action.Enable(); }
            else r.action.performed -= cb;
        }

        private void OnRangedMeleeInput(InputAction.CallbackContext _) { if (Time.timeScale > 0f && ParadiZe.Combat.PlayerOnlyInputs.IsPlayerControlled(this)) RangedMelee(); }   // squad: only the player reacts
        private void OnFireModeInput(InputAction.CallbackContext _) { if (Time.timeScale > 0f && ParadiZe.Combat.PlayerOnlyInputs.IsPlayerControlled(this)) ToggleFireMode(); }

        private void Update()
        {
            if (animator == null) return;
            UpdateGuard();
            if (CurrentType == 0) return;

            bool aim = Drawn && weaponManager != null && weaponManager.Aim;
            SetBool(P_Aim, aim);

            bool held = false;
            var shoot = Drawn && weaponManager != null ? weaponManager.Weapon as MShootable : null;
            if (shoot != null) held = shoot.Input;
            SetBool(P_FireHeld, held);

            // Auto Rifle burst: release the Malbers automatic fire after burstCount shots.
            if (burstStopPending)
            {
                burstStopPending = false;
                if (shoot != null && shoot.Input) weaponManager.MainAttackReleased();
            }
            if (!held) { burstShots = 0; cadenceBurstLock = false; }

            if (CurrentType == (int)V6RangedType.Bow) UpdateBow(shoot, aim);
            else UpdateCharge(aim);
        }

        // (Claude 2026-12-01, Sean) Bow: an arrow appears in the right hand as soon as the bow is reloading / loaded and
        // stays there while drawing; Malbers' FireProjectile un-parents it and moves it to the Aim Origin on release.
        private void LateUpdate()
        {
            if (!arrowInRightHand || animator == null || !animator.isHuman || CurrentType != (int)V6RangedType.Bow || !Drawn || weaponManager == null) return;
            var bow = weaponManager.Weapon as MShootable;
            if (bow == null || !(bow.IsReloading || bow.AmmoInChamber > 0)) return;
            if (bow.ProjectileInstance == null) { if (!bow.HasAmmo) return; bow.EquipProjectile(); if (bow.ProjectileInstance == null) return; }
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) return;
            var arrow = bow.ProjectileInstance.transform;
            if (arrow.parent != hand) arrow.SetParent(hand, true);
            var rest = bow.AimOrigin != null ? bow.AimOrigin.position : bow.transform.position;
            var dir = rest - hand.position;
            if (dir.sqrMagnitude < 1e-6f) dir = animator.transform.forward;
            arrow.SetPositionAndRotation(hand.position + dir.normalized * arrowHandOffset, Quaternion.LookRotation(dir, animator.transform.up));
        }

        // (Claude 2026-11-30, Sean) Charged shot: Aim held chargeTime seconds -> RangedCharged; the next shot is Charged.
        private void UpdateCharge(bool aim)
        {
            if (aim && Drawn && !Suspended) aimHeldTime += Time.deltaTime; else aimHeldTime = 0f;
            bool c = aimHeldTime >= chargeTime || Time.time < chargedHoldUntil;   // stays on briefly after the shot so the animator picks the Charged state
            if (c != Charged) { Charged = c; SetBool(P_Charged, c); Log($"Charged {c}"); }
        }

        /// <summary>RangedCover: enter / leave cover, side 0 = right, 1 = left. While in cover the gun is released by the
        /// cover clip's animation event (frame 18), so ReleaseByAnimation is forced on until cover ends.</summary>
        public void SetCover(bool on, int side)
        {
            SetInt(P_CoverSide, side);
            if (on == InCover) return;
            InCover = on;
            SetBool(P_Cover, on);
            if (on)
            {
                var s = CurrentWeapon as MShootable;
                if (s != null && !s.ReleaseByAnimation) { s.ReleaseByAnimation = true; coverForcedShootable = s; }
            }
            else RestoreCoverRelease();
            Log($"Cover {on}");
        }

        private void RestoreCoverRelease()
        {
            if (coverForcedShootable != null) coverForcedShootable.ReleaseByAnimation = false;
            coverForcedShootable = null;
        }

        // Melee guard: LT held while a melee weapon is drawn -> "Guard" bool (Katana Guard Movement etc.).
        private bool guardOn;
        private void UpdateGuard()
        {
            bool g = false;
            if (weaponManager != null && weaponManager.Weapon is MMelee && weaponManager.CombatMode)
                g = guardAction != null && guardAction.action != null && guardAction.action.IsPressed() && ParadiZe.Combat.PlayerOnlyInputs.IsPlayerControlled(this);
            if (g != guardOn) { guardOn = g; SetBool(P_Guard, g); }
        }

        /// <summary>True while LT is held with a melee weapon drawn.</summary>
        public bool Guarding => guardOn;

        private void UpdateBow(MShootable bow, bool aim)
        {
            bool reloading = bow != null && Drawn && bow.IsReloading;
            SetBool(P_BowReloading, reloading);
            bool loaded = bow != null && Drawn && bow.AmmoInChamber > 0 && !bow.IsReloading;
            bool locked = targetSelector != null && targetSelector.IsLocked;

            if (aim && locked && loaded && !Suspended) aimLockedTime += Time.deltaTime;
            else aimLockedTime = 0f;

            var info = CurrentWeapon != null ? CurrentWeapon.GetComponent<V6RangedWeapon>() : null;
            float after = info != null ? info.enhancedAfter : 0.75f;
            bool enhanced = loaded && aim && locked && !Suspended && aimLockedTime >= after;

            if (loaded != BowLoaded) { BowLoaded = loaded; SetBool(P_BowLoaded, loaded); }
            if (enhanced != BowEnhanced)
            {
                BowEnhanced = enhanced;
                SetBool(P_BowEnhanced, enhanced);
                ScaleForce(bow, enhanced ? (info != null ? info.enhancedSpeedMultiplier : 1.5f) : 1f);
                Log($"Bow enhanced {enhanced}");
            }
        }

        private void ScaleForce(MShootable bow, float mult)
        {
            if (bow == null) return;
            if (forceScaled) { bow.MinForce = savedMinForce; bow.MaxForce = savedMaxForce; forceScaled = false; }
            if (mult > 1f)
            {
                savedMinForce = bow.MinForce; savedMaxForce = bow.MaxForce;
                bow.MinForce = savedMinForce * mult; bow.MaxForce = savedMaxForce * mult;
                forceScaled = true;
            }
        }

        private void HookShootable(MWeapon w)
        {
            UnhookShootable();
            hookedShootable = w as MShootable;
            if (hookedShootable != null) hookedShootable.OnFireProjectile.AddListener(OnProjectileFired);
        }

        private void UnhookShootable()
        {
            if (hookedShootable == null) return;
            hookedShootable.OnFireProjectile.RemoveListener(OnProjectileFired);
            ScaleForce(hookedShootable, 1f);
            hookedShootable = null;
        }

        private void OnProjectileFired(GameObject projectile)
        {
            if (projectile != null && CurrentType != (int)V6RangedType.Bow)
            {   // (Claude 2026-11-30, Sean) Aimed x1.25 / Charged x1.5 (shotgun pellets: GunFeel uses LastShotDamageMultiplier)
                float m = LastShotDamageMultiplier;
                var ip = projectile.GetComponent<IProjectile>();
                if (ip != null && m > 1f) ip.SetDamageMultiplier(m);
                // crossbow bolts have no GunFeel: same aim assist / aimed head chance as bullets
                if (CurrentType == (int)V6RangedType.Crossbow && CurrentWeapon != null && CurrentWeapon.GetComponent<ParadiZe.Combat.Feel.GunFeel>() == null)
                    ParadiZe.Combat.BulletAimAssist.Apply(CurrentWeapon as MShootable, projectile);
                if (m > 1f) Log($"{(LastShotCharged ? "Charged" : "Aimed")} shot x{m}");
                return;
            }
            if (CurrentType != (int)V6RangedType.Bow || !BowEnhanced || projectile == null) return;
            var info = CurrentWeapon != null ? CurrentWeapon.GetComponent<V6RangedWeapon>() : null;
            float mult = info != null ? info.enhancedDamageMultiplier : 2f;
            var p = projectile.GetComponent<IProjectile>();
            if (p != null) p.SetDamageMultiplier(mult);
            Log($"Enhanced arrow x{mult}");
            aimLockedTime = 0f; // the next arrow has to be charged again
        }

        private void ClearBowState()
        {
            aimLockedTime = 0f;
            if (BowLoaded) { BowLoaded = false; }
            if (BowEnhanced) { BowEnhanced = false; }
            SetBool(P_BowLoaded, false);
            SetBool(P_BowEnhanced, false);
            SetBool(P_BowReloading, false);
        }

        // ---------------------------------------------------------------- Malbers events

        private void OnEquipWeapon(GameObject go)
        {
            var w = go != null ? go.GetComponent<MWeapon>() : null;
            if (w != null && w == CurrentWeapon && Drawn) return; // already started by V6WeaponManager.BeginDraw
            BeginDraw(w);
        }

        private void OnUnequipWeapon(GameObject go) => BeginHolster();

        private void OnWeaponAction(int action)
        {
            if (CurrentType == 0 || !Drawn) return;
            switch ((Weapon_Action)action)
            {
                case Weapon_Action.Attack:
                    Fire();
                    if (CurrentType == (int)V6RangedType.AutoRifle && FireMode == 1)
                    {
                        var shootable = CurrentWeapon as MShootable;
                        if (shootable == null || !shootable.ReleaseByAnimation)
                        {
                            var info = CurrentWeapon != null ? CurrentWeapon.GetComponent<V6RangedWeapon>() : null;
                            if (++burstShots >= (info != null ? info.burstCount : 3)) burstStopPending = true;
                        }
                    }
                    break;
                case Weapon_Action.Reload: Reload(); break;
                case Weapon_Action.Store: BeginHolster(); break;
            }
        }

        // ---------------------------------------------------------------- public API

        /// <summary>Start the v6 draw for this weapon (sets type, RangedDrawn, triggers RangedEquip). Non-v6 weapons clear the v6 state.</summary>
        public void BeginDraw(MWeapon weapon)
        {
            int type = ResolveType(weapon, out var info);
            if (type == 0)
            {
                if (CurrentType != 0) BeginHolster();
                CurrentWeapon = null;
                return;
            }

            if (holsterRoutine != null) { StopCoroutine(holsterRoutine); holsterRoutine = null; }

            CurrentWeapon = weapon;
            CurrentType = type;
            Drawn = true;
            FireMode = info != null ? info.defaultFireMode : 0;
            burstShots = 0; burstStopPending = false;
            ClearBowState();
            HookShootable(weapon);

            ResetTrigger(P_Fire); ResetTrigger(P_Reload); ResetTrigger(P_Melee);
            SetInt(P_Type, type);
            SetInt(P_FireMode, FireMode);
            SetBool(P_Drawn, true);
            PulseTrigger(P_Equip);
            Log($"Draw {weapon.name} -> RangedWeaponType {type} ({(V6RangedType)type}), fire mode {FireMode}");
        }

        /// <summary>Start the v6 holster: RangedDrawn = false now, RangedWeaponType = 0 once the holster clip is done.</summary>
        public void BeginHolster()
        {
            if (InCover) SetCover(false, 0);
            if (CurrentType == 0) return;
            if (Drawn) Log($"Holster {(CurrentWeapon ? CurrentWeapon.name : "?")}");
            Drawn = false;
            SetBool(P_Drawn, false);
            SetBool(P_Aim, false);
            SetBool(P_FireHeld, false);
            StopCadence();
            UnhookShootable();
            ClearBowState();
            ResetTrigger(P_Equip); ResetTrigger(P_Fire); ResetTrigger(P_Reload); ResetTrigger(P_Melee);
            // (Claude 2026-11-19) the weapon manager unequips from its OnDisable while Fran is being deactivated: no coroutine then,
            // just clear the v6 ranged parameters now ("Coroutine couldn't be started because the game object 'Fran' is inactive")
            if (!gameObject.activeInHierarchy || !isActiveAndEnabled) { ForceClear(); return; }
            if (holsterRoutine == null) holsterRoutine = StartCoroutine(ClearTypeAfterHolster());
        }

        /// <summary>Clear every v6 ranged parameter at once (no holster clip). Use for death, ragdoll, teleport.</summary>
        public void ForceClear()
        {
            if (holsterRoutine != null) { StopCoroutine(holsterRoutine); holsterRoutine = null; }
            if (InCover) SetCover(false, 0);
            Drawn = false; CurrentType = 0; CurrentWeapon = null;
            StopCadence();
            UnhookShootable();
            ClearBowState();
            SetBool(P_Drawn, false); SetBool(P_Aim, false); SetBool(P_FireHeld, false);
            ResetTrigger(P_Equip); ResetTrigger(P_Fire); ResetTrigger(P_Reload); ResetTrigger(P_Melee);
            SetInt(P_Type, 0);
        }

        /// <summary>Play a shot (RangedFire). Called automatically on Malbers' Attack weapon action.</summary>
        public void Fire()
        {
            if (CurrentType == 0 || !Drawn) return;
            LastShotAimed = AimedNow; LastShotCharged = Charged && CurrentType != (int)V6RangedType.Bow;
            aimHeldTime = 0f;   // the charge is spent on this shot (RangedCharged stays on 2 frames so the animator picks the charged state)
            if (Charged) chargedHoldUntil = Time.time + 0.15f;
            ResetTrigger(P_Reload);
            PulseTrigger(P_Fire);
        }

        /// <summary>Crossbow pack clips (incl. the aim loops) call "Shoot": ignored, the shot clips have their own
        /// ReleaseProjectileFromAnimation event at frame 1. Kept so Unity does not log "no receiver".</summary>
        public void Shoot() { }
        /// <summary>Crossbow pack equip / unequip clips call "WeaponSwitch". The V6 Weapon Manager moves the weapon: nothing to do.</summary>
        public void WeaponSwitch() { }

        /// <summary>Animation-event hook: release the current MShootable projectile only when ReleaseByAnimation is on.
        /// Single-shot clips fire once. Burst clips fire burstCount bullets at projectileSpacing. Looping / full-auto clips keep firing at that spacing while the fire button is held and stop as soon as it is released.</summary>
        public void ReleaseProjectileFromAnimation()
        {
            var shoot = CurrentWeapon as MShootable;
            if (shoot == null || !shoot.ReleaseByAnimation) return;
            if (cadenceActive) return;
            if (cadenceBurstLock) return;

            int mode = CadenceMode();
            if (mode == 0)
            {
                shoot.ReleaseProjectile();
                return;
            }

            // Looping clips (hip ShootShotgun) retrigger this event at t=0 each cycle.
            // Don't start a new burst or held stream after the button is already up.
            if (!shoot.Input) return;

            if (cadenceRoutine != null) StopCoroutine(cadenceRoutine);
            cadenceRoutine = StartCoroutine(RunCadence(shoot, mode));
        }

        // 0 = single shot, 1 = burst, 2 = held / full-auto / looping
        private int CadenceMode()
        {
            if (CurrentType == (int)V6RangedType.AutoRifle)
                return FireMode == 1 ? 1 : 2;

            var clip = CurrentRangedClipName();
            if (!string.IsNullOrEmpty(clip))
            {
                if (clip.IndexOf("BurstLong", System.StringComparison.OrdinalIgnoreCase) >= 0) return 2;
                if (clip.IndexOf("Burst", System.StringComparison.OrdinalIgnoreCase) >= 0) return 1;
                if (clip.IndexOf("Continuous", System.StringComparison.OrdinalIgnoreCase) >= 0) return 2;
                if (clip.IndexOf("Loop", System.StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            }
            return 0;
        }

        private string CurrentRangedClipName()
        {
            if (animator == null) return string.Empty;
            int layer = rangedLayer >= 0 ? rangedLayer : 0;
            var infos = animator.GetCurrentAnimatorClipInfo(layer);
            if (infos != null)
            {
                for (int i = 0; i < infos.Length; i++)
                    if (infos[i].clip != null) return infos[i].clip.name;
            }
            return string.Empty;
        }

        private IEnumerator RunCadence(MShootable shoot, int mode)
        {
            cadenceActive = true;
            var info = CurrentWeapon != null ? CurrentWeapon.GetComponent<V6RangedWeapon>() : null;
            float spacing = info != null ? info.projectileSpacing : projectileSpacing;
            int burst = info != null ? info.burstCount : 3;

            shoot.ReleaseProjectile();

            if (mode == 1)
            {
                for (int i = 1; i < burst; i++)
                {
                    yield return new WaitForSeconds(spacing);
                    if (!StillCadenceWeapon(shoot)) break;
                    shoot.ReleaseProjectile();
                }
                cadenceBurstLock = true;
            }
            else
            {
                while (true)
                {
                    yield return new WaitForSeconds(spacing);
                    if (!StillCadenceWeapon(shoot) || !shoot.Input) break;
                    shoot.ReleaseProjectile();
                }
            }

            cadenceActive = false;
            cadenceRoutine = null;
        }

        private bool StillCadenceWeapon(MShootable shoot)
        {
            return Drawn && shoot != null && CurrentWeapon == shoot && shoot.ReleaseByAnimation;
        }

        private void StopCadence()
        {
            if (cadenceRoutine != null)
            {
                StopCoroutine(cadenceRoutine);
                cadenceRoutine = null;
            }
            cadenceActive = false;
        }

        /// <summary>Two Handguns strong shot: RangedFireMode 1 for one shot, then back to the normal mode.</summary>
        public void FireStrong()
        {
            if (CurrentType != (int)V6RangedType.TwoHandguns || !Drawn) { Fire(); return; }
            SetInt(P_FireMode, 1);
            Fire();
            if (strongShotRoutine != null) StopCoroutine(strongShotRoutine);
            strongShotRoutine = StartCoroutine(RestoreFireModeAfter(triggerLifetime));
        }

        /// <summary>Play the reload (RangedReload). Called automatically on Malbers' Reload weapon action.</summary>
        public void Reload()
        {
            if (CurrentType == 0 || !Drawn) return;
            ResetTrigger(P_Fire);
            PulseTrigger(P_Reload);
        }

        /// <summary>Gun bash while a v6 gun is drawn (RangedMelee).</summary>
        public void RangedMelee()
        {
            if (CurrentType == 0 || !Drawn) return;
            ResetTrigger(P_Fire); ResetTrigger(P_Reload);
            PulseTrigger(P_Melee);
        }

        /// <summary>Set RangedFireMode (Auto Rifle: 0 full-auto, 1 burst).</summary>
        public void SetFireMode(int mode)
        {
            FireMode = Mathf.Clamp(mode, 0, 1);
            SetInt(P_FireMode, FireMode);
            Log($"Fire mode {FireMode}");
        }

        /// <summary>Auto Rifle only: swap full-auto and burst. Returns true if the mode changed.</summary>
        public bool ToggleFireMode()
        {
            if (CurrentType != (int)V6RangedType.AutoRifle || !Drawn) return false;
            SetFireMode(FireMode == 0 ? 1 : 0);
            burstShots = 0;
            return true;
        }

        /// <summary>Animator trigger / bool helpers for other ParadiZe components (Arrow Rain etc.).</summary>
        public void PulseAnimatorTrigger(string name) => PulseTrigger(name);
        public void SetAnimatorBool(string name, bool v) => SetBool(name, v);
        public bool HasAnimatorParameter(string name) => present.Contains(H(name));

        // ---------------------------------------------------------------- internals

        private IEnumerator ClearTypeAfterHolster()
        {
            float end = Time.time + holsterTimeout;
            yield return null; // let the animator pick up RangedDrawn = false
            yield return null;
            while (Time.time < end)
            {
                if (Drawn) { holsterRoutine = null; yield break; } // re-drawn mid holster
                if (rangedLayer >= 0 && animator != null && !animator.IsInTransition(rangedLayer)
                    && animator.GetCurrentAnimatorStateInfo(rangedLayer).shortNameHash == emptyHash)
                    break;
                yield return null;
            }
            if (!Drawn)
            {
                CurrentType = 0;
                CurrentWeapon = null;
                SetInt(P_Type, 0);
                Log("RangedWeaponType -> 0");
            }
            holsterRoutine = null;
        }

        private IEnumerator RestoreFireModeAfter(float t)
        {
            yield return new WaitForSeconds(t);
            SetInt(P_FireMode, FireMode);
            strongShotRoutine = null;
        }

        private void PulseTrigger(string name)
        {
            int h = H(name);
            if (animator == null || !present.Contains(h)) return;
            animator.SetTrigger(h);
            if (triggerResets.TryGetValue(h, out var c) && c != null) StopCoroutine(c);
            if (isActiveAndEnabled) triggerResets[h] = StartCoroutine(ResetTriggerAfter(h, triggerLifetime));
        }

        private IEnumerator ResetTriggerAfter(int h, float t)
        {
            yield return new WaitForSeconds(t);
            if (animator != null) animator.ResetTrigger(h);
            triggerResets.Remove(h);
        }

        private void ResetTrigger(string name)
        {
            int h = H(name);
            if (animator == null || !present.Contains(h)) return;
            animator.ResetTrigger(h);
            if (triggerResets.TryGetValue(h, out var c) && c != null) StopCoroutine(c);
            triggerResets.Remove(h);
        }

        private void SetBool(string name, bool v) { int h = H(name); if (animator != null && present.Contains(h)) animator.SetBool(h, v); }
        private void SetInt(string name, int v) { int h = H(name); if (animator != null && present.Contains(h)) animator.SetInteger(h, v); }

        private int H(string name)
        {
            if (!hashes.TryGetValue(name, out int h)) { h = Animator.StringToHash(name); hashes[name] = h; }
            return h;
        }

        private void Log(string msg) { if (debug) Debug.Log($"<b>[V6 Bridge]</b> {msg}", this); }
    }
}
