using System.Collections.Generic;
using PixelCrushers.LoveHate;
using UnityEngine;

namespace ParadiZe.Factions
{
    /// <summary>
    /// Marks a scene object as a Love/Hate faction's home base (e.g. the Hawks at the high school).
    /// Lives in the scene because the Faction Database asset can't reference scene objects.
    /// Query with FactionHomeBase.Get(factionID) / Get("Hawks") / GetAll(...).
    /// </summary>
    [AddComponentMenu("ParadiZe/Factions/Faction Home Base")]
    public class FactionHomeBase : MonoBehaviour
    {
        [Tooltip("Faction whose home base this is (list comes from the scene's Faction Manager database).")]
        [FactionPopup(true)]
        public int factionID;

        [Tooltip("Display name for the base, e.g. 'Hilton Head High School'.")]
        public string baseName;

        [Tooltip("Radius in metres that counts as inside the base.")]
        [Min(0f)] public float radius = 30f;

        [Tooltip("Optional spawn / rally points inside the base. Empty = use this transform.")]
        public Transform[] points = new Transform[0];

        [Tooltip("Main base for this faction when it has more than one.")]
        public bool isPrimary = true;

        [Header("Command")]
        [Tooltip("The faction's leader at this base.")]
        public FactionMember leader;

        [Tooltip("Second in command; takes over when the leader is gone.")]
        public FactionMember secondInCommand;

        /// <summary>Leader if present and active, else second in command, else null.</summary>
        public FactionMember CurrentLeader
        {
            get
            {
                if (leader != null && leader.isActiveAndEnabled) return leader;
                if (secondInCommand != null && secondInCommand.isActiveAndEnabled) return secondInCommand;
                return null;
            }
        }

        /// <summary>Second in command becomes leader; the slot is then empty until set.</summary>
        public void PromoteSecond()
        {
            leader = secondInCommand;
            secondInCommand = null;
        }

        static readonly List<FactionHomeBase> all = new List<FactionHomeBase>();
        public static IReadOnlyList<FactionHomeBase> All => all;

        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() { all.Remove(this); }

        public Vector3 Position => transform.position;

        public bool Contains(Vector3 worldPos)
        {
            var d = worldPos - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        public Transform GetPoint()
        {
            if (points != null && points.Length > 0)
            {
                var p = points[Random.Range(0, points.Length)];
                if (p != null) return p;
            }
            return transform;
        }

        /// <summary>Primary base for a faction (or its first base), null if none.</summary>
        public static FactionHomeBase Get(int factionID)
        {
            FactionHomeBase first = null;
            foreach (var b in all)
            {
                if (b.factionID != factionID) continue;
                if (b.isPrimary) return b;
                if (first == null) first = b;
            }
            return first;
        }

        public static FactionHomeBase Get(string factionName)
        {
            var fm = FactionManager.instance;
            if (fm == null) return null;
            int id = fm.GetFactionID(factionName);
            return id < 0 ? null : Get(id);
        }

        /// <summary>Home base of the faction a character belongs to.</summary>
        public static FactionHomeBase Get(FactionMember member)
        {
            return member == null ? null : Get(member.factionID);
        }

        public static void GetAll(int factionID, List<FactionHomeBase> results)
        {
            results.Clear();
            foreach (var b in all) if (b.factionID == factionID) results.Add(b);
        }

        /// <summary>Base whose radius contains the position, or null.</summary>
        public static FactionHomeBase At(Vector3 worldPos)
        {
            foreach (var b in all) if (b.Contains(worldPos)) return b;
            return null;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);
            if (points == null) return;
            foreach (var p in points) if (p != null) Gizmos.DrawLine(transform.position, p.position);
        }
    }
}
