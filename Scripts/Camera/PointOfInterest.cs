// Point Of Interest (2026-11-21 Claude): call Focus() / EndFocus() from UnityEvents to aim the Game Camera at this object for a cutscene. See PlayerFocus.cs.
using UnityEngine;

namespace ParadiZe.CameraSystem
{
    /// <summary> Drop on any object to start / end a cutscene focus from UnityEvents (Timeline signals, triggers, buttons). </summary>
    [AddComponentMenu("ParadiZe/Camera/Point Of Interest")]
    public class PointOfInterest : MonoBehaviour
    {
        public void Focus() => PlayerFocus.SetPointOfInterest(gameObject);
        public void EndFocus() => PlayerFocus.ClearPointOfInterest();
    }
}
