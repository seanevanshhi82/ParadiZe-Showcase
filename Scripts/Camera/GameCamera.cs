// Game Camera - ported from ZTopia's GameCamera (Assets/-Scripts/Camera/GameCamera.cs) on 2026-11-18 by Claude, adapted to Malbers.
// Put it on the Main Camera. Fixed overhead camera: follows the player from one of 3 preset overhead views; the CameraZoom button
// (Malbers Inputs > Gameplay > CameraZoom = D-pad Up / Z; keyboard V too) steps to the next one. The view never rotates (Yaw), so
// "up on the stick" is always the same way (Malbers camera-relative movement works with it as-is).
//
// What changed from ZTopia (nothing removed):
//  - Target empty = the Malbers main player (MAnimal.MainAnimal, the animal with Is Player on) instead of SurvivorMovement.Player.
//  - The view button is read from the player's PlayerInput action "CameraZoom" (+ optional Zoom Action reference, + keyboard V).
//    ZTopia's D-pad Up tap-vs-hold flashlight check is gone because ParadiZe has no flashlight on D-pad Up.
//  - InView's wall check uses the Line Of Sight Mask field (ZTopia used CharacterAwareness.LosBlockMask, which ParadiZe lacks).
//  - Warns if a CinemachineBrain / Malbers free-look camera on the same object would fight it.
// Kept: HoldView / ReleaseView (Squad Commands menu), Recoil, Shake, InView, SnapToTarget, Fixed Height, NextView.
using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.CameraSystem
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Camera/Game Camera")]
    public class GameCamera : MonoBehaviour
    {
        [System.Serializable]
        public struct View
        {
            public string name;
            [Tooltip("Metres above the target.")] public float height;
            [Tooltip("Look-down angle: 90 = straight down (keep under ~85 so the stick still knows which way is forward).")]
            [Range(30f, 89f)] public float pitch;
        }

        /// <summary> The Game Camera on the main camera (or the last one enabled). </summary>
        public static GameCamera Main { get; private set; }

        [Tooltip("Empty = the Malbers main player (MAnimal with Is Player ticked).")]
        public Transform Target;
        [Tooltip("2026-11-21: always follow the 'Point of Interest' tagged object (cutscenes), else the Player tag / Player layer character " +
                 "(so it follows on leader switch). Also enforces one Player at a time. Off = keep whatever Target is set to.")]
        public bool followPlayer = true;
        private float nextFollowCheck, nextPlayerRule;
        [Tooltip("The preset overhead views; the CameraZoom button steps through them.")]
        [SerializeField] private View[] views =
        {
            new View { name = "Close", height = 7f, pitch = 60f },
            new View { name = "Mid", height = 13f, pitch = 70f },
            new View { name = "High", height = 22f, pitch = 80f },
        };
        [SerializeField] private int startView = 1;
        [Tooltip("Which way the camera faces (degrees around Y). Fixed - the view never turns.")]
        [SerializeField] private float yaw = 0f;
        [SerializeField] private float followSharpness = 8f;
        [Tooltip("2026-11-21: the screen centre sits this far above the target's feet (m), so the body (not the feet) is centred.")]
        [SerializeField] private float centreHeight = 1f;
        [Tooltip("How fast a view change glides to the new height (higher = snappier).")]
        [SerializeField] private float viewSharpness = 4f;
        [Tooltip("Above 0 = always this many metres above the target (the views still set the angle). 0 = the views' heights.")]
        public float fixedHeight = 0f;

        [Header("Input")]
        [Tooltip("Action name on the player's PlayerInput that steps the view (Malbers Inputs: CameraZoom).")]
        [SerializeField] private string viewActionName = "CameraZoom";
        [Tooltip("Optional extra action that steps the view (used when the player has no PlayerInput).")]
        [SerializeField] private InputActionReference zoomAction;
        [Tooltip("Keyboard key that steps the view. None = no key.")]
        [SerializeField] private Key keyboardKey = Key.V;

        [Header("Line of sight")]
        [Tooltip("Layers that block InView (walls, props). ZTopia used CharacterAwareness.LosBlockMask.")]
        [SerializeField] private LayerMask lineOfSightMask = 1;   // Default

        private int view;
        private float height, pitch;
        private Vector3 focus;
        private PlayerInput boundInput;
        private InputAction viewAction;

        /// <summary> The view in use (0..2). </summary>
        public int CurrentView => view;

        // ---- held view (Squad Commands menu): forces one view while the game is paused, gliding on real time
        private int heldView = -1;
        /// <summary> The preset view with the most height (the "zoomed all the way out" one). </summary>
        public int HighestView { get { int best = 0; for (int i = 1; i < views.Length; i++) if (views[i].height > views[best].height) best = i; return best; } }
        /// <summary> The camera is on its highest view (or being held there). </summary>
        public bool AtHighestView => views.Length > 0 && (heldView >= 0 ? heldView : view) == HighestView;
        /// <summary> Glide to this view and stay there (works while paused) until ReleaseView. The normal view is kept for afterwards. </summary>
        public void HoldView(int v) { if (views.Length > 0) heldView = Mathf.Clamp(v, 0, views.Length - 1); }
        /// <summary> Back to the normal view (glides back). </summary>
        public void ReleaseView() { heldView = -1; }
        /// <summary> A view is being held (Squad Commands menu up). </summary>
        public bool ViewHeld => heldView >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Main = null; }   // domain reload is off

        private void OnEnable()
        {
            Main = this;
            zoomAction?.action?.Enable();
        }

        private void OnDisable() { if (Main == this) Main = null; }

        private void Awake()
        {
            // a CinemachineBrain or a Malbers free-look rig on this camera would overwrite our transform every frame
            if (GetComponent("CinemachineBrain") is Behaviour brain && brain.enabled)
                Debug.LogWarning("[GameCamera] '" + name + "' has an enabled CinemachineBrain, which will override this camera. Disable it.", this);
        }

        private void Start()
        {
            view = Mathf.Clamp(startView, 0, views.Length - 1);
            height = fixedHeight > 0f ? fixedHeight : views[view].height; pitch = views[view].pitch;
            if (Target != null) focus = Target.position;
        }

        [Header("Shake / recoil")]
        [Tooltip("Shake falls off over this many metres from the camera's target (explosions far away barely move it).")]
        [SerializeField] private float shakeFalloff = 30f;
        [SerializeField] private float shakeDecay = 6f;
        private float shake; private float shakeSeed;
        [Tooltip("Recoil: how fast the view snaps back on a shot (higher = snappier), and how long it takes to settle back (s).")]
        [SerializeField] private float recoilSnap = 30f, recoilReturn = 1f;
        private Vector3 recoilGoal, recoilNow; private float recoilRate;

        private static GameCamera Find()
        {
            if (Main != null) return Main;
            return Camera.main != null ? Camera.main.GetComponent<GameCamera>() : null;
        }

        /// <summary> Player gunshot: the view jumps back opposite the shot (distance m: pistol ~0.15, shotgun ~0.6) and glides back
        /// over Recoil Return (about a second). A new shot replaces a weaker kick. returnSeconds > 0 = settle over that long instead. </summary>
        public static void Recoil(Vector3 shotDir, float distance, float returnSeconds = -1f)
        {
            var c = Find();
            if (c == null || distance <= 0f) return;
            shotDir.y = 0f; if (shotDir.sqrMagnitude < 0.0001f) return;
            Vector3 kick = -shotDir.normalized * distance;
            if (kick.sqrMagnitude >= c.recoilGoal.sqrMagnitude * 0.8f) c.recoilGoal = kick; else c.recoilGoal += kick * 0.3f;
            c.recoilRate = c.recoilGoal.magnitude / Mathf.Max(0.02f, returnSeconds > 0f ? returnSeconds : c.recoilReturn);
        }

        /// <summary> Shake the view (a gunshot kick, a blast): strength ~0.05 a pistol, 0.3 a big explosion; at = where it happened. </summary>
        public static void Shake(float strength, Vector3 at)
        {
            var c = Find();
            if (c == null) return;
            float d = c.Target != null ? Vector3.Distance(c.Target.position, at) : 0f;
            c.shake = Mathf.Max(c.shake, strength * Mathf.Clamp01(1f - d / Mathf.Max(1f, c.shakeFalloff)));
        }

        /// <summary> The player can see this point: on screen and not behind a wall. </summary>
        public static bool InView(Vector3 point)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            Vector3 vp = cam.WorldToViewportPoint(point);
            if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) return false;
            var gc = Find();
            int mask = gc != null ? gc.lineOfSightMask.value : 1;
            return !Physics.Linecast(cam.transform.position, point, mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary> Jump straight to the target (no glide) - after a teleport / transfer moves the player. </summary>
        public void SnapToTarget(Transform target = null) { if (target != null) Target = target; if (Target != null) focus = Target.position; }

        /// <summary> Step to the next preset view (wraps). </summary>
        public void NextView() { if (views.Length > 0) view = (view + 1) % views.Length; }

        /// <summary> Find the CameraZoom action on the target's PlayerInput (the player can change, so re-check when it does). </summary>
        private void BindViewAction()
        {
            var pi = Target != null ? Target.GetComponentInParent<PlayerInput>() : null;
            if (pi == null && Target != null) pi = Target.GetComponentInChildren<PlayerInput>();
            if (pi == boundInput) return;
            boundInput = pi;
            viewAction = pi != null && pi.actions != null && !string.IsNullOrEmpty(viewActionName) ? pi.actions.FindAction(viewActionName, false) : null;
        }

        private bool ViewPressed()
        {
            bool next = keyboardKey != Key.None && Keyboard.current != null && Keyboard.current[keyboardKey].wasPressedThisFrame;
            if (viewAction != null && viewAction.enabled && viewAction.WasPressedThisFrame()) next = true;
            var za = zoomAction != null ? zoomAction.action : null;
            if (za != null && za != viewAction && za.enabled && za.WasPressedThisFrame()) next = true;
            return next;
        }

        private void LateUpdate()
        {
            if (followPlayer && Time.unscaledTime >= nextFollowCheck)
            {
                nextFollowCheck = Time.unscaledTime + 0.25f;
                if (Time.unscaledTime >= nextPlayerRule) { nextPlayerRule = Time.unscaledTime + 0.5f; PlayerFocus.EnforceSinglePlayer(); }
                var want = PlayerFocus.CameraTarget();
                if (want != null && want != Target) { bool first = Target == null; Target = want; if (first) focus = Target.position; }
            }
            if (Target == null)
            {
                var pm = MAnimal.MainAnimal; if (pm != null) { Target = pm.transform; focus = Target.position; }
                if (Target == null) return;
            }
            BindViewAction();
            if (ViewPressed() && heldView < 0) NextView();   // while a view is held (Squad Commands menu) the button belongs to the menu

            int vi = heldView >= 0 ? heldView : view;
            float vdt = heldView >= 0 ? Time.unscaledDeltaTime : Time.deltaTime;   // held view glides even with the game paused
            float k = 1f - Mathf.Exp(-viewSharpness * vdt);
            height = Mathf.Lerp(height, fixedHeight > 0f ? fixedHeight : views[vi].height, k);
            pitch = Mathf.Lerp(pitch, views[vi].pitch, k);
            focus = Vector3.Lerp(focus, Target.position, 1f - Mathf.Exp(-followSharpness * vdt));

            // sit back far enough that the target is in the middle of the screen at this look-down angle
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            float back = height / Mathf.Tan(pitch * Mathf.Deg2Rad);
            Vector3 flatBack = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            // Z offset comes from height + pitch, so the centre point (feet + Centre Height) is always mid-screen
            Vector3 centre = focus + Vector3.up * centreHeight;
            Vector3 pos = centre + Vector3.up * height + flatBack * back;
            // recoil: snap out fast, settle back over ~1 s
            recoilNow = Vector3.Lerp(recoilNow, recoilGoal, 1f - Mathf.Exp(-recoilSnap * Time.deltaTime));
            recoilGoal = Vector3.MoveTowards(recoilGoal, Vector3.zero, recoilRate * Time.deltaTime);
            pos += recoilNow;
            if (shake > 0.001f)
            {
                shakeSeed += Time.deltaTime * 25f;
                pos += new Vector3(Mathf.PerlinNoise(shakeSeed, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, shakeSeed) - 0.5f) * shake * 2f;
                shake = Mathf.MoveTowards(shake, 0f, shakeDecay * shake * Time.deltaTime + 0.01f * Time.deltaTime);
            }
            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
