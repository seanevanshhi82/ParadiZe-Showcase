// ParadiZe Combat Feel Auto Attach (Claude 2026-11-18). Drop one in a scene (menu ParadiZe > Combat > Feel > Add Auto Attach
// To Open Scene) and every character / weapon in it gets the feel components at runtime, without editing their prefabs:
//   - Hit Feedback on each root MDamageable (infected get the Infected profile, everyone else the Human profile)
//   - Gun Feel on each Malbers gun (MShootable, not bows), preset picked from its V6 Ranged Weapon type
//   - Melee Feel on each Malbers melee weapon (MMelee)
// Anything that already has its own component is left alone, so per-prefab tuning always wins.
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Combat Feel Auto Attach")]
    public class CombatFeelAutoAttach : MonoBehaviour
    {
        [Header("Characters")]
        public bool addHitFeedback = true;
        public HitFeelProfile humanProfile;
        public HitFeelProfile infectedProfile;

        [Header("Guns")]
        public bool addGunFeel = true;
        public GameObject muzzleFlashPrefab;
        public Material bulletTrailMaterial;
        [Tooltip("Skip the extra flash on guns that already have their own 'Muzzle Flash' child.")]
        public bool skipFlashIfGunHasOne = true;

        [Header("Melee")]
        public bool addMeleeFeel = true;
        public Material weaponTrailMaterial;
        public SoundLayer bladeImpactSound = new SoundLayer();
        public GameObject meleeImpactPrefab;

        [Tooltip("Look for new characters / weapons this often (s). 0 = only at start.")]
        [Min(0f)] public float rescanEvery = 2f;
        public bool debugLog;

        float next;

        void Start() => Scan();
        void Update() { if (rescanEvery > 0f && Time.time >= next) { next = Time.time + rescanEvery; Scan(); } }

        [Header("Combos (2026-11-19)")]
        [Tooltip("Combo Range Gate on every Malbers Combo Manager (follow-ups stop if the target left reach / isn't in front), " +
                 "and LB = combo branch 2 on characters with a PlayerInput.")]
        public bool addComboTools = true;

        public void Scan()
        {
            int added = 0;
            if (addComboTools)
                foreach (var cm in FindObjectsByType<MalbersAnimations.Controller.ComboManager>(FindObjectsInactive.Exclude))
                {
                    if (cm.GetComponent<ComboRangeGate>() == null) { cm.gameObject.AddComponent<ComboRangeGate>(); added++; }
                    if (cm.GetComponentInParent<UnityEngine.InputSystem.PlayerInput>() != null && cm.GetComponent<MeleeThirdBranchInput>() == null)
                    { cm.gameObject.AddComponent<MeleeThirdBranchInput>(); added++; }
                }
            if (addHitFeedback)
                foreach (var d in FindObjectsByType<MDamageable>(FindObjectsInactive.Exclude))
                {
                    if (d.Root != null && d.Root != d) continue;                       // bones forward to the root
                    if (d.GetComponent<HitFeedback>() != null) continue;
                    var prof = d.GetComponent<InfectedBehavior>() != null ? infectedProfile : humanProfile;
                    if (prof == null) continue;
                    var h = d.gameObject.AddComponent<HitFeedback>(); h.profile = prof; added++;
                }
            if (addGunFeel)
                foreach (var s in FindObjectsByType<MShootable>(FindObjectsInactive.Include))
                {
                    if (s is MBow || s.GetComponent<GunFeel>() != null) continue;
                    var g = s.gameObject.AddComponent<GunFeel>();
                    g.gun = s; g.ApplyPresetFromV6Type(); g.trailMaterial = bulletTrailMaterial;
                    bool own = skipFlashIfGunHasOne && s.transform.Find("Muzzle Flash") != null;
                    g.muzzleFlashPrefab = own ? null : muzzleFlashPrefab;
                    added++;
                }
            if (addMeleeFeel)
                foreach (var m in FindObjectsByType<MMelee>(FindObjectsInactive.Include))
                {
                    if (m.GetComponent<MeleeFeel>() != null) continue;
                    var f = m.gameObject.AddComponent<MeleeFeel>();
                    f.weapon = m; f.trailMaterial = weaponTrailMaterial; f.impactSound = bladeImpactSound; f.impactPrefab = meleeImpactPrefab;
                    added++;
                }
            if (debugLog && added > 0) Debug.Log($"[CombatFeelAutoAttach] added {added} feel components.", this);
        }
    }
}
