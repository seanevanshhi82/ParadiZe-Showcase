using UnityEngine;
using UnityEngine.Events;

namespace ParadiZe.Interact
{
    /// <summary>
    /// (Claude 2026-11-28, Sean: port the HQ pack KeyScript to our doors.)
    /// A key pickup. When a player walks into its trigger it unlocks the listed ParadiZeDoors and every door whose
    /// Key Id matches, then disappears. Needs a trigger collider on this object (one is added if missing).
    /// Pickup also works from code / UnityEvents with PickUp().
    /// </summary>
    [AddComponentMenu("ParadiZe/Interact/Door Key")]
    public class ParadiZeDoorKey : MonoBehaviour
    {
        [Tooltip("Doors this key unlocks.")]
        public ParadiZeDoor[] doors = new ParadiZeDoor[0];
        [Tooltip("Optional. Also unlocks every door with the same Key Id.")]
        public string keyId = "";
        [Tooltip("Colliders with this tag pick the key up. Anything with a Malbers MInteractor (survivors) does too.")]
        public string playerTag = "Player";
        public AudioClip pickupSound;
        [Tooltip("Off: the key stays in the scene after it's picked up (e.g. it is reused).")]
        public bool destroyOnPickup = true;
        public UnityEvent onPickedUp = new();
        bool taken;

        void Reset()
        {
            var c = GetComponent<Collider>();
            if (c == null) { var s = gameObject.AddComponent<SphereCollider>(); s.radius = 0.5f; c = s; }
            c.isTrigger = true;
        }

        void Awake()
        {
            var c = GetComponent<Collider>();
            if (c == null) Reset(); else c.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (taken) return;
            bool player = (!string.IsNullOrEmpty(playerTag) && other.CompareTag(playerTag))
                          || other.GetComponentInParent<MalbersAnimations.Utilities.MInteractor>() != null;
            if (player) PickUp();
        }

        public void PickUp()
        {
            if (taken) return;
            taken = true;
            foreach (var d in doors) if (d != null) d.Unlock();
            if (!string.IsNullOrEmpty(keyId))
                foreach (var d in ParadiZeDoor.All) if (d != null && d.AcceptsKey(keyId)) d.Unlock();
            if (pickupSound != null) AudioSource.PlayClipAtPoint(pickupSound, transform.position);
            onPickedUp.Invoke();
            if (destroyOnPickup) Destroy(gameObject);
        }
    }
}
