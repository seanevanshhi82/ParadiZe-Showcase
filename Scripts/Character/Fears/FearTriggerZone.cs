// 2026-12-13 Claude: ported unchanged to ParadiZe from Salvage\ZTopia_Salvage_2026-11-24.zip (same script GUID, so the ZTopia data assets load).
// Fear trigger zone (2026-11-01 Claude). Put it on a trigger collider (a box over a hospital, a church, a tunnel, a ruin, a lake...).
// Survivors inside who HOLD the fear get it fired (FearSensor.Trigger) for as long as they stay in. Pick the fear asset, or just the
// trigger kind (every held fear of that kind). Level designers / story scripts: this is how the zone-only fears go live
// (Hospitals, Needles, Radios, Phones, Mirrors, Children's Voices, Sacred Places, Outsiders, Underground, Ruins, Cold, Storms, Water...).
using UnityEngine;

namespace ItsNotSoBad
{
    [RequireComponent(typeof(Collider))]
    public class FearTriggerZone : MonoBehaviour
    {
        [Tooltip("The fear this zone sets off. Empty = use Kind (every held fear with that trigger).")]
        public FearDefinition fear;
        public FearTrigger kind = FearTrigger.Hospitals;
        [Tooltip("Seconds it keeps firing after someone leaves.")]
        [Min(0f)] public float linger = 0.5f;

        private void Reset() { var c = GetComponent<Collider>(); if (c != null) c.isTrigger = true; }

        private void OnTriggerStay(Collider other)
        {
            var s = CharacterParts.Get<FearSensor>(other); if (s == null) return;   // 2026-11-08: also on the "Character" child
            if (fear != null) s.Trigger(fear, linger); else s.Trigger(kind, linger);
        }
    }
}
