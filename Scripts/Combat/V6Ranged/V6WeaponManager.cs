using System.Collections;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;
using UnityEngine.Events;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Malbers Weapon Manager for characters on AC Human v6.
    ///
    /// For weapons that resolve to a v6 RangedWeaponType (see <see cref="V6RangedAnimatorBridge.ResolveType"/>)
    /// it skips every Malbers animation hook that would fight the v6 full-body ranged states:
    ///  - Draw / Store: no Malbers "Weapon Draw"/"Weapon Store" mode. The v6 equip / holster clip plays instead
    ///    and the weapon is moved hand/holster after equipDelay / holsterDelay.
    ///  - Aim / Fire / Reload: the Malbers Pistol (300) / Rifle (301) weapon mode is never activated, so the
    ///    Modes (Full Body) layer is not pulled out of the v6 sub-state. The mode stays enabled (Malbers
    ///    disables any weapon whose mode is missing), it just never plays.
    ///  - Arm poses: the Malbers "WeaponType" animator parameter is sent as 0 so the arm/upper-body weapon
    ///    layers do not add Malbers pistol/rifle poses on top of the v6 clips.
    /// Ammo, fire rate, projectiles, reload timing (MShootable "Reload Time"), aim IK, strafing and holsters are
    /// still 100% Malbers. Melee, throwables and the bow keep the normal Malbers behaviour.
    /// The parameters themselves are written by <see cref="V6RangedAnimatorBridge"/>.
    ///
    /// Second press of a holster button (D-pad left = Holster 1 by default) while a v6 weapon from that holster
    /// is already drawn no longer stores it. Instead:
    ///  - Auto Rifle (5): toggles RangedFireMode full-auto / burst.
    ///  - Handgun (1): raises <see cref="OnOffhandDrawRequest"/> (reserved for the off-hand / dual-wield draw).
    ///  - Anything else: nothing.
    /// Storing stays on Unarm (D-pad down, WeaponUnarmInput) and on any other holster button. Non-v6 weapons and
    /// holsters not listed in <see cref="secondPressHolsters"/> keep the stock Malbers behaviour.
    ///
    /// <see cref="BlockAttacks"/> / <see cref="BlockAim"/> let skills (Arrow Rain) borrow RT / LT without Malbers
    /// also firing or aiming the weapon.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/V6 Weapon Manager")]
    public class V6WeaponManager : MWeaponManager
    {
        [Header("AC Human v6 ranged")]
        [Tooltip("Bridge that writes the v6 parameters. Empty = search this object.")]
        public V6RangedAnimatorBridge v6Bridge;

        [Tooltip("Send WeaponType 0 to the animator while a v6 ranged weapon is out (no Malbers arm poses on top of v6).")]
        public bool hideArmPoseForV6 = true;

        [Tooltip("Default seconds into the v6 equip clip before the gun moves from holster to hand.")]
        [Min(0f)] public float defaultEquipDelay = 0.3f;

        [Tooltip("Default seconds into the v6 holster clip before the gun moves from hand to holster.")]
        [Min(0f)] public float defaultHolsterDelay = 0.45f;

        [Header("Second press of the holster button")]
        [Tooltip("Holster IDs whose second press runs the v6 action instead of storing the weapon. Empty = every holster.")]
        public int[] secondPressHolsters = { 1 };

        [Tooltip("Second press with a Handgun drawn. Reserved for the off-hand handgun draw (dual-wield). Passes the drawn handgun.")]
        public UnityEvent<GameObject> OnOffhandDrawRequest = new UnityEvent<GameObject>();

        [Tooltip("Second press with an Auto Rifle drawn, after the toggle. Passes the new RangedFireMode (0 full-auto, 1 burst).")]
        public UnityEvent<int> OnFireModeChanged = new UnityEvent<int>();

        [Tooltip("Melee holster IDs (D-pad right = Right Holster 2) whose second press asks for the off-hand melee draw instead of storing.")]
        public int[] meleeSecondPressHolsters = { 2 };

        [Tooltip("Second press of the melee holster button with a melee weapon drawn (reserved for the off-hand melee draw).")]
        public UnityEvent<GameObject> OnOffhandMeleeRequest = new UnityEvent<GameObject>();

        /// <summary>While true, MainAttack / MainAttackReleased are ignored (a skill owns RT).</summary>
        public bool BlockAttacks { get; set; }
        /// <summary>While true, Aim cannot be turned on (a skill owns LT).</summary>
        public bool BlockAim { get; set; }

        private Coroutine pendingMove;

        private V6RangedAnimatorBridge Bridge
        {
            get
            {
                if (v6Bridge == null) v6Bridge = GetComponent<V6RangedAnimatorBridge>();
                return v6Bridge;
            }
        }

        /// <summary>Is the active weapon animated by the v6 ranged states?</summary>
        public bool CurrentIsV6 => Weapon != null && V6RangedAnimatorBridge.IsV6Weapon(Weapon);

        public override int WeaponType
        {
            get => base.WeaponType;
            set => base.WeaponType = (hideArmPoseForV6 && value != 0 && CurrentIsV6) ? 0 : value;
        }

        public override void TryDrawWeaponAnims()
        {
            if (!HasAnimal || !CurrentIsV6) { base.TryDrawWeaponAnims(); return; }

            var w = Weapon;
            Bridge?.BeginDraw(w);
            var info = w.GetComponent<V6RangedWeapon>();
            float delay = info != null && info.equipDelay >= 0f ? info.equipDelay : defaultEquipDelay;
            StartMove(MoveAfter(delay, w, true));
        }

        public override void TryStoreWeaponAnims()
        {
            if (!HasAnimal || !CurrentIsV6) { base.TryStoreWeaponAnims(); return; }

            StoreWeapon = true;
            var w = Weapon;
            Bridge?.BeginHolster();
            var info = w.GetComponent<V6RangedWeapon>();
            float delay = info != null && info.holsterDelay >= 0f ? info.holsterDelay : defaultHolsterDelay;
            StartMove(MoveAfter(delay, w, false));
        }

        // ---------- Carry spots (2026-11-22): back / belt per weapon type, see -Combat\Carry ----------
        [Header("Carry spots (back / belt)")]
        [Tooltip("Move stored weapons to the back or belt point from Weapon Carry Rules / the weapon's Weapon Carry. Off = stock Malbers slots.")]
        public bool useCarrySpots = true;
        [Tooltip("Body points for back / belt. Empty = this character's Weapon Carry Spots, else auto from the holster slots.")]
        public WeaponCarrySpots carrySpots;

        private WeaponCarrySpots Spots
        {
            get
            {
                if (carrySpots == null) carrySpots = GetComponentInChildren<WeaponCarrySpots>(true);
                if (carrySpots == null) carrySpots = gameObject.AddComponent<WeaponCarrySpots>();
                carrySpots.AutoFill(this);
                return carrySpots;
            }
        }

        private bool IsStoreSlot(Transform t)
        {
            if (t == null || holsters == null) return false;
            foreach (var h in holsters) if (h.Slots != null && h.Slots.Contains(t)) return true;
            return false;
        }

        public override void SetWeaponParent(MWeapon weapon, Transform parent)
        {
            if (useCarrySpots && weapon != null && IsStoreSlot(parent))
            {
                var spot = WeaponCarry.SpotOf(weapon);
                if (spot.HasValue)
                {
                    var t = Spots.Get(!(weapon is MMelee), spot.Value);
                    if (t != null)
                    {
                        parent = t;
                        var c = weapon.GetComponent<WeaponCarry>();
                        if (c != null) c.ApplyOffset(weapon, spot.Value);
                    }
                }
            }
            base.SetWeaponParent(weapon, parent);
        }

        public override void PrepareHolsters()
        {
            base.PrepareHolsters();
            if (useCarrySpots && isActiveAndEnabled) StartCoroutine(PlaceStoredWeapons());
        }

        // Malbers parents prepared weapons straight to the slot one frame later; move them to their carry spot after that.
        private IEnumerator PlaceStoredWeapons()
        {
            yield return null;
            yield return null;
            if (holsters == null) yield break;
            foreach (var h in holsters)
            {
                var w = h.Weapon;
                if (w == null || w.IsEquipped || w.transform.parent == null || !IsStoreSlot(w.transform.parent)) continue;
                SetWeaponParent(w, w.transform.parent);
                w.transform.SetLocalTransform(w.HolsterOffset);
            }
        }

        // ---------- Grip / off-hand IK (2026-11-22) ----------
        // The weapon hand is parented to the weapon, so it always follows it. The off hand goes onto the weapon's
        // Malbers IK Hand point only while swinging (melee attack) or aiming / shooting a two-handed gun.
        // Grip Unset (weapon + rules) = stock Malbers two-hand IK, nothing changed.
        [Header("Grip (off-hand IK)")]
        [Tooltip("This character holds Switchable weapons (swords, katanas, axes, hammers, bats) with two hands.")]
        public bool switchableTwoHanded = true;
        [Tooltip("How fast the off hand blends onto / off the weapon (weight per second).")]
        [Min(0.1f)] public float offHandBlendSpeed = 8f;

        private float offHandWeight;

        /// <summary>Does the current weapon use both hands on this character? Null = grip unset (stock behaviour).</summary>
        public bool? CurrentTwoHanded
        {
            get
            {
                var g = WeaponCarry.GripOf(Weapon);
                if (g == GripMode.Unset) return null;
                return g == GripMode.TwoHanded || (g == GripMode.Switchable && switchableTwoHanded);
            }
        }

        protected override void Do_2Hands_IK(int layer)
        {
            var two = CurrentTwoHanded;
            if (!two.HasValue) { base.Do_2Hands_IK(layer); return; }

            var point = Weapon.IKHandLeft != null && Weapon.IKHandRight != null ? Weapon.IKHandPoint : null;
            bool want = two.Value && point != null && !DrawWeapon && !StoreWeapon && (IsAttacking || Aim);
            offHandWeight = Mathf.MoveTowards(offHandWeight, want ? 1f : 0f, offHandBlendSpeed * Time.deltaTime);
            IK2HandsWeight = offHandWeight;
            if (offHandWeight <= 0f || point == null) return;

            var goal = Weapon.IsRightHanded ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
            Anim.SetIKPosition(goal, point.position);
            Anim.SetIKPositionWeight(goal, offHandWeight);
            Anim.SetIKRotation(goal, point.rotation);
            Anim.SetIKRotationWeight(goal, offHandWeight);
        }

        public override void Holster_Equip(int HolsterID)
        {
            if (TrySecondPress(HolsterID)) return;
            base.Holster_Equip(HolsterID);
        }

        /// <summary>Second press of the drawn v6 weapon's own holster button. True = handled, do not store.</summary>
        private bool TrySecondPress(int holsterID)
        {
            if (Weapon is MMelee && CombatMode && !DrawWeapon && !StoreWeapon && Weapon.HolsterID == holsterID
                && meleeSecondPressHolsters != null && System.Array.IndexOf(meleeSecondPressHolsters, holsterID) >= 0)
            {
                OnOffhandMeleeRequest.Invoke(Weapon.gameObject);
                return true;
            }
            if (!CurrentIsV6 || !CombatMode || DrawWeapon || StoreWeapon) return false;
            if (Weapon.HolsterID != holsterID) return false;
            if (secondPressHolsters != null && secondPressHolsters.Length > 0 && System.Array.IndexOf(secondPressHolsters, holsterID) < 0) return false;

            var b = Bridge;
            if (b == null || !b.Drawn) return false;

            switch ((V6RangedType)b.CurrentType)
            {
                case V6RangedType.AutoRifle:
                    if (b.ToggleFireMode()) OnFireModeChanged.Invoke(b.FireMode);
                    break;
                case V6RangedType.Handgun:
                    OnOffhandDrawRequest.Invoke(Weapon.gameObject);
                    break;
                default:
                    break; // other ranged types: second press does nothing
            }
            return true;
        }

        public override void MainAttack(int Branch)
        {
            if (BlockAttacks) return;
            if (TryMeleeSpecial(Branch)) return;
            base.MainAttack(Branch);
        }

        /// <summary>Jump / Roll / Run attacks of a melee weapon with <see cref="MeleeSpecialAttacks"/>.</summary>
        private bool TryMeleeSpecial(int branch)
        {
            if (!HasAnimal || !(Weapon is MMelee) || !CombatMode || DrawWeapon || StoreWeapon) return false;
            var sp = Weapon.GetComponent<MeleeSpecialAttacks>();
            if (sp == null || Weapon.WeaponType == null) return false;
            int ability = sp.Pick(animal, branch);
            if (ability <= 0) return false;
            if (!animal.Mode_ForceActivate(Weapon.WeaponType.ID, ability)) return false;
            OnAttackStart.Invoke(Weapon.gameObject);
            return true;
        }

        public override void MainAttackReleased()
        {
            if (BlockAttacks) return;
            base.MainAttackReleased();
        }

        public override bool Aim
        {
            get => base.Aim;
            protected set
            {
                if (value && BlockAim) return;
                base.Aim = value;
            }
        }

        protected override void DoAimAnimations()
        {
            if (CurrentIsV6) return; // v6 "Aim" bool is mirrored by the bridge
            base.DoAimAnimations();
        }

        protected override void DoReloadAnimations()
        {
            if (CurrentIsV6) return; // bridge triggers RangedReload from OnWeaponAction(Reload)
            base.DoReloadAnimations();
        }

        protected override void DoWeaponAttackAnims()
        {
            if (Weapon is MShootable && CurrentIsV6) return; // bridge triggers RangedFire from OnWeaponAction(Attack)
            base.DoWeaponAttackAnims();
        }

        private void StartMove(IEnumerator routine)
        {
            if (pendingMove != null) StopCoroutine(pendingMove);
            pendingMove = StartCoroutine(routine);
        }

        private IEnumerator MoveAfter(float delay, MWeapon w, bool equip)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            pendingMove = null;
            if (Weapon != w) yield break; // something else changed the weapon meanwhile
            if (equip) { if (DrawWeapon) Equip_Fast(); }
            else { if (StoreWeapon) UnEquip_Fast(); }
        }

        protected override void OnDisable()
        {
            if (pendingMove != null) { StopCoroutine(pendingMove); pendingMove = null; }
            base.OnDisable();
        }
    }
}

