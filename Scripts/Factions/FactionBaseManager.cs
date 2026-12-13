using System.Collections.Generic;
using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.Events;

namespace ParadiZe.Factions
{
    /// <summary>
    /// Scene-wide list of faction home bases and which ones the player has discovered.
    /// Bases register themselves (FactionHomeBase); a base is discovered when the player
    /// (MAnimal.MainAnimal) walks inside its radius, or when Discover() is called.
    /// Lives in Scene Manager.prefab > Factions.
    /// </summary>
    [AddComponentMenu("ParadiZe/Factions/Faction Base Manager")]
    public class FactionBaseManager : MonoBehaviour
    {
        public static FactionBaseManager Instance { get; private set; }

        [Tooltip("Discover a base automatically when the player walks inside its radius.")]
        public bool discoverOnEnter = true;

        [Tooltip("Seconds between player-position checks.")]
        [Min(0.05f)] public float checkInterval = 0.5f;

        [Tooltip("Bases discovered so far (read-only view; filled at runtime).")]
        [SerializeField] List<FactionHomeBase> discovered = new List<FactionHomeBase>();

        [Tooltip("Fired once per base when it is first discovered.")]
        public UnityEvent<FactionHomeBase> onBaseDiscovered = new UnityEvent<FactionHomeBase>();

        public static event System.Action<FactionHomeBase> BaseDiscovered;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; BaseDiscovered = null; }   // domain reload is off

        public IReadOnlyList<FactionHomeBase> Discovered => discovered;
        public static IReadOnlyList<FactionHomeBase> AllBases => FactionHomeBase.All;

        float nextCheck;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        void Update()
        {
            if (!discoverOnEnter || Time.time < nextCheck) return;
            nextCheck = Time.time + checkInterval;
            var player = MAnimal.MainAnimal;
            if (player == null) return;
            var pos = player.transform.position;
            foreach (var b in FactionHomeBase.All)
                if (b != null && !discovered.Contains(b) && b.Contains(pos)) Discover(b);
        }

        public bool IsDiscovered(FactionHomeBase b) => b != null && discovered.Contains(b);

        /// <summary>Mark a base discovered (e.g. from a map pickup or dialogue). Returns true if it was new.</summary>
        public bool Discover(FactionHomeBase b)
        {
            if (b == null || discovered.Contains(b)) return false;
            discovered.Add(b);
            onBaseDiscovered.Invoke(b);
            BaseDiscovered?.Invoke(b);
            return true;
        }

        public void Forget(FactionHomeBase b) { discovered.Remove(b); }

        /// <summary>Discovered bases belonging to a faction.</summary>
        public void GetDiscovered(int factionID, List<FactionHomeBase> results)
        {
            results.Clear();
            foreach (var b in discovered) if (b != null && b.factionID == factionID) results.Add(b);
        }
    }
}
