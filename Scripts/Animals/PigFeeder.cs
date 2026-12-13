// ParadiZe port (Claude 2026-11-29) of the ZTopia PigFeeder (Salvage zip). Unchanged apart from the namespace.
// Pig Feeder (Sarge 2026-11-03, Sean: "Periodically the Pigs go over to that area, Play the Pig Eating sound and then go back to walking
// to a random area and then idle and walk again randomly... let them spend at least a minute in idle before walking. Also use the Pig
// Feeder to set its wandering location - a Box collider on a child of the Feeder sets the wander zone").
//  Sits on the Pig Feeder prefab. It only holds DATA (feed spots, wander zone, timings, sound); AnimalBrain does all the moving and
//  animating, so nothing fights over the transform or the Animator.
//  Feed spots: the Feed Spots list, or (empty) every child whose name starts with "Feed" (Feed Position / Feed spot ...).
//  Wander zone: the Wander Zone collider, or (empty) a child BoxCollider named "Wander Zone", else any child BoxCollider (not the
//  feeder's own). It is made a trigger on the Ignore Raycast layer so it never blocks, carries or grounds anything.
//  Animals whose species contains For Species ("Pig") and that have no feeder pick the nearest one within Animal Search Radius.
using System.Collections.Generic;
using UnityEngine;

namespace ParadiZe.Animals
{
    [DisallowMultipleComponent]
    public class PigFeeder : MonoBehaviour
    {
        public static readonly List<PigFeeder> All = new List<PigFeeder>();

        [Header("Who uses it")]
        [Tooltip("Animals whose AnimalBrain species contains this (any case) use the nearest feeder automatically. Empty = any animal.")]
        public string forSpecies = "Pig";
        [Tooltip("Animals this close (m) find this feeder by themselves (an AnimalBrain's Feeder field overrides it).")]
        [Min(0f)] public float animalSearchRadius = 60f;

        [Header("Feeding")]
        [Tooltip("Where an animal stands to eat. Empty = every child whose name starts with \"Feed\" (Feed Position, Feed spot...).")]
        public Transform[] feedSpots = new Transform[0];
        [Tooltip("Seconds between visits to the feeder (random in range, per animal).")]
        public Vector2 feedInterval = new Vector2(150f, 300f);
        [Tooltip("Seconds spent eating at the feeder (random in range).")]
        public Vector2 feedTime = new Vector2(15f, 30f);
        [Tooltip("Eating sound played (and repeated while eating) at the feeder. Empty = the animal's own Eating Sounds.")]
        public AudioClip eatSound;
        [Tooltip("Seconds of a pause between repeats of the eating sound.")]
        [Min(0f)] public float eatSoundGap = 1.5f;

        [Header("Wander + rest")]
        [Tooltip("BoxCollider marking the wander zone. Empty = a child named \"Wander Zone\", else any child BoxCollider. None = the animal's own wander radius.")]
        public BoxCollider wanderZone;
        [Tooltip("Seconds an animal using this feeder idles between walks (random in range). Sean: at least a minute.")]
        public Vector2 restTime = new Vector2(60f, 120f);

