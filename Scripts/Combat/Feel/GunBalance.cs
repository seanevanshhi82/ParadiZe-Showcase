// ParadiZe gun balance (Claude 2026-11-18, Sean's numbers). One asset (Assets/-Scripts/-Combat/Feel/Resources/Gun Balance.asset)
// sets damage per bullet and cooldowns for every gun class; Gun Feel applies it to each Malbers gun at runtime (the prefab's own
// Malbers Rate / damage stay in the prefab, untouched - untick "Use Gun Balance" on a gun's Gun Feel to use those instead).
// Sean's order: damage per bullet sniper > shotgun slug > semi rifle > auto rifle bullet > pistol (weakest);
//   buckshot most total damage at close range; a full 3-round burst beats one semi shot.
// Heavy Weapons (2026-12-10): slowest (2.5 s), big slow projectile, area blast on impact.
// Cooldowns: sniper 1.0, shotgun 0.75, semi 0.4, burst 0.4 (between bursts), pistol 0.4.
// Full-auto: heat builds per shot (bursts add none) and spread grows left / right only (never up / down) while held.
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    public enum GunClass { Pistol, SemiAutoRifle, AutoRifle, Shotgun, Sniper, Heavy }   // Heavy added 2026-12-10

    [System.Serializable]
    public class GunClassStats
    {
        [Tooltip("Damage of one bullet.")] [Min(0f)] public float damage = 10f;
        [Tooltip("Seconds between shots (Malbers Rate).")] [Min(0.02f)] public float cooldown = 0.4f;
        [Tooltip("Base spread, degrees left / right.")] [Range(0f, 10f)] public float spread = 0.5f;
    }

    [CreateAssetMenu(menuName = "ParadiZe/Gun Balance", fileName = "Gun Balance")]
    public class GunBalance : ScriptableObject
    {
        public GunClassStats pistol = new GunClassStats { damage = 12f, cooldown = 0.4f, spread = 1.0f };
        public GunClassStats semiAutoRifle = new GunClassStats { damage = 30f, cooldown = 0.4f, spread = 0.4f };
        [Tooltip("Auto rifle: damage per bullet and the full-auto gap between bullets. A 3-round burst = 3 x damage.")]
        public GunClassStats autoRifle = new GunClassStats { damage = 14f, cooldown = 0.1f, spread = 0.6f };
        [Tooltip("Shotgun with a Slug: one heavy bullet.")]
        public GunClassStats shotgunSlug = new GunClassStats { damage = 55f, cooldown = 0.75f, spread = 0.3f };
        public GunClassStats sniper = new GunClassStats { damage = 90f, cooldown = 1.0f, spread = 0.05f };
        [Tooltip("Heavy Weapons (launchers, blasters): direct-hit damage of the big projectile, slowest cooldown. (Claude 2026-12-10)")]
        public GunClassStats heavy = new GunClassStats { damage = 120f, cooldown = 2.5f, spread = 0.2f };

        [Header("Heavy Weapons (Claude 2026-12-10)")]
        [Tooltip("Blast radius (m) around the impact. 0 = no area damage.")]
        [Min(0f)] public float heavyBlastRadius = 3.5f;
        [Tooltip("Area damage at the centre of the blast; falls off to heavyBlastEdge x this at the edge.")]
        [Min(0f)] public float heavyBlastDamage = 80f;
        [Range(0f, 1f)] public float heavyBlastEdge = 0.25f;
        [Tooltip("Knockback strength given to infected caught in the blast.")]
        [Min(0f)] public float heavyBlastForce = 6f;
        [Tooltip("Projectile size multiplier (the round itself and its trail).")]
        [Min(1f)] public float heavyProjectileScale = 3f;
        [Tooltip("Projectile speed multiplier (under 1 = a slower, visible round).")]
        [Range(0.1f, 1f)] public float heavyProjectileSpeed = 0.5f;
        [Tooltip("Blast effect spawned at the impact (empty = none).")]
        public GameObject heavyBlastEffect;

        [Header("Shotgun buckshot")]
        [Tooltip("Damage of the centre (Malbers) pellet and of every extra pellet, at full strength.")]
        [Min(0f)] public float pelletDamage = 7f;
        [Tooltip("Extra pellets per blast (16 with the centre one: 16 x 7 = 112 if they all hit up close).")]
        [Range(0, 30)] public int pellets = 15;
        [Range(1f, 45f)] public float pelletCone = 18f;
        [Min(0.02f)] public float shotgunCooldown = 0.75f;

        [Header("Auto rifle burst")]
        [Tooltip("Gap between the bullets inside one burst.")]
        [Min(0.02f)] public float burstInterval = 0.08f;
        [Tooltip("Cooldown after a burst before the next one.")]
        [Min(0.02f)] public float burstCooldown = 0.4f;

        [Header("Full-auto bloom (left / right only)")]
        [Tooltip("Extra spread added per bullet of continuous fire.")]
        [Range(0f, 3f)] public float bloomPerShot = 0.6f;
        [Range(0f, 30f)] public float maxBloom = 9f;
        [Tooltip("Degrees per second the bloom shrinks once the trigger is let go.")]
        [Min(0f)] public float bloomRecovery = 20f;

        [Header("Full-auto overheat (bursts add no heat)")]
        [Tooltip("Heat added per full-auto bullet (1 = overheated). 0.06 = about 17 bullets in a row.")]
        [Range(0f, 0.5f)] public float heatPerShot = 0.06f;
        [Tooltip("Heat lost per second while not firing.")]
        [Min(0f)] public float coolPerSecond = 0.5f;
        [Tooltip("Seconds after the last shot before it starts cooling.")]
        [Min(0f)] public float coolDelay = 0.25f;
        [Tooltip("Locked out until heat falls to this.")]
        [Range(0f, 1f)] public float unlockAt = 0.3f;

        static GunBalance cached; static bool tried;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { cached = null; tried = false; }
        /// <summary> Resources/Gun Balance. </summary>
        public static GunBalance Default { get { if (!tried) { tried = true; cached = Resources.Load<GunBalance>("Gun Balance"); } return cached; } }

        public GunClassStats Get(GunClass c) => c switch
        {
            GunClass.Pistol => pistol, GunClass.SemiAutoRifle => semiAutoRifle, GunClass.AutoRifle => autoRifle,
            GunClass.Shotgun => shotgunSlug, GunClass.Heavy => heavy, _ => sniper,
        };
    }
}
