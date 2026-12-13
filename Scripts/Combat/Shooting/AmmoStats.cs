// Ammo Stats - 2026-11-21 Claude (Sean: "add an ammo stat to each character; AI should know when it is low and prefer melee").
// Per character. Start Ammo = spare rounds each of the character's guns starts with (sets the Malbers gun's Total Ammo when the
// game starts; -1 = leave the gun's own value). Current = the drawn gun's chamber + its spare rounds (or the best holstered gun).
// The squad AI reads IsLow: low ammo = melee first, guns only when enemies are close and it is outnumbered / badly hurt.
// Added by Character Setup (Survivor).
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    [AddComponentMenu("ParadiZe/Combat/Ammo Stats")]
    public class AmmoStats : MonoBehaviour
    {
        [Tooltip("Spare rounds every gun this character carries starts with (Malbers Total Ammo). -1 = keep each gun's own value.")]
        public int startAmmo = 60;
        [Tooltip("At or below this many rounds (chamber + spare) the AI counts as low on ammo and prefers melee.")]
        [Min(0)] public int lowAmmo = 15;
        [Tooltip("Low on ammo, the AI still shoots when at least this many enemies are within Danger Range of it.")]
        [Min(1)] public int outnumberedAt = 3;
        [Tooltip("Range (m) for counting enemies close in, for the rule above.")]
        [Min(1f)] public float dangerRange = 6f;
        [Tooltip("Below this health fraction the AI may use its gun even when low on ammo.")]
        [Range(0f, 1f)] public float desperateHealth = 0.3f;

        MWeaponManager wm;
        bool applied;

        void Start() { Apply(); }

        void Apply()
        {
            if (applied) return; applied = true;
            if (startAmmo < 0) return;
            foreach (var g in GetComponentsInChildren<MShootable>(true)) if (g != null && g.TotalAmmo != -1) g.TotalAmmo = startAmmo;
            if (wm == null) wm = GetComponentInChildren<MWeaponManager>(true);
            if (wm != null && wm.holsters != null)
                foreach (var h in wm.holsters) if (h != null && h.Weapon is MShootable s && s.TotalAmmo != -1) s.TotalAmmo = startAmmo;
        }

        /// <summary> Rounds left (chamber + spare) in the drawn gun, else the best holstered gun. int.MaxValue = infinite. 0 = no gun. </summary>
        public int Current
        {
            get
            {
                if (wm == null) wm = GetComponentInChildren<MWeaponManager>(true);
                if (wm == null) return 0;
                if (wm.CombatMode && wm.Weapon is MShootable drawn) return Count(drawn);
                int best = 0;
                if (wm.holsters != null) foreach (var h in wm.holsters) if (h != null && h.Weapon is MShootable s) best = Mathf.Max(best, Count(s));
                return best;
            }
        }

        static int Count(MShootable g) => g.TotalAmmo == -1 ? int.MaxValue : g.AmmoInChamber + Mathf.Max(0, g.TotalAmmo);

        public bool IsLow => Current <= lowAmmo;

        public static AmmoStats Of(Transform t) => t == null ? null : t.GetComponentInChildren<AmmoStats>();
    }
}
