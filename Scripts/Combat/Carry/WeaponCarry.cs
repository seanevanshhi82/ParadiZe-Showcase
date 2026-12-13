using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>Where a holstered weapon is worn on the body.</summary>
    public enum CarrySpot { Belt = 0, Back = 1 }

    /// <summary>Weapon types used by the carry rules (Resources/Weapon Carry Rules).</summary>
    public enum CarryType { Auto = 0, Knife, Handgun, Bat, Hammer, Rifle, SniperRifle, Shotgun, Katana, Sword, Axe, Spear, Bow, Other }

    /// <summary>How a weapon is held. Unset = ignored (stock Malbers hand IK, nothing changed).
    /// Switchable = the character decides (V6WeaponManager.switchableTwoHanded).</summary>
    public enum GripMode { Unset = 0, OneHanded = 1, TwoHanded = 2, Switchable = 3 }

    /// <summary>
    /// Per-weapon carry setting (2026-11-22). Put on a weapon prefab (Malbers MWeapon).
    /// Type picks the default spot from Weapon Carry Rules; Spot overrides it for this one weapon.
    /// The D-pad button (Malbers holster ID) does not change, only where the weapon sits when stored.
    /// Weapons without this component are guessed from their v6 ranged type / Malbers WeaponID / name.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Weapon Carry")]
    [DisallowMultipleComponent]
    public class WeaponCarry : MonoBehaviour
    {
        public enum SpotChoice { TypeDefault = 0, Back = 1, Belt = 2 }

        [Tooltip("Weapon type for the carry rules. Auto = guess at runtime.")]
        public CarryType type = CarryType.Auto;
        [Tooltip("TypeDefault = use Weapon Carry Rules for the type. Back / Belt = this weapon always goes there.")]
        public SpotChoice spot = SpotChoice.TypeDefault;
        [Tooltip("Unset = use the type's grip from Weapon Carry Rules (Unset there too = ignored). One / Two handed / Switchable overrides it.")]
        public GripMode grip = GripMode.Unset;

        [Header("Offsets (local to the spot). Off = keep the Malbers Holster Offset.")]
        public bool customBackOffset;
        public Vector3 backPosition;
        public Vector3 backRotation;
        public bool customBeltOffset;
        public Vector3 beltPosition;
        public Vector3 beltRotation;

        private bool hasOriginal;
        private TransformOffset original;

        /// <summary>Sets the weapon's HolsterOffset for the given spot (Malbers applies it right after parenting).</summary>
        public void ApplyOffset(MWeapon weapon, CarrySpot s)
        {
            if (!hasOriginal) { original = weapon.HolsterOffset; hasOriginal = true; }
            var o = original;
            if (s == CarrySpot.Back && customBackOffset) { o.Position = backPosition; o.Rotation = backRotation; }
            else if (s == CarrySpot.Belt && customBeltOffset) { o.Position = beltPosition; o.Rotation = beltRotation; }
            weapon.HolsterOffset = o;
        }

        // ---------- resolving ----------

        /// <summary>Carry type of a weapon: the component's type, else a guess.</summary>
        public static CarryType TypeOf(MWeapon w)
        {
            if (w == null) return CarryType.Other;
            var c = w.GetComponent<WeaponCarry>();
            if (c != null && c.type != CarryType.Auto) return c.type;
            return Guess(w);
        }

        /// <summary>Spot for a weapon, or null when nothing is known (Malbers holster slot is kept).</summary>
        public static CarrySpot? SpotOf(MWeapon w)
        {
            if (w == null) return null;
            var c = w.GetComponent<WeaponCarry>();
            if (c != null && c.spot == SpotChoice.Back) return CarrySpot.Back;
            if (c != null && c.spot == SpotChoice.Belt) return CarrySpot.Belt;
            var t = TypeOf(w);
            if (t == CarryType.Other || t == CarryType.Auto) return null;
            return WeaponCarryRules.SpotFor(t);
        }

        /// <summary>Grip of a weapon: the component's grip, else the type's rule, else Unset (ignored).</summary>
        public static GripMode GripOf(MWeapon w)
        {
            if (w == null) return GripMode.Unset;
            var c = w.GetComponent<WeaponCarry>();
            if (c != null && c.grip != GripMode.Unset) return c.grip;
            return WeaponCarryRules.GripFor(TypeOf(w));
        }

        public static CarryType Guess(MWeapon w)
        {
            var v6 = w.GetComponent<V6RangedWeapon>();
            if (v6 != null)
                switch (v6.type)
                {
                    case V6RangedType.Handgun: case V6RangedType.TwoHandguns: return CarryType.Handgun;
                    case V6RangedType.Shotgun: return CarryType.Shotgun;
                    case V6RangedType.Sniper: return CarryType.SniperRifle;
                    case V6RangedType.SemiAutoRifle: case V6RangedType.AutoRifle: return CarryType.Rifle;
                    case V6RangedType.Bow: return CarryType.Bow;
                }
            if (w is MBow) return CarryType.Bow;

            string n = w.name.ToLowerInvariant();
            if (Has(n, "knife", "cleaver", "dagger", "machete", "shiv")) return CarryType.Knife;
            if (Has(n, "katana")) return CarryType.Katana;
            if (Has(n, "sword", "blade")) return CarryType.Sword;
            if (Has(n, "hammer", "mallet", "sledge")) return CarryType.Hammer;
            if (Has(n, "axe", "ax1", "hatchet")) return CarryType.Axe;
            if (Has(n, "bat", "club", "pipe")) return CarryType.Bat;
            if (Has(n, "spear", "pike")) return CarryType.Spear;
            if (Has(n, "sniper")) return CarryType.SniperRifle;
            if (Has(n, "shotgun")) return CarryType.Shotgun;
            if (Has(n, "rifle", "ar15", "m4")) return CarryType.Rifle;
            if (Has(n, "pistol", "glock", "handgun", "revolver")) return CarryType.Handgun;

            string id = w.WeaponType != null ? w.WeaponType.name.ToLowerInvariant() : "";
            if (id.Contains("pistol")) return CarryType.Handgun;
            if (id.Contains("rifle") || id.Contains("gun")) return CarryType.Rifle;
            if (id.Contains("katana")) return CarryType.Katana;
            if (id.Contains("axe")) return CarryType.Axe;
            if (id.Contains("spear")) return CarryType.Spear;
            if (id.Contains("bow")) return CarryType.Bow;
            return CarryType.Other;
        }

        private static bool Has(string n, params string[] keys)
        {
            foreach (var k in keys) if (n.Contains(k)) return true;
            return false;
        }
    }
}
