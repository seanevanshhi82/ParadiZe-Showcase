using MalbersAnimations;
using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace ParadiZe.Combat
{
    /// <summary> (Claude 2026-11-20) Survivor side of the infected paired grabs / bites.
    /// The infected (InfectedBehavior, Animator bool "Grabbing") cues each victim clip; this plays it on the survivor's
    /// "Grabbed" layer (AC Human v6, override, top) at the attacker's clip time, sets the "Grabbed" bool and locks the player.
    /// Ways out (Sean's rules): 1 the attacker's clip ends (loops keep going), 2 either one dies, 3 the attacker is hit
    /// (InfectedBehavior.TakeDamage), 4 a hidden roll every Roll Interval s (GrabStats Break Away vs attacker Grab Strength),
    /// 5 mashing Button East adds to the next roll. </summary>
    [DisallowMultipleComponent]
    public class SurvivorGrabbed : MonoBehaviour, IPairedVictim
    {
        public string LayerName = "Grabbed";
        [Tooltip("Seconds between hidden break-away rolls.")] public float RollInterval = 2f;
        [Tooltip("Break-away % added to the next roll per Button East press.")] public float MashBonusPerPress = 4f;
        public float MaxMashBonus = 40f;
        public Vector2 ChanceClamp = new(2f, 90f);
        [Tooltip("Optional extra mash input (keyboard etc). Gamepad Button East always counts.")] public InputActionReference MashAction;
        public float CrossFade = 0.1f;
        public string HealthStat = "Health";
        public bool LogRolls;

        public UnityEvent<InfectedBehavior> OnGrabbed;
        /// <summary> outcome: 1 released, 2 killed, 3 broke free. </summary>
        public UnityEvent<int> OnReleased;

        [Header("Runtime (read only)")]
        public InfectedBehavior Attacker;
        public float MashBonus, LastChance, LastRoll;

        static readonly int P_Grabbed = Animator.StringToHash("Grabbed"), P_GrabSpeed = Animator.StringToHash("GrabSpeed");
        Animator anim; MAnimal animal; Stats stats; Stat health; PlayerInput pi; Rigidbody rb;
        int layer = -1; float weight, nextRoll; bool wasKinematic, ending;

        public bool IsGrabbed => Attacker != null;

        void Awake()
        {
            anim = GetComponentInChildren<Animator>();
            animal = GetComponent<MAnimal>();
            stats = GetComponent<Stats>();
            pi = GetComponent<PlayerInput>();
            rb = GetComponent<Rigidbody>();
            if (anim != null) layer = anim.GetLayerIndex(LayerName);
            if (layer < 0) Debug.LogWarning($"[SurvivorGrabbed] {name}: no '{LayerName}' layer in the Animator (run Character Setup > Survivor on it).", this);
            if (anim != null && layer >= 0) anim.SetLayerWeight(layer, 0f);
            if (MashAction != null) MashAction.action.Enable();
        }

        public bool IsDead
        {
            get
            {
                if (stats != null) { health ??= stats.Stat_Get(HealthStat); if (health != null) return health.Value <= 0f; }
                return false;
            }
        }

        public bool CanBePaired(InfectedBehavior attacker) => isActiveAndEnabled && layer >= 0 && Attacker == null && !IsDead;

        public void PlayPairedVictim(string victimState, InfectedBehavior attacker)
        {
            if (anim == null || layer < 0) return;
            if (Attacker != attacker) Begin(attacker);
            int h = Animator.StringToHash(victimState);
            if (!anim.HasState(layer, h)) { Debug.LogWarning($"[SurvivorGrabbed] no state '{victimState}' on the {LayerName} layer", this); return; }
            anim.CrossFade(h, CrossFade, layer, attacker.PairedAttackerNormalizedTime);   // same point in the clip as the attacker
        }

        void Begin(InfectedBehavior attacker)
        {
            Attacker = attacker; ending = false;
            MashBonus = 0f; nextRoll = Time.time + RollInterval;
            anim.SetBool(P_Grabbed, true);
            anim.SetFloat(P_GrabSpeed, attacker.PairedSpeed);
            if (animal != null) { animal.LockInput = true; animal.LockMovement = true; animal.InTimeline = true; }   // InTimeline = kinematic, no input
            if (rb != null) { wasKinematic = rb.isKinematic; rb.isKinematic = true; }
            OnGrabbed?.Invoke(attacker);
        }

        public void EndPaired(InfectedBehavior attacker, int outcome)
        {
            if (Attacker != attacker) return;
            Attacker = null; ending = true;
            if (anim != null) { anim.SetBool(P_Grabbed, false); anim.SetFloat(P_GrabSpeed, 1f); }
            if (animal != null) { animal.InTimeline = false; animal.LockInput = false; animal.LockMovement = false; }
            if (rb != null) rb.isKinematic = wasKinematic;
            OnReleased?.Invoke(outcome);
        }

        void OnDisable() { if (Attacker != null) Attacker.BreakPaired(1); }

        void Update()
        {
            if (anim == null || layer < 0) return;
            // layer stays on until it is back in Empty (End clips exit there at their end, others when Grabbed goes false)
            float goal = Attacker != null || (ending && !InEmpty()) ? 1f : 0f;
            weight = Mathf.MoveTowards(weight, goal, Time.deltaTime / (goal > weight ? 0.12f : 0.25f));
            if (weight <= 0f) ending = false;
            anim.SetLayerWeight(layer, weight);

            if (Attacker == null) return;
            if (!Attacker.isActiveAndEnabled || !Attacker.IsGrabbing) { EndPaired(Attacker, 1); return; }   // safety
            if (Attacker.PairedReleased) return;                                                            // already letting go

            if (MashPressed()) MashBonus = Mathf.Min(MaxMashBonus, MashBonus + MashBonusPerPress);
            if (Time.time >= nextRoll)
            {
                nextRoll = Time.time + RollInterval;
                float baseChance = GrabStats.BreakAwayOf(this) * 100f / (100f + GrabStats.GrabStrengthOf(Attacker));
                LastChance = Mathf.Clamp(baseChance + MashBonus, ChanceClamp.x, ChanceClamp.y);
                LastRoll = Random.Range(0f, 100f);
                if (LogRolls) Debug.Log($"[SurvivorGrabbed] roll {LastRoll:0} vs {LastChance:0}% (mash +{MashBonus:0})", this);
                MashBonus = 0f;
                if (LastRoll < LastChance) Attacker.BreakPaired(3);   // broke free: attacker plays its pushed-off clip
            }
        }

        bool InEmpty() => anim.GetCurrentAnimatorStateInfo(layer).IsName("Empty");

        bool MashPressed()
        {
            if (MashAction != null && MashAction.action.WasPressedThisFrame()) return true;
            if (pi != null)
            {
                foreach (var d in pi.devices) if (d is Gamepad g && g.buttonEast.wasPressedThisFrame) return true;
                return false;   // the player's own pad only
            }
            return false;       // AI survivors: base chance only
        }
    }
}
