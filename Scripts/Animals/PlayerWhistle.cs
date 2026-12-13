// Player whistle + dog Interact button (Claude 2026-11-30, Sean: double tap X (Button West, the Interact button) quickly when nothing
// else is interactable = whistle; volume in the inspector, default 10%). ParadiZe port of ZTopia's SurvivorWhistle (Salvage zip).
//  Reads the player's (MAnimal.MainAnimal) PlayerInput "Interact" action, plus an optional keyboard key.
//  - Something in the player's Malbers MInteractor focus (door, item...) = this does nothing; Malbers handles the press.
//  - A DogCompanion within Dog Reach: single tap = DogCompanion.Interact (calm / tame, Stay <-> Follow), double tap = DogCompanion.DoubleTap (food / treat).
//  - Nothing in reach: double tap = whistle. Plays the Call Whistle clip and emits a Whistle Noise from the player:
//    tamed dogs come back and follow, wild dogs come over if they trust you, AnimalBrains with Answers Whistle come too.
//  One per scene. If no scene object has it, one is made at scene start with the defaults (add it to a scene object to keep your settings;
//  in a build the Clip must be set on that scene object, the Editor finds the Call Whistle clip by itself).
using System;
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ParadiZe.Animals
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Animals/Player Whistle")]
    public class PlayerWhistle : MonoBehaviour
    {
        public static event Action<Transform> Whistled;

        [Tooltip("The whistle sound (Assets/-SFX/freesound_community-calling-whistle-41861; the Editor fills an empty slot).")]
        public AudioClip clip;
        [Tooltip("Whistle volume (Sean 2026-11-30: 10%).")]
        [Range(0f, 1f)] public float volume = 0.1f;
        [Tooltip("How far it carries (m). Dogs also have their own Whistle Hear Range.")]
        public float noiseRadius = 35f;
        [Tooltip("Seconds before the next whistle (ZTopia value, Sean 2026-11-10: 30). Presses during it do nothing.")]
        public float cooldown = 30f;
        [Tooltip("Two Interact presses within this many seconds = a double tap.")]
        public float doubleTapWindow = 0.35f;
        [Tooltip("A DogCompanion this close to the player (m) takes the Interact presses instead of the whistle.")]
        public float dogReach = 2.5f;
        [Tooltip("PlayerInput action used (MainInputs: Gamepad Button West).")]
        public string interactAction = "Interact";
        [Tooltip("Extra keyboard key that counts as Interact (None = only the input action).")]
        public Key keyboardKey = Key.None;
        public bool debugLog = false;

        public float LastWhistleTime { get; private set; } = -100f;
        public bool Ready => Time.time - LastWhistleTime >= cooldown;

        private MAnimal player; private PlayerInput playerInput; private InputAction interactA; private MInteractor interactor;
        private AudioSource source; private float pendingTap = -1f; private DogCompanion pendingDog;

        private void Reset() => AutoClip();
        private void OnValidate() => AutoClip();
        private void Awake() { AutoClip(); source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = 0f; }

        private void AutoClip()
        {
#if UNITY_EDITOR
            if (clip != null) return;
            foreach (var g in UnityEditor.AssetDatabase.FindAssets("calling-whistle t:AudioClip"))
            { clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(UnityEditor.AssetDatabase.GUIDToAssetPath(g)); if (clip != null) break; }
#endif
        }

        private void Bind()
        {
            var p = MAnimal.MainAnimal;
            if (p == player) return;
            player = p; pendingTap = -1f;
            playerInput = p != null ? p.GetComponentInChildren<PlayerInput>() : null;
            if (playerInput == null && p != null) playerInput = p.GetComponentInParent<PlayerInput>();
            interactA = playerInput != null && playerInput.actions != null ? playerInput.actions.FindAction(interactAction, false) : null;
            interactor = p != null ? p.GetComponentInChildren<MInteractor>() : null;
        }

        private bool Pressed() => (interactA != null && interactA.enabled && interactA.WasPressedThisFrame())
                                  || (keyboardKey != Key.None && Keyboard.current != null && Keyboard.current[keyboardKey].wasPressedThisFrame);

        private bool SomethingFocused() => interactor != null && interactor.FocusedInteractables != null && interactor.FocusedInteractables.Count > 0;

        private void Update()
        {
            Bind();
            if (player == null) return;
            if (pendingTap >= 0f && Time.time - pendingTap > doubleTapWindow)   // single tap
            {
                if (pendingDog != null && !SomethingFocused()) pendingDog.Interact(player.transform);
                pendingTap = -1f; pendingDog = null;
            }
            if (!Pressed()) return;
            if (SomethingFocused()) { pendingTap = -1f; pendingDog = null; return; }   // Malbers interaction has it
            if (pendingTap >= 0f)                                                      // double tap
            {
                var dog = pendingDog != null ? pendingDog : DogInReach();
                pendingTap = -1f; pendingDog = null;
                if (dog != null) dog.DoubleTap(player.transform); else Whistle();
                return;
            }
            pendingTap = Time.time; pendingDog = DogInReach();
        }

        private DogCompanion DogInReach()
        {
            DogCompanion best = null; float bd = dogReach * dogReach;
            foreach (var d in DogCompanion.All)
            {
                if (d == null || d.IsDead) continue;
                float s = (d.transform.position - player.transform.position).sqrMagnitude;
                if (s < bd) { bd = s; best = d; }
            }
            return best;
        }

        /// <summary> Whistle now from the player (false = cooling down, no player, or the player is dead). </summary>
        public bool Whistle()
        {
            Bind();
            if (!Ready || player == null) return false;
            if (DamageReceivers.Of(player.transform) is IDamageReceiver h && h.IsDead) return false;
            LastWhistleTime = Time.time;
            if (clip == null) AutoClip();
            if (clip != null) source.PlayOneShot(clip, volume);
            else Debug.LogWarning("[Whistle] no whistle clip - set Player Whistle > Clip.", this);
            Noise.Emit(player.transform.position + Vector3.up * 1.6f, NoiseKind.Whistle, noiseRadius, player.gameObject);
            Whistled?.Invoke(player.transform);
            if (debugLog) Debug.Log($"[Whistle] {player.name} whistled.", this);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Whistled = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureOne()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
            Make();
        }
        private static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Make();
        private static void Make() { if (FindAnyObjectByType<PlayerWhistle>() == null) new GameObject("Player Whistle").AddComponent<PlayerWhistle>(); }
    }
}
