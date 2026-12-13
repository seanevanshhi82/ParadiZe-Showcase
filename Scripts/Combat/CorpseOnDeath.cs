using MalbersAnimations;
using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.Events;

namespace ParadiZe.Combat
{
    /// <summary>
    /// ParadiZe (Claude 2026-11-18). When a Malbers character (player, NPC, animal) dies, turn the body into a corpse:
    /// InfectedBehavior.MakeCorpse moves the root (and the parts on the root's layer) to the "Corpse" layer and adds a
    /// corpse-mode InfectedBehavior. Infected only target the Neutral/Ally/Hostile/Player/SquadMember/Animal layers,
    /// so they stop attacking the body, and their food search (Corpse layer) makes them come and feed on it.
    /// Death = the Health stat reaching 0 or the MAnimal entering the Death state (whichever comes first).
    ///
    /// Essential characters (Fran, story NPCs) can't die and can't turn: the Malbers Death state is switched off for
    /// them at start, and at 0 Health they are knocked unconscious instead (lie down, moved to the Unconscious Layer so
    /// infected lose interest, then get up after Knockout Time or when WakeUp() is called).
    /// Put it on the character root (same object as MAnimal / Stats).
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Corpse On Death")]
    [DisallowMultipleComponent]
    public class CorpseOnDeath : MonoBehaviour
    {
        [Tooltip("Essential: can't die and can't turn. At 0 Health they are knocked unconscious instead.")]
        public bool essential;
        [Tooltip("The body can come back as an infected after InfectedBehavior's Turn Delay (15-60 s). Ignored when Essential.")]
        public bool canTurn;
        [Tooltip("Seconds after death before the body becomes a corpse (lets the death clip start).")]
        public float delay = 0.5f;
        public Stats stats;
        public StatID healthStat;
        public MAnimal animal;
        [Tooltip("Malbers Death StateID (auto: the state named 'Death').")]
        public StateID deathState;

        [Header("Essential: knocked unconscious")]
        [Tooltip("Seconds lying unconscious before getting up on their own. 0 = stay down until WakeUp() is called.")]
        public float knockoutTime = 20f;
        [Tooltip("Health (percent of max) they get up with.")]
        [Range(1f, 100f)] public float wakeHealthPercent = 25f;
        [Tooltip("Layer the body is on while unconscious (Sean 2026-11-19: Corpse, like every character at 0 Health). Must not be an infected target layer. Infected only feed on real corpses (InfectedBehavior.IsCorpse), so they ignore a knocked-out body.")]
        public string unconsciousLayer = "Corpse";
        [Tooltip("Animator state (Base layer) played while unconscious.")]
        public string knockoutAnimState = "Death";
        [Tooltip("Animator state played when getting up (empty = straight back to the controller).")]
        public string wakeAnimState = "FaceDown Recover";
        public UnityEvent OnKnockedOut;
        public UnityEvent OnWokeUp;

        public bool IsCorpse { get; private set; }
        public bool IsUnconscious { get; private set; }

        Stat health;
        float diedAt = -1f, knockedOutAt;
        int savedLayer;
        readonly System.Collections.Generic.Dictionary<Transform, int> savedChildLayers = new System.Collections.Generic.Dictionary<Transform, int>();
        Animator anim;
        Rigidbody body;
        float[] savedLayerWeights;
        int savedStateParam;
        bool bodyWasKinematic;

        void Awake()
        {
            if (stats == null) stats = GetComponent<Stats>();
            if (animal == null) animal = GetComponent<MAnimal>();
            anim = GetComponent<Animator>();
            if (GetComponent<DownedBodyLock>() == null) gameObject.AddComponent<DownedBodyLock>();   // (2026-11-30) existing characters get the downed lock without re-running Character Setup
            if (healthStat == null && stats != null)
                foreach (var s in stats.stats)
                    if (s != null && s.ID != null && s.ID.name == "Health") { healthStat = s.ID; break; }
        }

        void Start()
        {
            if (stats != null && healthStat != null) health = stats.Stat_Get(healthStat);
            if (essential) BlockDeathState(true);
        }

        StateID DeathID()
        {
            var id = deathState;
            if (id == null && animal != null && animal.states != null)
                foreach (var s in animal.states) if (s != null && s.ID != null && s.ID.name == "Death") { id = s.ID; break; }
            return id;
        }

        bool HasParam(string n)
        {
            if (anim == null) return false;
            foreach (var p in anim.parameters) if (p.name == n) return true;
            return false;
        }

        void BlockDeathState(bool block)
        {
            if (animal == null) return;
            var id = DeathID();
            if (id == null) return;
            if (block) animal.State_Disable(id); else animal.State_Enable(id);
        }

        void LateUpdate()
        {
            if (IsCorpse) return;
            if (essential)
            {
                if (IsUnconscious)
                {
                    if (knockoutTime > 0f && Time.time - knockedOutAt >= knockoutTime) WakeUp();
                    return;
                }
                if (health != null && health.Value <= health.MinValue) KnockOut();
                return;
            }
            if (diedAt < 0f)
            {
                bool dead = (health != null && health.Value <= 0f) || IsInDeathState();
                if (!dead) return;
                diedAt = Time.time;
            }
            if (Time.time - diedAt < delay) return;
            MakeCorpseNow();
        }

        bool IsInDeathState()
        {
            if (animal == null || animal.ActiveStateID == null) return false;
            return deathState != null ? animal.ActiveStateID == deathState : animal.ActiveStateID.name == "Death";
        }

