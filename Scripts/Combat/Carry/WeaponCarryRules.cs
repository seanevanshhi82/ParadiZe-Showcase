using System.Collections.Generic;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Default carry spot per weapon type (2026-11-22). Asset: Resources/Weapon Carry Rules.asset
    /// (menu ParadiZe > Combat > Weapon Carry > Select Rules creates it). Sean's rule: bats, hammers,
    /// rifles, sniper rifles, shotguns on the back; knives and handguns on the belt; katanas, swords and
    /// axes are a choice (set them here). A WeaponCarry on a weapon can override its own spot.
    /// </summary>
    [CreateAssetMenu(menuName = "ParadiZe/Combat/Weapon Carry Rules", fileName = "Weapon Carry Rules")]
    public class WeaponCarryRules : ScriptableObject
    {
        [System.Serializable]
        public class Rule
        {
            public CarryType type;
            public CarrySpot spot;
            [Tooltip("Unset = ignored (stock Malbers IK). Switchable = the character decides (V6WeaponManager.switchableTwoHanded).")]
            public GripMode grip;
            public Rule(CarryType t, CarrySpot s, GripMode g = GripMode.Unset) { type = t; spot = s; grip = g; }
        }

        public List<Rule> rules = Defaults();

        public static List<Rule> Defaults() => new List<Rule>
        {
            new Rule(CarryType.Bat, CarrySpot.Back, GripMode.Switchable),
            new Rule(CarryType.Hammer, CarrySpot.Back, GripMode.Switchable),
            new Rule(CarryType.Rifle, CarrySpot.Back, GripMode.TwoHanded),
            new Rule(CarryType.SniperRifle, CarrySpot.Back, GripMode.TwoHanded),
            new Rule(CarryType.Shotgun, CarrySpot.Back, GripMode.TwoHanded),
            new Rule(CarryType.Knife, CarrySpot.Belt, GripMode.OneHanded),
            new Rule(CarryType.Handgun, CarrySpot.Belt, GripMode.OneHanded),
            // Sean's choice per type (either works):
            new Rule(CarryType.Katana, CarrySpot.Belt, GripMode.Switchable),
            new Rule(CarryType.Sword, CarrySpot.Belt, GripMode.Switchable),
            new Rule(CarryType.Axe, CarrySpot.Back, GripMode.Switchable),
            // not in Sean's list, long weapons:
            new Rule(CarryType.Spear, CarrySpot.Back, GripMode.TwoHanded),
            new Rule(CarryType.Bow, CarrySpot.Back),
        };

        private static WeaponCarryRules cached;
        private static bool loaded;

        public static WeaponCarryRules Instance
        {
            get
            {
                if (!loaded || cached == null) { cached = Resources.Load<WeaponCarryRules>("Weapon Carry Rules"); loaded = true; }
                return cached;
            }
        }

        public static CarrySpot? SpotFor(CarryType t)
        {
            var list = Instance != null ? Instance.rules : DefaultList;
            foreach (var r in list) if (r.type == t) return r.spot;
            return null;
        }

        public static GripMode GripFor(CarryType t)
        {
            var list = Instance != null ? Instance.rules : DefaultList;
            foreach (var r in list) if (r.type == t) return r.grip;
            return GripMode.Unset;
        }

        private static List<Rule> defaultList;
        private static List<Rule> DefaultList => defaultList ??= Defaults();
    }
}
