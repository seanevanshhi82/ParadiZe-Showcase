// Runtime Turn settings (Claude 2026-11-19). Lives at Resources/Turn Settings.asset; defaults are used if it is missing.
using UnityEngine;

namespace ParadiZe.Infected
{
    [CreateAssetMenu(menuName = "ParadiZe/Infected/Turn Settings", fileName = "Turn Settings")]
    public class TurnSettings : ScriptableObject
    {
        [Tooltip("The Basic Infected template (same as Character Setup's Basic Infected: Infected Nurse). Its root / bone components and " +
                 "body-attached objects (hitboxes, ragdoll) are copied onto a survivor body when it turns. Empty = only switch survivor parts off.")]
        public GameObject infectedTemplate;

        [Tooltip("Components (type names) that stay ON when a survivor turns. Everything else on the survivor (input, squad AI, weapons, " +
                 "Combat Prowess side of Momentum, Corpse On Death...) is switched off, not deleted.")]
        public string[] keepEnabled =
        {
            "InfectedBehavior", "InfectedGroupMember", "Stats", "MDamageable", "HitFeedback", "Momentum", "Durability",
            "VisionCone", "RagdollDeathSwitch", "Tags", "Comment",
        };

        [Tooltip("Copy the template's Animator controller / root motion / culling onto the body.")]
        public bool copyAnimatorSettings = true;
        [Tooltip("Give the body the template's tag (Durability is by tag).")]
        public bool copyTag = true;
        public bool debugLog = true;

        static TurnSettings cached;
        public static TurnSettings Get()
        {
            if (cached == null) cached = Resources.Load<TurnSettings>("Turn Settings");
            if (cached == null) cached = CreateInstance<TurnSettings>();
            return cached;
        }
    }
}
