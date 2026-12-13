// ParadiZe Hit Feedback (Claude 2026-11-18). Put it on any character with a Malbers MDamageable (Fran, NPCs, the infected).
// Every damage hit (melee, guns, infected attacks through Infected Damage Receiver) plays, sized by tier:
//   hit stop (attacker + victim Animators), mesh pop, directional flinch (upper body bends away from the hit),
//   stagger push back, impact flash, layered audio (weapon + body + heavy sweetener + voice, random pitch),
//   blood / impact particles, and camera shake + a directional camera punch when the player is involved.
// It only listens to MDamageable events, so Malbers' own damage reactions, InfectedBehavior's Hit / Stagger / Knockdown
// and the ragdoll bridge all keep working as before.
// Tier: the attacker's Melee Feel (on its weapon) picks Light / Medium / Heavy from the attack; guns = Ranged;
// anything else (infected swipes) = the profile's Non Weapon Tier.
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Hit Feedback")]
    public class HitFeedback : MonoBehaviour
    {
        [Tooltip("Shared numbers / sounds / blood (e.g. Infected Hit Feel, Human Hit Feel).")]
        public HitFeelProfile profile;
        [Tooltip("The character's root MDamageable (auto-found).")]
        public MDamageable damageable;
        [Tooltip("The character's Animator (auto-found) - frozen during hit stop.")]
        public Animator animator;
        [Tooltip("Scaled for the mesh pop. Empty = the model object above the hips (not the root, so colliders stay the same).")]
        public Transform popTarget;
        [Tooltip("Bone bent for the flinch. Empty = Chest (or Spine) of a Humanoid rig.")]
        public Transform flinchBone;
        [Tooltip("Ignore a second hit from the same attacker within this many seconds (one swing hitting several bones).")]
        [Min(0f)] public float sameSwingWindow = 0.15f;
        [Tooltip("Layers that stop the stagger push (walls).")]
        public LayerMask pushBlockMask = 1;
        public bool debugLog;

        /// <summary> Raised after each hit is processed: (victim feedback, tier, hit point, hit direction). </summary>
        public static event System.Action<HitFeedback, HitTier, Vector3, Vector3> AnyHit;
        public HitTier LastTier { get; private set; }
        public int Hits { get; private set; }

        // runtime
        Renderer[] renderers; readonly List<Color[]> baseColors = new List<Color[]>(); MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");
        float flashT, flashDur, flashAmt;
        Vector3 popBaseScale; float popT, popDur, popAmt;
        Vector3 flinchAxis; float flinchT, flinchDur, flinchAmt;
        Vector3 pushDir; float pushLeft, pushT, pushDur, pushDist;
        Rigidbody rb;
        GameObject lastAttacker; float lastHitTime = -99f;
        InfectedBehavior infected;

        void Reset() { damageable = GetComponent<MDamageable>(); animator = GetComponentInChildren<Animator>(); }

        void Awake()
        {
            if (damageable == null) damageable = GetComponent<MDamageable>();
            if (animator == null) animator = GetComponent<Animator>(); if (animator == null) animator = GetComponentInChildren<Animator>();
            infected = GetComponent<InfectedBehavior>();
            rb = GetComponent<Rigidbody>();
            if (animator != null && animator.isHuman)
            {
                if (flinchBone == null) flinchBone = animator.GetBoneTransform(HumanBodyBones.Chest); if (flinchBone == null) flinchBone = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (popTarget == null)
                {
                    var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    if (hips != null && hips.parent != null && hips.parent != animator.transform && hips.parent != transform) popTarget = hips.parent;
                }
            }
            if (popTarget != null) popBaseScale = popTarget.localScale;
            renderers = GetComponentsInChildren<Renderer>(true);
            var keep = new List<Renderer>();
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.GetComponentInParent<MWeapon>() != null) continue;       // not the weapon in her hand
                var mats = r.sharedMaterials; var cols = new Color[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                    cols[i] = mats[i] == null ? Color.white : mats[i].HasProperty(BaseColorId) ? mats[i].GetColor(BaseColorId) : mats[i].HasProperty(ColorId) ? mats[i].GetColor(ColorId) : Color.white;
                keep.Add(r); baseColors.Add(cols);
            }
            renderers = keep.ToArray();
            mpb = new MaterialPropertyBlock();
        }

        void OnEnable() { if (damageable != null) damageable.events.OnReceivingDamage.AddListener(OnDamage); }
        void OnDisable()
        {
            if (damageable != null) damageable.events.OnReceivingDamage.RemoveListener(OnDamage);
            if (flashT > 0f) { flashT = 0f; ApplyFlash(0f); }
            if (popTarget != null && popT > 0f) { popT = 0f; popTarget.localScale = popBaseScale; }
        }

        bool Dead => (infected != null && (infected.IsDead || infected.IsCorpse)) || (animator != null && !animator.enabled);

        void OnDamage(float amount)
        {
            if (profile == null || damageable == null) return;
            var d = damageable.LastDamage;
            GameObject attacker = d.Damager != null ? d.Damager : damageable.Damager;
            if (attacker != null && attacker == lastAttacker && Time.time - lastHitTime < sameSwingWindow) return;
            lastAttacker = attacker; lastHitTime = Time.time;

            Vector3 dir = d.Direction.sqrMagnitude > 0.0001f ? d.Direction : (attacker != null ? transform.position - attacker.transform.position : -transform.forward);
            Vector3 flat = CombatFeel.Flat(dir); if (flat.sqrMagnitude < 0.0001f) flat = -transform.forward; flat.Normalize();
            Vector3 point = d.HitPosition.sqrMagnitude > 0.0001f && (d.HitPosition - transform.position).sqrMagnitude < 9f ? d.HitPosition : transform.position + Vector3.up * 1.1f;

            HitTier tier = ResolveTier(attacker, out MeleeFeel weaponFeel);
            var t = profile.Get(tier);
            LastTier = tier; Hits++;
            bool dead = Dead;

            // hit stop
            float stop = t.hitStopFrames * (weaponFeel != null ? weaponFeel.hitStopScale : 1f);
            if (stop > 0f && !dead)
            {
                CombatFeel.HitStop(animator, stop);
                if (t.freezeAttacker && attacker != null) CombatFeel.HitStop(Find<Animator>(attacker), stop);
            }
            if (!dead)
            {
                if (popTarget != null && t.pop > 0f) { if (popT <= 0f) popBaseScale = popTarget.localScale; popT = popDur = t.popTime; popAmt = t.pop; }
                if (flinchBone != null && t.flinchAngle > 0f) { flinchAxis = Vector3.Cross(Vector3.up, flat); flinchT = flinchDur = t.flinchTime; flinchAmt = t.flinchAngle; }
                if (t.knockback > 0f) { pushDir = flat; pushDist = pushLeft = t.knockback; pushT = pushDur = t.knockbackTime; }
            }
            if (t.flash > 0f && renderers.Length > 0) { flashT = flashDur = t.flashTime; flashAmt = t.flash; }

            // audio: weapon layer + body + sweetener + voice
            float sp = profile.spatialBlend;
            if (weaponFeel != null) weaponFeel.impactSound.Play(point, t.volume, sp);
            profile.bodySound.Play(point, t.volume, sp);
            if (t.sweetener) profile.sweetenerSound.Play(point, t.volume, sp);
            if (!dead && Random.value < profile.voiceChance) profile.voiceSound.Play(point, 1f, sp);

            // particles (blood flies along the hit)
            var rot = Quaternion.LookRotation(dir.sqrMagnitude > 0.0001f ? dir.normalized : flat);
            var blood = tier == HitTier.Heavy && profile.heavyBloodPrefab != null ? profile.heavyBloodPrefab : profile.bloodPrefab;
            CombatFeel.Spawn(blood, point, rot, profile.particleLife, t.particleScale);
            if (weaponFeel != null) CombatFeel.Spawn(weaponFeel.impactPrefab, point, Quaternion.LookRotation(-(rot * Vector3.forward)), weaponFeel.impactLife, t.particleScale);

            // camera
            if (t.shake > 0f || t.kick > 0f)
                if (CombatFeel.IsPlayer(gameObject) || CombatFeel.IsPlayer(attacker))
                    CombatFeel.CameraImpulse(point, t.shake, flat, t.kick, t.kickReturn);

            AnyHit?.Invoke(this, tier, point, flat);
            if (debugLog) Debug.Log($"[HitFeedback] {name} hit by {(attacker ? attacker.name : "?")} for {amount:0.#}: {tier} (stop {stop:0.#}f)", this);
        }

        /// <summary> Light / Medium / Heavy from the attacker's melee weapon and attack, Ranged for guns. </summary>
        public HitTier ResolveTier(GameObject attacker, out MeleeFeel weaponFeel)
        {
            weaponFeel = null;
            if (attacker == null) return profile.nonWeaponTier;
            var wm = Find<MWeaponManager>(attacker);
            var animal = Find<MAnimal>(attacker);
            if (wm == null && animal == null) return profile.nonWeaponTier;    // infected / traps
            var w = wm != null ? wm.Weapon : null;
            if (w is MShootable) return HitTier.Ranged;
            if (w != null) weaponFeel = w.GetComponent<MeleeFeel>();
            int ability = 0;
            if (animal != null && animal.ActiveMode != null && animal.ActiveMode.ActiveAbility != null) ability = animal.ActiveMode.ActiveAbility.Index.Value;
            return weaponFeel != null ? weaponFeel.TierFor(ability) : MeleeFeel.DefaultTier(ability);
        }

        static T Find<T>(GameObject go) where T : Component { var c = go.GetComponentInParent<T>(); if (c == null) c = go.GetComponentInChildren<T>(); return c; }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (flashT > 0f) { flashT -= dt; ApplyFlash(flashT > 0f ? flashAmt * (flashT / flashDur) : 0f); }
            bool stopped = CombatFeel.IsFrozen(animator);   // hold the pose shapes while frozen, then let them spring back
            if (popTarget != null && popT > 0f)
            {
                if (!stopped) popT -= dt;
                float k = Mathf.Sin(Mathf.Clamp01(1f - popT / popDur) * Mathf.PI);   // up and back down
                float s = 1f + popAmt * (stopped ? 1f : k);
                popTarget.localScale = popT > 0f ? Vector3.Scale(popBaseScale, new Vector3(s, 1f + (s - 1f) * 0.4f, s)) : popBaseScale;
            }
            if (flinchBone != null && flinchT > 0f)
            {
                if (!stopped) flinchT -= dt;
                float x = Mathf.Clamp01(1f - flinchT / flinchDur);
                float k = x < 0.2f ? x / 0.2f : 1f - (x - 0.2f) / 0.8f;            // snap away fast, ease back
                flinchBone.rotation = Quaternion.AngleAxis(flinchAmt * Mathf.Clamp01(k), flinchAxis) * flinchBone.rotation;
            }
            if (pushLeft > 0f && !stopped)
            {
                pushT -= dt;
                float want = pushDist * (1f - Mathf.Clamp01(pushT / pushDur));
                float step = Mathf.Min(pushLeft, want - (pushDist - pushLeft));
                if (pushT <= 0f) step = pushLeft;
                if (step > 0f)
                {
                    Vector3 from = transform.position + Vector3.up * 0.5f;
                    if (Physics.SphereCast(from, 0.25f, pushDir, out var hit, step + 0.05f, pushBlockMask, QueryTriggerInteraction.Ignore)
                        && ParadiZe.CharacterRoot.Of(hit.collider.transform) != ParadiZe.CharacterRoot.Of(transform)) { pushLeft = 0f; }
                    else
                    {
                        if (rb != null && !rb.isKinematic) rb.position += pushDir * step; else transform.position += pushDir * step;
                        pushLeft -= step;
                    }
                }
            }
        }

        void ApplyFlash(float amt)
        {
            Color fc = profile != null ? profile.flashColor : Color.white;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i]; if (r == null) continue;
                var cols = baseColors[i];
                for (int m = 0; m < cols.Length; m++)
                {
                    r.GetPropertyBlock(mpb, m);
                    if (amt <= 0f) { mpb.Clear(); }
                    else { var c = Color.Lerp(cols[m], fc, amt); c.a = cols[m].a; mpb.SetColor(BaseColorId, c); mpb.SetColor(ColorId, c); }
                    r.SetPropertyBlock(mpb, m);
                }
            }
        }
    }
}


