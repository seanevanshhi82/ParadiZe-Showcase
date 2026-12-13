using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace ParadiZe.CameraSystem
{
    /// <summary>
    /// Fixed-rotation follow camera that steps between zoom presets (default 3) on a button press.
    /// The camera never rotates: it keeps <see cref="fixedRotation"/> and only slides along its own
    /// view axis (plus an optional per-preset height) to frame the follow target.
    ///
    /// Put it on the Camera object (or a parent rig of the Camera). Drive the follow target from code
    /// with <see cref="SetTarget"/> (e.g. when switching squad members).
    ///
    /// If the Camera has a CinemachineBrain, the brain will overwrite this transform: disable the brain
    /// (or use a separate Camera) when this component is in charge.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Camera/Fixed Preset Zoom Camera")]
    public class FixedPresetZoomCamera : MonoBehaviour
    {
        [Serializable]
        public class ZoomPreset
        {
            [Tooltip("Label for the inspector/debug only.")]
            public string name = "Preset";

            [Tooltip("Distance from the look point back along the camera's (fixed) view direction.")]
            [Min(0.1f)] public float distance = 10f;

            [Tooltip("Extra world-space offset added to the camera position for this preset (e.g. raise or shift it). Usually leave at zero.")]
            public Vector3 extraOffset = Vector3.zero;

            [Tooltip("Field of view for this preset. 0 = leave the Camera's FOV alone.")]
            [Range(0f, 120f)] public float fieldOfView = 0f;
        }

        [Header("Target")]
        [Tooltip("What the camera follows (the player / current squad leader). Can be changed at runtime with SetTarget().")]
        [SerializeField] private Transform target;

        [Tooltip("Point on the target the camera looks at, in world space relative to the target's position (e.g. chest height).")]
        public Vector3 lookOffset = new Vector3(0f, 1.2f, 0f);

        [Header("Fixed Rotation")]
        [Tooltip("The camera's rotation, in degrees. It never changes at runtime. X = pitch (look down), Y = yaw (compass direction).")]
        public Vector3 fixedRotation = new Vector3(50f, 0f, 0f);

        [Header("Zoom Presets")]
        [Tooltip("Zoom levels the camera cycles through, closest first.")]
        public ZoomPreset[] presets =
        {
            new ZoomPreset { name = "Close", distance = 8f,  fieldOfView = 0f },
            new ZoomPreset { name = "Mid",   distance = 14f, fieldOfView = 0f },
            new ZoomPreset { name = "Far",   distance = 22f, fieldOfView = 0f },
        };

        [Tooltip("Preset used when the game starts.")]
        [Min(0)] public int startPreset = 1;

        [Tooltip("When cycling: true = Close > Mid > Far > Close ...  false = Close > Mid > Far > Mid > Close (ping-pong).")]
        public bool wrapAround = true;

        [Header("Input")]
        [Tooltip("Button action that cycles the zoom preset (Malbers Inputs > Gameplay > CameraZoom).")]
        public InputActionReference zoomAction;

        [Tooltip("Enable the action in OnEnable. Leave on unless another system already enables the asset.")]
        public bool enableActionOnEnable = true;

        [Header("Smoothing")]
        [Tooltip("Seconds to settle on the target when it moves. 0 = locked rigidly to the target.")]
        [Min(0f)] public float followSmoothTime = 0.12f;

        [Tooltip("Seconds to blend between zoom presets.")]
        [Min(0f)] public float zoomSmoothTime = 0.35f;

        [Tooltip("Seconds to glide to a new target when SetTarget() is called without snap (squad switch).")]
        [Min(0f)] public float retargetSmoothTime = 0.6f;

        [Tooltip("Use unscaled time (camera keeps moving while the game is slowed). Off = stops when paused.")]
        public bool useUnscaledTime = false;

        [Header("References")]
        [Tooltip("Camera whose FOV the presets change. Empty = Camera on this object or its children.")]
        public Camera cam;

        [Header("Events")]
        [Tooltip("Called with the new preset index whenever the zoom preset changes.")]
        public UnityEvent<int> OnPresetChanged = new UnityEvent<int>();

        /// <summary>Current follow target.</summary>
        public Transform Target => target;

        /// <summary>Index of the preset the camera is moving to / at.</summary>
        public int CurrentPreset { get; private set; }

        private float currentDistance;
        private float distanceVelocity;
        private Vector3 currentExtra;
        private Vector3 extraVelocity;
        private float currentFov;
        private float fovVelocity;
        private Vector3 smoothedLookPoint;
        private Vector3 lookVelocity;
        private float activeFollowSmooth;
        private int pingPongDir = 1;
        private bool initialised;

        private float Delta => useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        private void Reset()
        {
            cam = GetComponentInChildren<Camera>();
        }

        private void Awake()
        {
            if (cam == null) cam = GetComponentInChildren<Camera>();

            // Warn once: a CinemachineBrain on the same camera will fight this script.
            if (cam != null && cam.GetComponent("CinemachineBrain") is Behaviour brain && brain.enabled)
                Debug.LogWarning($"[{nameof(FixedPresetZoomCamera)}] '{cam.name}' has an enabled CinemachineBrain, which will override this camera. Disable it or use another Camera.", this);
        }

        private void OnEnable()
        {
            if (zoomAction != null && zoomAction.action != null)
            {
                zoomAction.action.performed += OnZoomPerformed;
                if (enableActionOnEnable) zoomAction.action.Enable();
            }
        }

        private void OnDisable()
        {
            if (zoomAction != null && zoomAction.action != null)
                zoomAction.action.performed -= OnZoomPerformed;
        }

        private void Start()
        {
            if (presets == null || presets.Length == 0)
            {
                Debug.LogWarning($"[{nameof(FixedPresetZoomCamera)}] No zoom presets set.", this);
                return;
            }
            CurrentPreset = Mathf.Clamp(startPreset, 0, presets.Length - 1);
            SnapToCurrent();
        }

        private void OnZoomPerformed(InputAction.CallbackContext _)
        {
            if (!useUnscaledTime && Time.timeScale == 0f) return; // ignore while paused
            NextPreset();
        }

        /// <summary>Step to the next zoom preset (wraps or ping-pongs per <see cref="wrapAround"/>).</summary>
        public void NextPreset()
        {
            if (presets == null || presets.Length < 2) return;

            int next;
            if (wrapAround)
            {
                next = (CurrentPreset + 1) % presets.Length;
            }
            else
            {
                if (CurrentPreset + pingPongDir >= presets.Length || CurrentPreset + pingPongDir < 0) pingPongDir = -pingPongDir;
                next = CurrentPreset + pingPongDir;
            }
            SetPreset(next);
        }

        /// <summary>Move (smoothly) to a specific preset.</summary>
        public void SetPreset(int index)
        {
            if (presets == null || presets.Length == 0) return;
            index = Mathf.Clamp(index, 0, presets.Length - 1);
            if (index == CurrentPreset) return;
            CurrentPreset = index;
            OnPresetChanged.Invoke(CurrentPreset);
        }

        /// <summary>
        /// Change who the camera follows (e.g. new squad leader).
        /// snap = true jumps instantly, false glides over <see cref="retargetSmoothTime"/>.
        /// </summary>
        public void SetTarget(Transform newTarget, bool snap = false)
        {
            target = newTarget;
            if (target == null) return;

            if (snap || !initialised) SnapToCurrent();
            else activeFollowSmooth = Mathf.Max(followSmoothTime, retargetSmoothTime);
        }

        /// <summary>Jump straight to the current preset and target with no smoothing.</summary>
        public void SnapToCurrent()
        {
            if (presets == null || presets.Length == 0) return;
            var p = presets[CurrentPreset];
            currentDistance = p.distance;
            currentExtra = p.extraOffset;
            currentFov = p.fieldOfView > 0f ? p.fieldOfView : (cam != null ? cam.fieldOfView : 60f);
            distanceVelocity = fovVelocity = 0f;
            extraVelocity = lookVelocity = Vector3.zero;
            activeFollowSmooth = followSmoothTime;

            if (target != null) smoothedLookPoint = target.position + lookOffset;
            initialised = target != null;
            Apply();
        }

        private void LateUpdate()
        {
            if (presets == null || presets.Length == 0 || target == null) return;
            if (!initialised) { SnapToCurrent(); return; }

            float dt = Delta;
            if (dt <= 0f) return;

            var p = presets[CurrentPreset];

            // Zoom blend
            currentDistance = Mathf.SmoothDamp(currentDistance, p.distance, ref distanceVelocity, zoomSmoothTime, Mathf.Infinity, dt);
            currentExtra = Vector3.SmoothDamp(currentExtra, p.extraOffset, ref extraVelocity, zoomSmoothTime, Mathf.Infinity, dt);
            if (p.fieldOfView > 0f)
                currentFov = Mathf.SmoothDamp(currentFov, p.fieldOfView, ref fovVelocity, zoomSmoothTime, Mathf.Infinity, dt);

            // Follow
            Vector3 goal = target.position + lookOffset;
            smoothedLookPoint = activeFollowSmooth > 0f
                ? Vector3.SmoothDamp(smoothedLookPoint, goal, ref lookVelocity, activeFollowSmooth, Mathf.Infinity, dt)
                : goal;

            // After a retarget glide, fall back to the normal follow smoothing once we are close.
            if (activeFollowSmooth > followSmoothTime && (smoothedLookPoint - goal).sqrMagnitude < 0.01f)
                activeFollowSmooth = followSmoothTime;

            Apply();
        }

        private void Apply()
        {
            Quaternion rot = Quaternion.Euler(fixedRotation);
            transform.SetPositionAndRotation(smoothedLookPoint - rot * Vector3.forward * currentDistance + currentExtra, rot);

            if (cam != null && presets[CurrentPreset].fieldOfView > 0f && !cam.orthographic)
                cam.fieldOfView = currentFov;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (presets != null && presets.Length > 0) startPreset = Mathf.Clamp(startPreset, 0, presets.Length - 1);
        }

        private void OnDrawGizmosSelected()
        {
            if (target == null || presets == null) return;
            Quaternion rot = Quaternion.Euler(fixedRotation);
            Vector3 look = target.position + lookOffset;
            for (int i = 0; i < presets.Length; i++)
            {
                Vector3 pos = look - rot * Vector3.forward * presets[i].distance + presets[i].extraOffset;
                Gizmos.color = i == CurrentPreset ? Color.yellow : Color.cyan;
                Gizmos.DrawWireSphere(pos, 0.3f);
                Gizmos.DrawLine(pos, look);
            }
        }
#endif
    }
}
