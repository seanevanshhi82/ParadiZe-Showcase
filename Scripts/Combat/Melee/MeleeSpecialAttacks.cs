using MalbersAnimations;
using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Context attacks for a Malbers melee weapon (goes on the weapon, next to MMelee).
    /// When the attack button is pressed, <see cref="V6WeaponManager"/> asks this component first:
    ///  - airborne (Jump / Fall state)  -> Jump attack
    ///  - while the Roll (Dodge) mode is playing -> Roll attack
    ///  - sprinting and moving -> Run attack
    /// Branch 0 = RT (Malbers MainAttack) = Strong, branch 1 = RB (SecondAttack) = Light.
    /// Values are ability indices inside the weapon's Malbers mode (Katana mode). 0 = no special, normal combo.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Melee Special Attacks")]
    public class MeleeSpecialAttacks : MonoBehaviour
    {
        [Header("Strong (RT, branch 0)")]
        public int strongJump = 8;
        public int strongRoll = 12;
        public int strongRun = 10;

        [Header("Light (RB, branch 1)")]
        public int lightJump = 7;
        public int lightRoll = 11;
        public int lightRun = 9;

        [Header("Context")]
        [Tooltip("Malbers State IDs that count as airborne (2 = Jump, 3 = Fall).")]
        public int[] airStates = { 2, 3 };
        [Tooltip("Malbers Mode ID of the roll (5 = Dodge, on B / Button East).")]
        public int rollModeID = 5;
        [Tooltip("Run attack needs Sprint held. Off = any forward movement above runSpeed.")]
        public bool runNeedsSprint = true;
        [Tooltip("Vertical speed needed for the Run attack when runNeedsSprint is off (Malbers scale: walk 1, run 2, sprint 3).")]
        public float runSpeed = 1.5f;

        /// <summary>Ability index for the current context, or 0 for the normal combo.</summary>
        public int Pick(MAnimal animal, int branch)
        {
            if (animal == null) return 0;
            bool strong = branch == 0;

            int state = animal.ActiveStateID != null ? animal.ActiveStateID.ID : -1;
            if (airStates != null && System.Array.IndexOf(airStates, state) >= 0)
                return strong ? strongJump : lightJump;

            var mode = animal.ActiveMode;
            if (mode != null && mode.ID != null && mode.ID.ID == rollModeID)
                return strong ? strongRoll : lightRoll;

            bool running = runNeedsSprint ? (animal.Sprint && animal.MovementDetected) : animal.VerticalSmooth >= runSpeed;
            if (running) return strong ? strongRun : lightRun;

            return 0;
        }
    }
}
