// Horde Manager (2026-11-21 Claude, Sean's ask): the squad manager for infected. Sits in the Scene Manager prefab.
// Builds on the existing horde system (InfectedGroup / InfectedGroupMember / Horde Balance, tiers = InfectedEnums.InfectedGroups,
// Pack 4-6 ... Plague 51+); it does not replace it.
//  - Infected Parent: the empty parent holding the scene's infected (default: a scene object named "Infected"). Keeps the
//    hierarchy tidy; targeting ignores empty parents (ParadiZe.CharacterRoot).
//  - At Start: infected without an Infected Group Member get one at runtime (prefabs unchanged).
//  - Each empty child group under the parent (e.g. Infected > "Hospital Horde") becomes one group at Start.
//    Infected placed directly under the parent stay loose and group up naturally (screams, wandering, Dormant bumps),
//    unless "Group Loose Infected" is on (then they start as one group).
//  - Live Groups (read only) lists the current groups in Play mode: size, tier, leader, target.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ParadiZe.Infected.Horde
{
    [AddComponentMenu("ParadiZe/Infected/Horde Manager")]
    public class HordeManager : MonoBehaviour
    {
        public static HordeManager Instance { get; private set; }

        [Tooltip("Empty parent for infected that are NOT in a group (loose). Empty = a scene object named 'Infected'.")]
        public Transform infectedParent;
        [Tooltip("2026-11-21: Empty parent whose child folders are the groups (each child = one group at Start). Empty = a scene object named 'Infected Groups'.")]
        public Transform groupsParent;
        [Tooltip("Infected without an Infected Group Member get one at Start, so every infected can join groups.")]
        public bool addMissingGroupMembers = true;
        [Tooltip("Each empty child object under the Infected Parent starts as one group.")]
        public bool groupChildFolders = true;
        [Tooltip("Infected placed directly under the Infected Parent start as one group (off = they stay loose and group naturally).")]
        public bool groupLooseInfected = false;

        [Header("Live Groups (Play mode, read only)")]
        [SerializeField] private List<string> liveGroups = new List<string>();
        [SerializeField] private int infectedCount, groupedCount;

        float nextRefresh;

        public Transform Parent => infectedParent != null ? infectedParent : FindInScene("Infected");
        public Transform GroupsParent => groupsParent != null ? groupsParent : FindInScene("Infected Groups");

        Transform FindInScene(string n)
        {
            if (!gameObject.scene.IsValid()) return null;
            foreach (var r in gameObject.scene.GetRootGameObjects()) { var t = Find(r.transform, n); if (t != null) return t; }
            return null;
        }
        static Transform Find(Transform t, string n)
        {
            if (t.name == n && t.GetComponent<InfectedBehavior>() == null) return t;
            foreach (Transform c in t) { var f = Find(c, n); if (f != null) return f; }
            return null;
        }

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (addMissingGroupMembers)
                foreach (var ib in FindObjectsByType<InfectedBehavior>())
                    if (ib.GetComponent<InfectedGroupMember>() == null) ib.gameObject.AddComponent<InfectedGroupMember>();

            var gp = GroupsParent;
            if (gp != null)
                foreach (Transform child in gp)
                {
                    if (child.GetComponent<InfectedBehavior>() != null) continue;   // an infected placed straight in Infected Groups: left loose
                    InfectedGroup.Create(child.GetComponentsInChildren<InfectedBehavior>());
                }
            var parent = Parent;
            if (parent == null) return;
            var loose = new List<InfectedBehavior>();
            foreach (Transform child in parent)
            {
                var ib = child.GetComponent<InfectedBehavior>();
                if (ib != null) { loose.Add(ib); continue; }
                if (groupChildFolders && CharacterRoot.IsEmptyGroup(child))
                    InfectedGroup.Create(child.GetComponentsInChildren<InfectedBehavior>());
            }
            if (groupLooseInfected && loose.Count > 1) InfectedGroup.Create(loose);
        }

        void Update()
        {
            if (Time.time < nextRefresh) return;
            nextRefresh = Time.time + 1f;
            liveGroups.Clear();
            foreach (var g in InfectedGroup.All)
                liveGroups.Add("#" + g.Id + "  " + g.Count + " (" + (g.Tier?.ToString() ?? "small") + ")  leader " +
                               (g.Leader != null ? g.Leader.name : "-") + "  target " + (g.Target != null ? g.Target.name : "-"));
            infectedCount = InfectedGroupMember.All.Count;
            groupedCount = InfectedGroupMember.All.Count(m => m != null && m.Group != null);
        }

        /// <summary> All groups at this tier or bigger. </summary>
        public static IEnumerable<InfectedGroup> GroupsAtLeast(InfectedEnums.InfectedGroups tier) =>
            InfectedGroup.All.Where(g => g.Tier.HasValue && g.Tier.Value >= tier);
    }
}
