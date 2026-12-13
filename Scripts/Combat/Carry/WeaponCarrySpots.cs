using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// The body points a character wears stored weapons on (2026-11-22), used by V6WeaponManager.
    /// Empty fields are filled from the Malbers holster slots by name (hip / sheath = belt, "Back" = back).
    /// Guns and melee get separate points so a rifle and a bat on the back don't overlap.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Weapon Carry Spots")]
    [DisallowMultipleComponent]
    public class WeaponCarrySpots : MonoBehaviour
    {
        [Tooltip("Belt point for guns (e.g. ParadiZe Holster R Hip).")]
        public Transform rangedBelt;
        [Tooltip("Back point for guns (e.g. Holster Back 2).")]
        public Transform rangedBack;
        [Tooltip("Belt point for melee (e.g. ParadiZe Sheath L Hip).")]
        public Transform meleeBelt;
        [Tooltip("Back point for melee (e.g. Holster Back 1).")]
        public Transform meleeBack;

        public Transform Get(bool ranged, CarrySpot spot)
        {
            if (ranged) return spot == CarrySpot.Back ? (rangedBack ? rangedBack : meleeBack) : (rangedBelt ? rangedBelt : meleeBelt);
            return spot == CarrySpot.Back ? (meleeBack ? meleeBack : rangedBack) : (meleeBelt ? meleeBelt : rangedBelt);
        }

        /// <summary>Fill empty fields from the manager's holster slots. Returns how many were filled.</summary>
        public int AutoFill(MWeaponManager wm)
        {
            if (wm == null || wm.holsters == null) return 0;
            int n = 0;
            foreach (var h in wm.holsters)
            {
                if (h.Slots == null) continue;
                foreach (var s in h.Slots)
                {
                    if (s == null) continue;
                    string nm = s.name.ToLowerInvariant();
                    if (nm.Contains("back"))
                    {
                        if (nm.Contains("2")) { if (!rangedBack) { rangedBack = s; n++; } }
                        else if (!meleeBack) { meleeBack = s; n++; }
                    }
                    else if (nm.Contains("sheath") || nm.Contains("katana")) { if (!meleeBelt) { meleeBelt = s; n++; } }
                    else if (nm.Contains("hip") || nm.Contains("pistol")) { if (!rangedBelt) { rangedBelt = s; n++; } }
                }
            }
            return n;
        }
    }
}