        /// <summary> Call from any death code to make the body a corpse right away (Essential characters are knocked out instead). </summary>
        public void MakeCorpseNow()
        {
            if (essential) { KnockOut(); return; }
            if (IsCorpse) return;
            IsCorpse = true;
            InfectedBehavior.MakeCorpse(gameObject, canTurn);
        }

        /// <summary> Essential: lie down unconscious. </summary>
        public void KnockOut()
        {
            if (IsUnconscious || IsCorpse) return;
            IsUnconscious = true; knockedOutAt = Time.time;
            if (animal != null) animal.enabled = false;          // stops movement / input while down
            body = GetComponent<Rigidbody>();
            if (body != null) { bodyWasKinematic = body.isKinematic; body.linearVelocity = Vector3.zero; body.isKinematic = true; }   // no drifting while MAnimal is off
            PlayFirstState(knockoutAnimState, "Death 1", "Death 2", "Death 3", "Death");
            // hold it there: Malbers' Animator only leaves the Death clips when the 'State' parameter changes
            var did = DeathID();
            if (anim != null && did != null && HasParam("State"))
            {
                savedStateParam = anim.GetInteger("State");
                anim.SetInteger("State", did.ID);
                if (HasParam("StateOn")) anim.SetTrigger("StateOn");
            }
            // the upper layers (arms, full-body modes, weapons) would cover the lying pose: mute them while down
            if (anim != null)
            {
                savedLayerWeights = new float[anim.layerCount];
                for (int li = 1; li < anim.layerCount; li++) { savedLayerWeights[li] = anim.GetLayerWeight(li); anim.SetLayerWeight(li, 0f); }
            }
            // MAnimal is off, so its movement floats would stay frozen at run values: zero them
            if (anim != null)
                foreach (var f in new[] { "Vertical", "Horizontal", "Movement", "Speed", "TurnAmount", "DeltaAngle" })
                    if (HasParam(f) && ParamIsFloat(f)) anim.SetFloat(f, 0f);
            savedLayer = gameObject.layer;
            int l = LayerMask.NameToLayer(unconsciousLayer);
            if (l < 0 && unconsciousLayer != "Corpse") l = LayerMask.NameToLayer("Corpse");
            if (l >= 0) SetBodyLayer(l);
            OnKnockedOut?.Invoke();
        }

        /// <summary> Root + children on the root's layer go to this layer (hitbox / special child layers are kept), same rule as InfectedBehavior.MakeCorpse. </summary>
        void SetBodyLayer(int layer)
        {
            savedChildLayers.Clear();
            int rootLayer = gameObject.layer;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t != transform && t.gameObject.layer != rootLayer) continue;
                savedChildLayers[t] = t.gameObject.layer;
                t.gameObject.layer = layer;
            }
        }

        void RestoreBodyLayer()
        {
            foreach (var kv in savedChildLayers) if (kv.Key != null) kv.Key.gameObject.layer = kv.Value;
            savedChildLayers.Clear();
            gameObject.layer = savedLayer;
        }

        bool ParamIsFloat(string n)
        {
            foreach (var p in anim.parameters) if (p.name == n) return p.type == AnimatorControllerParameterType.Float;
            return false;
        }

        /// <summary> Cross-fades the Base layer to the first of these states that exists ("Death" alone is a sub-state machine in AC Human v6). </summary>
        void PlayFirstState(params string[] names)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            foreach (var n in names)
            {
                if (string.IsNullOrEmpty(n)) continue;
                int h = Animator.StringToHash(n);
                for (int l = 0; l < 1; l++)
                    if (anim.HasState(l, h)) { anim.CrossFadeInFixedTime(h, 0.2f, l); return; }
            }
            if (!string.IsNullOrEmpty(names[0])) Debug.LogWarning($"[CorpseOnDeath] {name}: no animator state named {string.Join(" / ", names)}.", this);
        }

        /// <summary> Essential: get back up (auto after Knockout Time, or call it from a rescue / story event). </summary>
        public void WakeUp()
        {
            if (!IsUnconscious) return;
            IsUnconscious = false;
            RestoreBodyLayer();
            if (health != null)
            {
                health.Active = true;
                health.Value = Mathf.Max(health.MinValue + 1f, health.MaxValue * wakeHealthPercent / 100f);
                health.SetImmune(false);   // (2026-11-21 Sean: "when they stand back up they can't take damage") a hit-immunity left on while down
            }
            // anything that turned the damage path off while down comes back on (Malbers damageables, our infected-hit receiver, main collider)
            foreach (var d in GetComponentsInChildren<MDamageable>(true)) if (d != null) d.enabled = true;
            foreach (var r in GetComponentsInChildren<InfectedDamageReceiver>(true)) if (r != null) r.enabled = true;
            if (animal != null) animal.MainCollider_Enable(true);
            if (body != null) body.isKinematic = bodyWasKinematic;
            if (anim != null && savedLayerWeights != null)
                for (int l = 1; l < anim.layerCount && l < savedLayerWeights.Length; l++) anim.SetLayerWeight(l, savedLayerWeights[l]);
            if (anim != null && HasParam("State")) anim.SetInteger("State", savedStateParam);
            PlayFirstState(wakeAnimState);
            if (animal != null) animal.enabled = true;
            OnWokeUp?.Invoke();
        }
    }
}
