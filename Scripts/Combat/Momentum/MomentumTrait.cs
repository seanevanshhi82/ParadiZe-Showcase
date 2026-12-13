// ParadiZe trait slot for Momentum (Claude 2026-11-19). One asset per trait (Create > ParadiZe > Momentum Trait); put traits in a
// character's Momentum > Traits list. Sean's full list comes later; starter stubs: Loner, Born Leader, Team Player, Opportunist
// (menu ParadiZe > Combat > Momentum > Create Starter Traits). All multipliers stack (multiply), bonuses add.
using UnityEngine;

namespace ParadiZe.Combat.Advantage
{
    [CreateAssetMenu(menuName = "ParadiZe/Momentum Trait", fileName = "New Trait")]
    public class MomentumTrait : ScriptableObject
    {
        public string displayName;
        [TextArea] public string description;

        [Header("Weight")]
        [Tooltip("Multiplies this character's Combat Prowess / Threat Level weight.")]
        [Min(0f)] public float weightMultiplier = 1f;

        [Header("Support")]
        [Tooltip("How much this character boosts nearby allies' meters (Born Leader / Team Player > 1).")]
        [Min(0f)] public float supportGivenMultiplier = 1f;
        [Tooltip("How much allies near this character boost its own meter (Loner < 1, Team Player > 1).")]
        [Min(0f)] public float supportReceivedMultiplier = 1f;
        [Tooltip("Score added while no ally is in close support (Loner).")]
        public float soloScoreBonus = 0f;

        [Header("With a buddy (an ally in close support) - for crit / status stages")]
        [Tooltip("Crit chance added while fighting alongside a buddy (Opportunist). Read by Momentum.CritChanceBonus.")]
        [Range(0f, 1f)] public float critChanceWithBuddy = 0f;
        [Tooltip("Status-effect chance added while fighting alongside a buddy (Opportunist). Read by Momentum.StatusChanceBonus.")]
        [Range(0f, 1f)] public float statusChanceWithBuddy = 0f;

        [Header("Squad")]
        [Tooltip("Experienced Leader: while this character leads the player squad, followers walk in formation. Otherwise they follow in a loose random pattern.")]
        public bool experiencedLeader = false;

        public string Name => string.IsNullOrEmpty(displayName) ? name : displayName;
    }
}
