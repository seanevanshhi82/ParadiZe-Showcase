// Lets an infected join packs / hordes (Claude 2026-11-19). Put it on the infected root (Character Setup > Basic Infected
// adds it; survivors that turn get it at runtime). The group logic is in InfectedGroup, the numbers in Resources/Horde Balance.
using System.Collections.Generic;
using UnityEngine;

namespace ParadiZe.Infected.Horde
{
    [AddComponentMenu("ParadiZe/Infected/Infected Group Member")]
    [DisallowMultipleComponent]
    public class InfectedGroupMember : MonoBehaviour
    {
        [Tooltip("Untick to keep this infected out of every group. The Loner trait does the same.")]
        public bool canJoinGroups = true;
        [Tooltip("Infected placed / spawned with the same number (above 0) start as one group (a spawned pack or horde).")]
        [Min(0)] public int spawnGroup;
        [Tooltip("Shows group id, size, tier and leader above its head in Play mode.")]
        public bool debugLabel;

        public static readonly List<InfectedGroupMember> All = new();
        static readonly Dictionary<InfectedBehavior, InfectedGroupMember> s_ByInfected = new();

        public InfectedBehavior Infected { get; private set; }
        public Combat.Advantage.Momentum Momentum { get; private set; }
        public InfectedGroup Group { get; internal set; }
        public bool IsLeader => Group != null && Group.Leader == this;
        /// <summary> Live, not a Loner, allowed to group. </summary>
        public bool CanGroup => canJoinGroups && isActiveAndEnabled && Infected != null && Infected.IsActiveInfected && !Infected.Mods.Loner && !Infected.IsConcealed;

        float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); s_ByInfected.Clear(); }

        public static InfectedGroupMember For(InfectedBehavior ib)
        {
            if (ib == null) return null;
            if (s_ByInfected.TryGetValue(ib, out var m) && m != null) return m;
            return ib.GetComponent<InfectedGroupMember>();
        }

        void Awake() { Infected = GetComponent<InfectedBehavior>(); Momentum = GetComponent<Combat.Advantage.Momentum>(); }

        void OnEnable()
        {
            if (Infected == null) Awake();
            if (!All.Contains(this)) All.Add(this);
            if (Infected != null) s_ByInfected[Infected] = this;
            nextCheck = Time.time + Random.value * HordeBalance.Get().checkInterval;   // spread the work
        }

        void OnDisable()
        {
            All.Remove(this);
            if (Infected != null && s_ByInfected.TryGetValue(Infected, out var m) && m == this) s_ByInfected.Remove(Infected);
            Group?.Remove(this);
            ResetGroupEffects();
        }

        void Start() { if (spawnGroup > 0) InfectedGroup.JoinSpawnGroup(this); }

        void Update()
        {
            if (Infected == null) return;
            if (Momentum == null) Momentum = GetComponent<Combat.Advantage.Momentum>();   // InfectedBehavior adds one at Start
            Group?.TickIfDue();
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + HordeBalance.Get().checkInterval;
                InfectedGroup.TryForm(this);
            }
        }

        /// <summary> Back to a lone infected: no group damage / threat / following. </summary>
        internal void ResetGroupEffects()
        {
            if (Infected != null)
            {
                Infected.GroupDamageMultiplier = 1f; Infected.GroupFlankBonus = false; Infected.HasFollowPoint = false;
                Infected.HasApproachPoint = false; Infected.ApproachHold = false; Infected.GroupSpeedMultiplier = 1f; Infected.GroupDoorDamageMultiplier = 1f;
            }
            if (Momentum != null) Momentum.groupWeightMultiplier = 1f;
        }

        void OnGUI()
        {
            if (!debugLabel || Group == null) return;
            var cam = Camera.main; if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.2f);
            if (sp.z <= 0f) return;
            GUI.Label(new Rect(sp.x - 70f, Screen.height - sp.y, 180f, 40f),
                $"G{Group.Id} {Group.Count} {Group.Tier?.ToString() ?? "-"}{(IsLeader ? " LEADER" : "")} E{Group.Encircle:0.0}");
        }
    }
}
