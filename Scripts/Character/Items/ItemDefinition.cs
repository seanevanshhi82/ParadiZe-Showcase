// 2026-12-13 Claude: ported to ParadiZe (same script GUID). Trimmed: the light (SurvivorLight), ammo (AmmoDefinition) and explosive
// links are left out until those systems are ported - afflictions / remedies only need the item itself.
// Item definition (2026-10-18, ported unchanged from Docs/-Scripts/Items/ItemDefinition.cs - same script GUID, so every item asset in
// Assets/-Data/Weapons/Items keeps its values). One lootable / carryable item; stacks in a survivor's Inventory (SurvivorInteract).
using UnityEngine;

namespace ItsNotSoBad
{
    public enum ItemCategory { Medical = 0, Food = 1, Ammo = 2, Utility = 3, Comfort = 4, Misc = 5, Explosive = 6 }

    [CreateAssetMenu(fileName = "Item", menuName = "Honestly/Items/Item Definition")]
    public class ItemDefinition : ScriptableObject
    {
        public string itemName;
        public ItemCategory category = ItemCategory.Misc;
        public Sprite icon;
        [TextArea] public string description;
        public int maxStackSize = 99;

        [Header("Food / drink (SurvivorRelax needs)")]
        [Tooltip("How much of an empty stomach one fills (0-1: a meal ~0.4, a snack ~0.1).")]
        [Range(0f, 1f)] public float nutrition;
        [Tooltip("How much thirst one quenches (0-1: a water bottle ~0.5). Below 0 = dehydrates (liquor).")]
        [Range(-0.5f, 1f)] public float hydration;
        [Tooltip("Morale (Comfort need) it gives (0-1).")]
        [Range(0f, 1f)] public float morale;
        [Tooltip("Clears a migraine (pain killers).")]
        public bool curesMigraine;
        [Tooltip("Medicine / cure: the remedy it applies when used (Afflictions). Empty = none.")]
        public RemedyDefinition remedy = null;

        public float weight;
        [Header("Burn / fire (optional)")]
        [Tooltip("Matches / lighters (burning bodies later).")]
        public bool canIgnite = false;
    }

    /// <summary> Some of one item. </summary>
    [System.Serializable]
    public struct ItemStack
    {
        public ItemDefinition item; public int count;
        public bool IsValid => item != null && count > 0;
    }
}