        private readonly Dictionary<Transform, AnimalBrain> taken = new Dictionary<Transform, AnimalBrain>();
        private readonly List<Transform> free = new List<Transform>(8);
        private Matrix4x4 zoneToWorld = Matrix4x4.identity; private Vector3 zoneCenter, zoneSize; private bool hasZone;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); taken.Clear(); }

        private void Awake()
        {
            if (feedSpots == null || feedSpots.Length == 0 || System.Array.TrueForAll(feedSpots, s => s == null))
            {
                var l = new List<Transform>();
                foreach (Transform c in transform) if (c != null && c.name.StartsWith("Feed", System.StringComparison.OrdinalIgnoreCase)) l.Add(c);
                feedSpots = l.ToArray();
            }
            if (wanderZone == null) wanderZone = FindZone();
            if (wanderZone != null)
            {
                wanderZone.isTrigger = true;                                       // never solid: not a wall, not part of the feeder's weight / bounds
                if (wanderZone.gameObject != gameObject) wanderZone.gameObject.layer = 2;   // Ignore Raycast: ground / sight / grab rays pass through
                // the zone is fixed where it was at start (pushing / tipping the feeder does not drag the pigs' field around)
                zoneToWorld = wanderZone.transform.localToWorldMatrix; zoneCenter = wanderZone.center; zoneSize = wanderZone.size; hasZone = true;
            }
        }

        private BoxCollider FindZone()
        {
            BoxCollider any = null;
            foreach (var b in GetComponentsInChildren<BoxCollider>(true))
            {
                if (b == null || b.gameObject == gameObject) continue;
                if (b.name == "Wander Zone") return b;
                if (any == null) any = b;
            }
            return any;
        }

        /// <summary> Does this feeder serve that species? </summary>
        public bool Serves(string species) => string.IsNullOrEmpty(forSpecies) || (!string.IsNullOrEmpty(species) && species.IndexOf(forSpecies, System.StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary> The nearest enabled feeder within its search radius that serves this species, or null. </summary>
        public static PigFeeder Nearest(Vector3 at, string species)
        {
            PigFeeder best = null; float bd = float.MaxValue;
            foreach (var f in All)
            {
                if (f == null || !f.isActiveAndEnabled || !f.Serves(species)) continue;
                float d = (f.transform.position - at).sqrMagnitude;
                if (d <= f.animalSearchRadius * f.animalSearchRadius && d < bd) { best = f; bd = d; }
            }
            return best;
        }

        /// <summary> A feed spot for this animal: a free one at random, else any at random (Sean: "free or random"). Null = none. </summary>
        public Transform ClaimSpot(AnimalBrain who)
        {
            if (feedSpots == null || feedSpots.Length == 0) return null;
            Release(who);
            free.Clear();
            foreach (var s in feedSpots) if (s != null && (!taken.TryGetValue(s, out var b) || b == null || b.IsDead)) free.Add(s);
            Transform pick = free.Count > 0 ? free[Random.Range(0, free.Count)] : null;
            if (pick == null) { var any = System.Array.FindAll(feedSpots, s => s != null); if (any.Length == 0) return null; pick = any[Random.Range(0, any.Length)]; }
            taken[pick] = who;
            return pick;
        }

        /// <summary> Frees whatever spot this animal held. Null-safe. </summary>
        public void Release(AnimalBrain who)
        {
            if (who == null) return;
            Transform held = null;
            foreach (var kv in taken) if (kv.Value == who) { held = kv.Key; break; }
            if (held != null) taken.Remove(held);
        }

        /// <summary> A random point inside the wander zone (ground height not applied). False = no zone. </summary>
        public bool RandomZonePoint(out Vector3 p)
        {
            p = transform.position;
            if (!hasZone) return false;
            var local = zoneCenter + Vector3.Scale(zoneSize, new Vector3(Random.value - 0.5f, 0f, Random.value - 0.5f));
            p = zoneToWorld.MultiplyPoint3x4(local);
            return true;
        }

        public bool HasZone => hasZone;
        /// <summary> Is p inside the wander zone (flat, x / z)? No zone = true. </summary>
        public bool InZone(Vector3 p)
        {
            if (!hasZone) return true;
            var l = zoneToWorld.inverse.MultiplyPoint3x4(p) - zoneCenter;
            return Mathf.Abs(l.x) <= zoneSize.x * 0.5f && Mathf.Abs(l.z) <= zoneSize.z * 0.5f;
        }
        public float RandomRest() => Random.Range(Mathf.Min(restTime.x, restTime.y), Mathf.Max(restTime.x, restTime.y));
        public float RandomFeedTime() => Mathf.Max(1f, Random.Range(Mathf.Min(feedTime.x, feedTime.y), Mathf.Max(feedTime.x, feedTime.y)));
        public float RandomFeedInterval() => Mathf.Max(5f, Random.Range(Mathf.Min(feedInterval.x, feedInterval.y), Mathf.Max(feedInterval.x, feedInterval.y)));

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f);
            if (feedSpots != null) foreach (var s in feedSpots) if (s != null) Gizmos.DrawWireSphere(s.position, 0.3f);
            var z = wanderZone != null ? wanderZone : FindZone();
            if (z != null) { Gizmos.color = Color.green; Gizmos.matrix = z.transform.localToWorldMatrix; Gizmos.DrawWireCube(z.center, z.size); Gizmos.matrix = Matrix4x4.identity; }
        }
    }
}