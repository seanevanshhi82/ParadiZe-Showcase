// ParadiZe Gun Feel (Claude 2026-11-18). Put it on a Malbers gun (MShootable). Each shot:
//  - muzzle flash (prefab, re-used, random roll + size) and a brief muzzle light at the Muzzle Point
//  - bullet trail: a TrailRenderer added to the fired Malbers projectile, starting at the muzzle
//  - Fire / Reload / Dry Fire sound slots (random clip, random pitch)
//  - camera shake + a quick kick opposite the shot that snaps back (player's gun only), sized per weapon
// Nothing in the Malbers weapon is removed: with a sound slot empty, Malbers' own Sounds entry still plays. With a slot
// filled and "Replace Malbers Sounds" ticked, the matching Malbers entry (Fire 2, Reload 3, Empty 4) is muted on this copy
// at runtime only (the prefab keeps it). Right-click the component > Apply Preset to load the Pistol / Rifle / Shotgun /
// Sniper numbers.
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    public enum GunPreset { Pistol, Rifle, Shotgun, Sniper, Custom, Heavy }   // Heavy added at the end (2026-12-10) so saved values keep

    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Gun Feel")]
    public class GunFeel : MonoBehaviour
    {
        [Tooltip("Which preset the numbers came from (right-click > Apply Preset loads it). Custom = hand tuned.")]
        public GunPreset preset = GunPreset.Pistol;
        [Tooltip("The Malbers gun (auto-found on this object).")]
        public MShootable gun;

        [Header("Penetration Power (Claude 2026-11-19)")]
        [Tooltip("-1 = preset default (Pistol 1, Rifle 1.5, Shotgun 3 up close, Sniper 3). Each collider hit takes some away; power left = the bullet carries on into the next target.")]
        public float penetrationPower = -1f;
        [Tooltip("Full power up to X m, none at Y m (0,0 = no falloff). Used only when Penetration Power is set here (-1 uses the preset's: shotgun 6 -> 25 m).")]
        public Vector2 penetrationFalloff = Vector2.zero;

        [Header("Muzzle")]
        [Tooltip("Where the flash, light and bullet come out. Empty = the gun's Aim Origin.")]
        public Transform muzzlePoint;
        [Tooltip("Also make the Malbers bullet spawn here (sets the gun's Aim Origin + Projectile Parent to the Muzzle Point at start).")]
        public bool bulletsFromMuzzle = true;

        [Header("Muzzle flash")]
        [Tooltip("Flash prefab (mesh or particles). Empty = no extra flash (a gun with its own 'Muzzle Flash' child keeps using that).")]
        public GameObject muzzleFlashPrefab;
        [Min(0.01f)] public float flashTime = 0.05f;
        [Tooltip("Random size of the flash each shot.")]
        public Vector2 flashScale = new Vector2(0.8f, 1.2f);
        [Tooltip("Spin the flash a random amount around the barrel each shot.")]
        public bool randomRoll = true;

        [Header("Muzzle light")]
        public bool muzzleLight = true;
        public Color lightColor = new Color(1f, 0.78f, 0.45f);
        [Min(0f)] public float lightIntensity = 6f;
        [Min(0f)] public float lightRange = 6f;
        [Tooltip("Seconds the light takes to fade out.")]
        [Min(0.01f)] public float lightTime = 0.06f;

        [Header("Bullet + trail")]
        [Tooltip("Optional bullet look attached to the fired projectile (a tracer mesh / glow).")]
        public GameObject bulletVisualPrefab;
        public bool bulletTrail = true;
        [Tooltip("Trail material (Assets/-Scripts/-Combat/Feel/Materials/Bullet Trail.mat). Empty = no trail.")]
        public Material trailMaterial;
        public Gradient trailColor = DefaultTrailGradient();
        [Min(0f)] public float trailWidth = 0.05f;
        [Tooltip("How long the trail stays behind the bullet (s).")]
        [Min(0.01f)] public float trailTime = 0.08f;

        [Header("Sounds (empty = Malbers' own Sounds entry plays)")]
        public SoundLayer fireSound = new SoundLayer();
        [Tooltip("Optional extra layer on every shot (mechanical click, tail / echo).")]
        public SoundLayer fireTailSound = new SoundLayer();
        public SoundLayer reloadSound = new SoundLayer { pitch = new Vector2(0.97f, 1.03f) };
        public SoundLayer dryFireSound = new SoundLayer { pitch = new Vector2(0.95f, 1.05f) };
        [Tooltip("Mute the matching Malbers Sounds entry on this copy when a slot above has clips (avoids double sounds).")]
        public bool replaceMalbersSounds = true;
        [Range(0f, 1f)] public float spatialBlend = 0.6f;

        [Header("Camera (player's gun only)")]
        [Tooltip("Only shake / kick when the player fires (NPC shots leave the camera alone).")]
        public bool playerOnly = true;
        [Tooltip("Shake strength per shot (pistol ~0.03, rifle ~0.06, shotgun/sniper ~0.2).")]
        [Min(0f)] public float shake = 0.03f;
        [Tooltip("How far (m) the view jumps back opposite the shot.")]
        [Min(0f)] public float kick = 0.06f;
        [Tooltip("Seconds the kick takes to snap back.")]
        [Min(0.02f)] public float kickReturn = 0.12f;

        [Header("Shotgun pellets (Shotgun preset only)")]
        [Tooltip("Buckshot = a cone of pellets each shot (the Malbers bullet is the centre pellet). Slug = the single Malbers bullet only.")]
        public ShotgunAmmo shotgunAmmo = ShotgunAmmo.Buckshot;
        [Tooltip("Extra pellets per shot on top of the Malbers bullet.")]
        [Range(0, 30)] public int pellets = 15;
        [Tooltip("Half-angle of the cone (degrees). 18 = a 36 degree spread.")]
        [Range(1f, 45f)] public float coneAngle = 18f;
        [Tooltip("Damage of each extra pellet at full strength.")]
        [Min(0f)] public float pelletDamage = 4f;
        [Tooltip("Pellets do full damage up to here, then fade to a quarter at Pellet Range.")]
        [Min(0f)] public float pelletFullDamageRange = 6f;
        [Min(1f)] public float pelletRange = 20f;
        [Min(1f)] public float pelletSpeed = 90f;
        [Tooltip("Empty = Resources/Pellet (Assets/-Scripts/-Combat/Feel/Resources/Pellet.prefab).")]
        public ShotgunPellet pelletPrefab;
        [Tooltip("Layers pellets hit. Nothing = the Malbers gun's own Hit Layer.")]
        public LayerMask pelletLayers = 0;

        [Header("Balance (damage, cooldown, bloom, overheat)")]
        [Tooltip("Take damage per bullet, cooldown and spread from the Gun Balance asset (Resources/Gun Balance) at runtime. " +
                 "Off = the Malbers numbers on this prefab.")]
        public bool useGunBalance = true;
        [Tooltip("Empty = Resources/Gun Balance.")]
        public GunBalance balance;
        [Tooltip("Which balance row this gun uses. Auto = from the V6 Ranged Weapon type.")]
        public bool autoGunClass = true;
        public GunClass gunClass = GunClass.Pistol;
        [Tooltip("Plays when a full-auto gun overheats (hiss / clunk).")]
        public SoundLayer overheatSound = new SoundLayer();
        public UnityEngine.Events.UnityEvent onOverheat = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent onCooledDown = new UnityEngine.Events.UnityEvent();

        public bool debugLog;

        /// <summary> Full-auto heat 0..1 (1 = overheated). </summary>
        public float Heat { get; private set; }
        public bool Overheated { get; private set; }
        /// <summary> Extra left / right spread (degrees) from continuous fire. </summary>
        public float Bloom { get; private set; }
        float lastShotTime = -99f; int burstShots; float savedRate = -1f; ShotgunAmmo appliedAmmo; bool balanceApplied;
        V6RangedAnimatorBridge bridge;
        GunBalance Bal => balance != null ? balance : GunBalance.Default;

        public enum ShotgunAmmo { Buckshot, Slug }
        /// <summary> Pellets are fired for this gun right now (shotgun preset with buckshot). </summary>
        public bool FiresPellets => preset == GunPreset.Shotgun && shotgunAmmo == ShotgunAmmo.Buckshot && pellets > 0;
        static ShotgunPellet defaultPellet; static bool triedDefault;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { defaultPellet = null; triedDefault = false; }   // domain reload is off (AnyFired is NOT cleared: InfectedGroup re-hooks it)

        Light lightComp;
        float lightT;
        GameObject flashInstance; ParticleSystem[] flashParticles; Vector3 flashBaseScale = Vector3.one;
        float flashOff;
        bool lastInput;
        Transform Muzzle => muzzlePoint != null ? muzzlePoint : (gun != null && gun.AimOrigin != null ? gun.AimOrigin : transform);

        public static Gradient DefaultTrailGradient()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.92f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.2f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        void Reset() { gun = GetComponent<MShootable>(); ApplyPresetFromV6Type(); }

        void Awake()
        {
            if (gun == null) gun = GetComponent<MShootable>();
            if (gun == null) { Debug.LogWarning($"[GunFeel] {name}: no MShootable on this object.", this); enabled = false; return; }
        }

        // Start, not Awake: Combat Feel Auto Attach fills the fields right after AddComponent (Awake has already run by then).
        void Start()
        {
            if (gun == null) return;
            if (bulletsFromMuzzle && muzzlePoint != null) { gun.AimOrigin = muzzlePoint; gun.m_ProjectileParent = muzzlePoint; }
            if (replaceMalbersSounds && gun.Sounds != null)
            {
                gun.Sounds = (AudioClip[])gun.Sounds.Clone();          // this copy only
                Mute(2, fireSound); Mute(3, reloadSound); Mute(4, dryFireSound);   // Malbers WSound: Fire 2, Reload 3, Empty 4
            }
            if (muzzleFlashPrefab != null)
            {
                flashInstance = Instantiate(muzzleFlashPrefab, Muzzle, false);
                flashInstance.name = "Gun Feel Flash";
                flashBaseScale = flashInstance.transform.localScale;
                flashParticles = flashInstance.GetComponentsInChildren<ParticleSystem>(true);
                flashInstance.SetActive(false);
            }
            if (muzzleLight)
            {
                var lgo = new GameObject("Gun Feel Light"); lgo.transform.SetParent(Muzzle, false);
                lightComp = lgo.AddComponent<Light>(); lightComp.type = LightType.Point; lightComp.shadows = LightShadows.None;
                lightComp.color = lightColor; lightComp.range = lightRange; lightComp.intensity = 0f; lightComp.enabled = false;
            }
            ApplyBalance();
        }

        // ------------------------------------------------------------ balance
        public GunClass ResolveClass()
        {
            if (!autoGunClass) return gunClass;
            if (preset == GunPreset.Heavy) return GunClass.Heavy;   // (2026-12-10) heavy guns keep a rifle V6 type for the animations
            var v6 = GetComponent<V6RangedWeapon>();
            if (v6 != null)
                switch (v6.type)
                {
                    case V6RangedType.Shotgun: return GunClass.Shotgun;
                    case V6RangedType.Sniper: return GunClass.Sniper;
                    case V6RangedType.SemiAutoRifle: return GunClass.SemiAutoRifle;
                    case V6RangedType.AutoRifle: return GunClass.AutoRifle;
                    case V6RangedType.Handgun: case V6RangedType.TwoHandguns: return GunClass.Pistol;
                }
            return preset switch
            {
                GunPreset.Shotgun => GunClass.Shotgun, GunPreset.Sniper => GunClass.Sniper,
                GunPreset.Rifle => gun != null && gun.Automatic ? GunClass.AutoRifle : GunClass.SemiAutoRifle,
                _ => GunClass.Pistol,
            };
        }

        /// <summary> Push the Gun Balance numbers into this Malbers gun (runtime copy only). </summary>
        public void ApplyBalance()
        {
            var b = Bal;
            if (!useGunBalance || b == null || gun == null) return;
            gunClass = ResolveClass();
            var s = b.Get(gunClass);
            bool buck = gunClass == GunClass.Shotgun && shotgunAmmo == ShotgunAmmo.Buckshot;
            float dmg = buck ? b.pelletDamage : s.damage;
            gun.statModifier.MinValue.Value = dmg; gun.statModifier.MaxValue.Value = dmg;
            gun.Rate = gunClass == GunClass.Shotgun ? b.shotgunCooldown : s.cooldown;
            gun.spreadMult.Value = new Vector3(0f, 1f, 0f);            // left / right only (top-down)
            gun.spreadAngle.Value = s.spread + Bloom;
            if (gunClass == GunClass.Shotgun) { pellets = b.pellets; pelletDamage = b.pelletDamage; coneAngle = b.pelletCone; }
            appliedAmmo = shotgunAmmo; balanceApplied = true;
        }

        /// <summary> Restart Malbers' "can't fire yet" timer with this many seconds. </summary>
        void Cooldown(float seconds)
        {
            float r = gun.Rate;
            gun.Rate = seconds; gun.CanAttack = false;    // Malbers starts its re-enable timer with the current Rate
            gun.Rate = r;
        }

        bool BurstMode()
        {
            if (bridge == null) bridge = GetComponentInParent<V6RangedAnimatorBridge>();
            return bridge != null && bridge.CurrentType == (int)V6RangedType.AutoRifle && bridge.FireMode == 1;
        }

        int BurstCount() { var v6 = GetComponent<V6RangedWeapon>(); return v6 != null ? Mathf.Max(1, v6.burstCount) : 3; }

        void BalanceAfterShot()
        {
            var b = Bal;
            if (!useGunBalance || b == null || gunClass != GunClass.AutoRifle) return;
            if (BurstMode())
            {
                burstShots++;
                Cooldown(burstShots >= BurstCount() ? b.burstCooldown : b.burstInterval);   // bursts add no heat or bloom
                return;
            }
            Heat = Mathf.Min(1f, Heat + b.heatPerShot);
            Bloom = Mathf.Min(b.maxBloom, Bloom + b.bloomPerShot);
            if (Heat >= 1f && !Overheated)
            {
                Overheated = true;
                savedRate = gun.Rate; gun.Rate = 999f; gun.CanAttack = false;
                overheatSound.Play(Muzzle.position, 1f, spatialBlend);
                onOverheat.Invoke();
                if (debugLog) Debug.Log($"[GunFeel] {name} overheated", this);
            }
        }

        void BalanceUpdate()
        {
            var b = Bal;
            if (!useGunBalance || b == null) return;
            if (!balanceApplied || appliedAmmo != shotgunAmmo) ApplyBalance();
            if (!gun.Input) burstShots = 0;
            float idle = Time.time - lastShotTime;
            if (idle > b.coolDelay && Heat > 0f) Heat = Mathf.Max(0f, Heat - b.coolPerSecond * Time.deltaTime);
            if (idle > 0.15f && Bloom > 0f) Bloom = Mathf.Max(0f, Bloom - b.bloomRecovery * Time.deltaTime);
            if (Overheated && Heat <= b.unlockAt)
            {
                Overheated = false;
                gun.Rate = savedRate > 0f ? savedRate : b.Get(gunClass).cooldown; gun.CanAttack = true;
                onCooledDown.Invoke();
            }
            if (Overheated) gun.CanAttack = false;
            gun.spreadAngle.Value = b.Get(gunClass).spread + Bloom;
        }

        void Mute(int slot, SoundLayer layer) { if (layer.HasClips && slot < gun.Sounds.Length) gun.Sounds[slot] = null; }

        void OnEnable()
        {
            if (gun == null) return;
            gun.OnFireProjectile.AddListener(OnFired);
            gun.OnReloadStart.AddListener(OnReloadStart);
        }

        void OnDisable()
        {
            if (gun == null) return;
            gun.OnFireProjectile.RemoveListener(OnFired);
            gun.OnReloadStart.RemoveListener(OnReloadStart);
            if (lightComp != null) lightComp.enabled = false;
            if (flashInstance != null) flashInstance.SetActive(false);
        }

        void Update()
        {
            // dry fire: trigger pulled with an empty chamber (Malbers only plays its Empty sound; there's no event)
            bool input = gun.Input;
            if (input && !lastInput && !gun.HasAmmo && !gun.IsReloading && gun.CurrentOwner != null)
            {
                dryFireSound.Play(Muzzle.position, 1f, spatialBlend);
                if (debugLog) Debug.Log($"[GunFeel] {name} dry fire", this);
            }
            lastInput = input;
            BalanceUpdate();

            if (lightComp != null && lightComp.enabled)
            {
                lightT -= Time.deltaTime;
                lightComp.intensity = lightIntensity * Mathf.Clamp01(lightT / lightTime);
                if (lightT <= 0f) lightComp.enabled = false;
            }
            if (flashInstance != null && flashInstance.activeSelf && Time.time >= flashOff && (flashParticles == null || flashParticles.Length == 0))
                flashInstance.SetActive(false);
        }

        void OnReloadStart() => reloadSound.Play(Muzzle.position, 1f, spatialBlend);

        /// <summary> (Claude 2026-11-21) gun, muzzle position: raised every shot. Horde noise pull listens. </summary>
        public static event System.Action<GunFeel, Vector3> AnyFired;
        [Tooltip("Suppressed gun: hordes hear it from much less far (Horde Balance > Noise pull).")]
        public bool suppressed;

        void OnFired(GameObject projectile)
        {
            if (isActiveAndEnabled) AnyFired?.Invoke(this, Muzzle != null ? Muzzle.position : transform.position);
            // (Claude 2026-11-19, Sean) quick shot (no LT) at a lock-on target: hold the bullet until the barrel points at it
            if (projectile != null && projectile != gameObject && isActiveAndEnabled
                && BulletAimAssist.QuickShotHold(gun, out var tgt, out float ang, out float maxHold)
                && BulletAimAssist.FlatAngle(Muzzle.position, ShotDir(projectile), tgt) > ang)
            {
                StartCoroutine(HoldThenRelease(projectile, tgt, ang, maxHold));
                return;
            }
            Release(projectile);
        }

        Vector3 ShotDir(GameObject projectile)
        {
            var mp = projectile.GetComponent<MProjectile>();
            return mp != null && mp.Velocity.sqrMagnitude > 0.0001f ? mp.Velocity.normalized : projectile.transform.forward;
        }

        System.Collections.IEnumerator HoldThenRelease(GameObject projectile, Transform target, float angle, float maxHold)
        {
            var mp = projectile.GetComponent<MProjectile>();
            float speed = mp != null ? mp.Velocity.magnitude : 0f;
            // the barrel direction is the shot's own direction (Malbers' aim), kept relative to the muzzle as it turns
            // (the muzzle transform's own forward is not always along the barrel: that sent held shots into the air)
            var mz = Muzzle;
            Vector3 shot = mp != null && mp.Velocity.sqrMagnitude > 0.0001f ? mp.Velocity.normalized : projectile.transform.forward;
            Vector3 barrelLocal = Quaternion.Inverse(mz.rotation) * shot;
            projectile.SetActive(false);
            float end = Time.time + maxHold;
            while (Time.time < end && target != null && !AI.Vision.VisionCone.IsDead(target) && BulletAimAssist.FlatAngle(mz.position, mz.rotation * barrelLocal, target) > angle)
                yield return null;
            if (projectile == null) yield break;
            Vector3 dir = (mz.rotation * barrelLocal).normalized;
            projectile.transform.SetPositionAndRotation(mz.position, Quaternion.LookRotation(dir));
            if (mp != null) mp.Fire(dir * (speed > 0f ? speed : 50f));
            else projectile.SetActive(true);
            Release(projectile);
        }

        void Release(GameObject projectile)
        {
            BulletAimAssist.Apply(gun, projectile);   // (Claude 2026-11-19) aim at the lock-on target's chest + accuracy cone
            {   // (Claude 2026-11-19) Penetration Power
                Vector2 fo = penetrationFalloff;
                float pw = penetrationPower >= 0f ? penetrationPower : BulletPenetration.PresetPower(preset, out fo);
                BulletPenetration.Arm(projectile, pw, fo);
            }
            if (preset == GunPreset.Heavy && projectile != null) HeavyProjectile.Arm(projectile, this, Bal);   // (2026-12-10) big slow round + blast
            var m = Muzzle;
            Vector3 dir = projectile != null ? projectile.transform.forward : m.forward;
            lastShotTime = Time.time;
            BalanceAfterShot();

            // flash
            if (flashInstance != null)
            {
                var ft = flashInstance.transform;
                ft.position = m.position;
                ft.rotation = Quaternion.LookRotation(dir) * (randomRoll ? Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)) : Quaternion.identity);
                ft.localScale = flashBaseScale * Random.Range(flashScale.x, flashScale.y);
                flashInstance.SetActive(true);
                if (flashParticles != null) foreach (var p in flashParticles) { p.Clear(true); p.Play(true); }
                flashOff = Time.time + flashTime;
            }
            // light
            if (lightComp != null) { lightComp.transform.position = m.position + dir * 0.1f; lightComp.enabled = true; lightComp.intensity = lightIntensity; lightT = lightTime; }

            // bullet + trail
            if (projectile != null && projectile != gameObject)
            {
                if (bulletVisualPrefab != null && projectile.transform.Find(bulletVisualPrefab.name + " (Gun Feel)") == null)
                {
                    var v = Instantiate(bulletVisualPrefab, projectile.transform, false); v.name = bulletVisualPrefab.name + " (Gun Feel)";
                }
                if (bulletTrail && trailMaterial != null)
                {
                    var tr = projectile.GetComponent<TrailRenderer>();
                    if (tr == null) tr = projectile.AddComponent<TrailRenderer>();
                    tr.sharedMaterial = trailMaterial; tr.colorGradient = trailColor;
                    tr.time = trailTime; tr.minVertexDistance = 0.05f; tr.autodestruct = false;
                    tr.widthMultiplier = trailWidth; tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
                    tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tr.receiveShadows = false;
                    tr.Clear(); tr.emitting = true;
                    tr.AddPosition(m.position);                     // start the streak at the barrel
                }
            }

            // shotgun cone
            if (FiresPellets) FirePellets(m.position, dir);

            // sound
            fireSound.Play(m.position, 1f, spatialBlend);
            fireTailSound.Play(m.position, 1f, spatialBlend);

            // camera
            if (!playerOnly || CombatFeel.IsPlayer(gameObject))
                CombatFeel.CameraImpulse(m.position, shake, -CombatFeel.Flat(dir), kick, kickReturn);

            if (debugLog) Debug.Log($"[GunFeel] {name} fired ({preset}) dir {dir}", this);
        }

        void FirePellets(Vector3 from, Vector3 dir)
        {
            var prefab = pelletPrefab;
            if (prefab == null)
            {
                if (!triedDefault) { triedDefault = true; var go = Resources.Load<GameObject>("Pellet"); if (go != null) defaultPellet = go.GetComponent<ShotgunPellet>(); }
                prefab = defaultPellet;
            }
            if (prefab == null) { if (debugLog) Debug.LogWarning("[GunFeel] no Pellet prefab", this); return; }
            LayerMask mask = pelletLayers.value != 0 ? pelletLayers : gun.Layer;
            var stat = gun.statModifier.ID;
            var ownerAnimal = GetComponentInParent<MalbersAnimations.Controller.MAnimal>(); GameObject shooter = ownerAnimal != null ? ownerAnimal.gameObject : gameObject;
            var rot = Quaternion.LookRotation(dir);
            var v6b = GetComponentInParent<MalbersAnimations.Controller.MAnimal>()?.GetComponentInChildren<ParadiZe.Combat.V6RangedAnimatorBridge>();
            float shotMult = v6b != null ? v6b.LastShotDamageMultiplier : 1f;   // (Claude 2026-11-30) aimed / charged pellets
            for (int i = 0; i < pellets; i++)
            {
                // even spread over the cone (sqrt keeps the centre from bunching), mostly flat for a top-down view
                float r = Mathf.Sqrt(Random.value) * coneAngle;
                float a = Random.value * Mathf.PI * 2f;
                var d = rot * Quaternion.Euler(Mathf.Sin(a) * r * 0.35f, Mathf.Cos(a) * r, 0f) * Vector3.forward;
                ShotgunPellet.Fire(prefab, from, d, pelletSpeed * Random.Range(0.9f, 1.1f), pelletRange, pelletFullDamageRange,
                    pelletDamage * shotMult, stat, mask, QueryTriggerInteraction.Ignore, shooter);
            }
        }

        // ------------------------------------------------------------ presets
        [ContextMenu("Apply Preset/Pistol")] void P0() => ApplyPreset(GunPreset.Pistol);
        [ContextMenu("Apply Preset/Rifle")] void P1() => ApplyPreset(GunPreset.Rifle);
        [ContextMenu("Apply Preset/Shotgun")] void P2() => ApplyPreset(GunPreset.Shotgun);
        [ContextMenu("Apply Preset/Sniper")] void P3() => ApplyPreset(GunPreset.Sniper);
        [ContextMenu("Apply Preset/Heavy")] void P4() => ApplyPreset(GunPreset.Heavy);
        [ContextMenu("Apply Preset/From V6 Weapon Type")] void PV() => ApplyPresetFromV6Type();

        public void ApplyPresetFromV6Type()
        {
            var v6 = GetComponent<V6RangedWeapon>();
            var t = v6 != null ? v6.type : V6RangedType.Handgun;
            ApplyPreset(t switch
            {
                V6RangedType.Shotgun => GunPreset.Shotgun,
                V6RangedType.Sniper => GunPreset.Sniper,
                V6RangedType.SemiAutoRifle or V6RangedType.AutoRifle => GunPreset.Rifle,
                _ => GunPreset.Pistol,
            });
        }

        /// <summary> Load the numbers for one weapon class (pistol tiny kick, rifle more, shotgun / sniper strong). </summary>
        public void ApplyPreset(GunPreset p)
        {
            preset = p;
            switch (p)
            {
                case GunPreset.Pistol:
                    shake = 0.03f; kick = 0.06f; kickReturn = 0.10f;
                    flashTime = 0.04f; flashScale = new Vector2(0.7f, 1.0f); lightIntensity = 5f; lightRange = 5f; lightTime = 0.05f;
                    trailWidth = 0.035f; trailTime = 0.06f; break;
                case GunPreset.Rifle:
                    shake = 0.05f; kick = 0.12f; kickReturn = 0.10f;
                    flashTime = 0.04f; flashScale = new Vector2(0.9f, 1.3f); lightIntensity = 6f; lightRange = 6f; lightTime = 0.05f;
                    trailWidth = 0.045f; trailTime = 0.07f; break;
                case GunPreset.Shotgun:
                    shake = 0.18f; kick = 0.35f; kickReturn = 0.22f;
                    flashTime = 0.07f; flashScale = new Vector2(1.4f, 1.9f); lightIntensity = 10f; lightRange = 8f; lightTime = 0.09f;
                    trailWidth = 0.06f; trailTime = 0.06f; break;
                case GunPreset.Sniper:
                    shake = 0.22f; kick = 0.45f; kickReturn = 0.28f;
                    flashTime = 0.06f; flashScale = new Vector2(1.3f, 1.6f); lightIntensity = 9f; lightRange = 8f; lightTime = 0.08f;
                    trailWidth = 0.07f; trailTime = 0.16f; break;
                case GunPreset.Heavy:   // (2026-12-10) launchers / blasters
                    shake = 0.35f; kick = 0.6f; kickReturn = 0.4f;
                    flashTime = 0.1f; flashScale = new Vector2(2.0f, 2.6f); lightIntensity = 14f; lightRange = 10f; lightTime = 0.12f;
                    trailWidth = 0.18f; trailTime = 0.25f; break;
            }
        }
    }
}



