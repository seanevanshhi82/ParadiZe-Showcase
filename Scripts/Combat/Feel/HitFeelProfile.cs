// ParadiZe hit feel numbers (Claude 2026-11-18). One asset is shared by many characters (e.g. "Infected Hit Feel",
// "Human Hit Feel"); a Hit Feedback component on each character points at one. Create: Assets > Create > ParadiZe > Hit Feel Profile.
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    [System.Serializable]
    public class HitTierSettings
    {
        public string label;
        [Tooltip("Hit stop: attacker + victim Animators freeze this many frames (at 60 fps). Light 2-4, medium 4-8, heavy 8-15.")]
        [Range(0f, 20f)] public float hitStopFrames = 3f;
        [Tooltip("Freeze the attacker too (the 'weapon bites in' feel). Off = only the victim stops.")]
        public bool freezeAttacker = true;

        [Header("Mesh pop")]
        [Tooltip("Victim swells by this much for a moment (0.06 = 6%).")]
        [Range(0f, 0.3f)] public float pop = 0.05f;
        [Min(0.01f)] public float popTime = 0.1f;

        [Header("Directional flinch")]
        [Tooltip("Upper body bends away from the hit by this many degrees, then springs back.")]
        [Range(0f, 45f)] public float flinchAngle = 8f;
        [Min(0.01f)] public float flinchTime = 0.2f;

        [Header("Stagger (push back)")]
        [Tooltip("Metres the victim slides along the hit direction.")]
        [Range(0f, 3f)] public float knockback = 0.1f;
        [Min(0.01f)] public float knockbackTime = 0.12f;

        [Header("Impact flash")]
        [Range(0f, 1f)] public float flash = 0.5f;
        [Min(0.01f)] public float flashTime = 0.08f;

        [Header("Camera (only when the player is the attacker or the victim)")]
        [Min(0f)] public float shake = 0.03f;
        [Tooltip("Metres the camera is punched along the hit direction; it snaps back over Kick Return.")]
        [Min(0f)] public float kick = 0.05f;
        [Min(0.02f)] public float kickReturn = 0.12f;

        [Header("Audio / particles")]
        [Range(0f, 2f)] public float volume = 1f;
        [Tooltip("Blood / impact particle size multiplier.")]
        [Min(0f)] public float particleScale = 1f;
        [Tooltip("Play the heavy sweetener layer (bone crunch / thud).")]
        public bool sweetener = false;

        public static HitTierSettings Make(string l, float stop, float pop, float flinch, float push, float flash, float shake, float kick, float vol, float ps, bool sweet)
            => new HitTierSettings { label = l, hitStopFrames = stop, pop = pop, flinchAngle = flinch, knockback = push, flash = flash, shake = shake, kick = kick, volume = vol, particleScale = ps, sweetener = sweet,
                popTime = 0.08f + pop, flinchTime = 0.15f + flinch * 0.01f, knockbackTime = 0.1f + push * 0.15f, kickReturn = 0.1f + kick * 0.4f };
    }

    [CreateAssetMenu(menuName = "ParadiZe/Hit Feel Profile", fileName = "Hit Feel Profile")]
    public class HitFeelProfile : ScriptableObject
    {
        [Header("Tiers (melee picks Light / Medium / Heavy from the attack; guns use Ranged)")]
        public HitTierSettings light = HitTierSettings.Make("Light", 3f, 0.04f, 7f, 0.08f, 0.45f, 0.03f, 0.04f, 0.8f, 0.8f, false);
        public HitTierSettings medium = HitTierSettings.Make("Medium", 6f, 0.07f, 13f, 0.25f, 0.6f, 0.07f, 0.1f, 1f, 1f, false);
        public HitTierSettings heavy = HitTierSettings.Make("Heavy", 11f, 0.11f, 22f, 0.6f, 0.8f, 0.16f, 0.25f, 1.15f, 1.4f, true);
        public HitTierSettings ranged = HitTierSettings.Make("Ranged", 0f, 0.03f, 6f, 0.05f, 0.4f, 0f, 0f, 0.9f, 0.8f, false);

        [Tooltip("Tier used when the attacker is not a Malbers melee user (an infected bite / swipe, a trap...).")]
        public HitTier nonWeaponTier = HitTier.Medium;

        [Header("Victim sounds (layered: body + sweetener; the weapon adds its own layer)")]
        [Tooltip("Body / flesh impact.")]
        public SoundLayer bodySound = new SoundLayer();
        [Tooltip("Heavy-tier extra (bone crunch, deep thud).")]
        public SoundLayer sweetenerSound = new SoundLayer { pitch = new Vector2(0.85f, 1.0f) };
        [Tooltip("Hurt voice (grunt / infected snarl). Chance per hit below.")]
        public SoundLayer voiceSound = new SoundLayer { pitch = new Vector2(0.9f, 1.1f) };
        [Range(0f, 1f)] public float voiceChance = 0.5f;
        [Range(0f, 1f)] public float spatialBlend = 0.6f;

        [Header("Victim particles")]
        [Tooltip("Blood (or sparks for armour) spawned at the hit point, facing along the hit.")]
        public GameObject bloodPrefab;
        [Tooltip("Extra burst on heavy hits (empty = the blood prefab bigger).")]
        public GameObject heavyBloodPrefab;
        [Min(0.1f)] public float particleLife = 2f;

        [Header("Impact flash")]
        public Color flashColor = new Color(1f, 0.92f, 0.85f);

        public HitTierSettings Get(HitTier t) => t switch { HitTier.Light => light, HitTier.Heavy => heavy, HitTier.Ranged => ranged, _ => medium };
    }
}
