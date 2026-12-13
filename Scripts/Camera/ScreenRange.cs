// Screen Range (2026-11-21 Claude, Sean's rule): fights only happen where the player can see them.
//  - The player's screen sets the engagement range, so it changes with the zoom height.
//  - A player / allied squad member who is ON the leader's screen may engage targets inside a screen-sized box centred on itself
//    (so Sab in the corner of the screen can shoot something just off Fran's screen that would be on Sab's).
//  - Enemies (hostile squads, infected) can only target / hurt characters that are on the leader's screen, so nobody is hit by
//    something the player could not see coming, and two characters both off screen never damage each other.
// Cheap: one WorldToViewportPoint per check, no raycasts.
using UnityEngine;

namespace ParadiZe.CameraSystem
{
    public static class ScreenRange
    {
        /// <summary> Master switch (tests can turn it off). </summary>
        public static bool Enabled = true;
        /// <summary> Viewport margin: a little past the screen edge still counts (0.03 = 3%). </summary>
        public static float Margin = 0.03f;
        /// <summary> Point on the character that must be on screen (m above its feet). </summary>
        public static float BodyHeight = 1f;

        static Camera s_Cam; static int s_CamFrame = -1;
        static Camera Cam
        {
            get
            {
                if (s_CamFrame == Time.frameCount) return s_Cam;
                s_CamFrame = Time.frameCount;
                s_Cam = GameCamera.Main != null ? GameCamera.Main.GetComponent<Camera>() : null;
                if (s_Cam == null) s_Cam = Camera.main;
                return s_Cam;
            }
        }

        static bool Active => Enabled && Application.isPlaying && Cam != null;

        /// <summary> Is this world point (a character's feet) on the player's screen? </summary>
        public static bool OnScreen(Vector3 feet)
        {
            if (!Active) return true;
            Vector3 v = Cam.WorldToViewportPoint(feet + Vector3.up * BodyHeight);
            return v.z > 0f && v.x >= -Margin && v.x <= 1f + Margin && v.y >= -Margin && v.y <= 1f + Margin;
        }

        /// <summary> Enemies may only target characters on the player's screen. </summary>
        public static bool CanBeTargeted(Vector3 feet) => OnScreen(feet);

        /// <summary> Would 'target' be on screen if the camera were centred on 'viewer' (same zoom)? </summary>
        public static bool InViewBoxOf(Vector3 viewer, Vector3 target)
        {
            if (!Active) return true;
            var gc = GameCamera.Main;
            Vector3 centre = gc != null && gc.Target != null ? gc.Target.position : viewer;
            return OnScreen(target - viewer + centre);
        }

        /// <summary> Player / allied members: on the leader's screen, and the target is inside their own screen-sized box. </summary>
        public static bool FriendlyMayEngage(Vector3 me, Vector3 target) => OnScreen(me) && InViewBoxOf(me, target);
    }
}
