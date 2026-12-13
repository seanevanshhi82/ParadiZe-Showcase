// Squad Commands menu - ported from ZTopia's SquadCommandMenu (Assets/-Scripts/World/SquadCommandMenu.cs) on 2026-11-18 by Claude,
// adapted to Malbers. Lives on "Squad Commands HUD" (Assets/-Scripts/-Squad/Squad Commands HUD.prefab, made by
// ParadiZe > Squad > Build Squad Commands HUD). Children: "Dim" (black full-screen image) and "SquadControls" (the Squad Orders card).
//
//   Button South (Malbers Inputs > Gameplay > SquadCommands; keyboard Tab) opens it: the camera glides out to its highest view,
//   the screen dims a little, the game pauses (Time.timeScale 0), the player's Malbers input (MInputLink) is switched off and the
//   SquadCommand map of MainInputs is switched on.
//   Button South again (SquadCommand > ReturnToMain, "Exit" on the card; keyboard Tab / Esc) closes it and undoes all of that.
//
// It will not open when there is no player, the player is dead (Death state / Health 0), or the game is already paused.
// "Only From Highest View" (off by default): Button South only opens it when the camera is already zoomed all the way out.
// Orders: pressing an order button while the menu is up raises OrderPressed(actionName) (EngageHold, ToggleStealth, SpreadRegroup,
// Flank, TakeCover, Charge, Ambush, Advance, HoldPosition, Hide, Retreat). The squad manager listens to it; nothing else is wired here.
// (2026-12-10) An order now closes the menu (Close After Order) and keyboard keys 1-7 / arrows / Q give the orders too.
//
// What changed from ZTopia (nothing removed): SurvivorMovement.Player -> MAnimal.MainAnimal; "switch the Main map off" -> MInputLink
// off; ZTopia's interact / vehicle / paired-move / knocked-down checks have no ParadiZe equivalent yet (see Future Changes.txt).
using System;
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.InputSystem;
using ParadiZe.CameraSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ParadiZe.Squad
{
    [AddComponentMenu("ParadiZe/Squad/Squad Command Menu")]
    public class SquadCommandMenu : MonoBehaviour
    {
        /// <summary> The menu is up (game paused, SquadCommand map on). Other scripts check this to leave its buttons alone. </summary>
        public static bool IsOpen { get; private set; }
        public static SquadCommandMenu Instance { get; private set; }
        /// <summary> An order button was pressed while the menu is up (the action's name in the SquadCommand map). </summary>
        public static event Action<string> OrderPressed;
        /// <summary> Select (SwitchCharacter) was pressed while the menu is up - the squad manager switches character. </summary>
        public static event Action SwitchPressed;
        /// <summary> The menu opened (true) or closed (false). </summary>
        public static event Action<bool> Toggled;

        [Tooltip("The Squad Orders card (SquadControls.png).")]
        public GameObject card;
        [Tooltip("Full-screen black image that dims the game while the menu is up.")]
        public Image dim;
        [Tooltip("How dark the dim gets (0 = none, 1 = black).")]
        [Range(0f, 1f)] public float dimAlpha = 0.35f;
        [Tooltip("Seconds the dim takes to fade in / out (real time).")]
        [Min(0f)] public float dimFadeSeconds = 0.15f;
        [Tooltip("Off: Button South opens it at any camera height and zooms the camera out to its highest view. " +
                 "On: it only opens when the camera is already on its highest view.")]
        public bool onlyFromHighestView = false;
        [Tooltip("Zoom the camera out to its highest view while the menu is up (and back after).")]
        public bool zoomOutCamera = true;
        [Tooltip("Keyboard key that opens / closes it. None = no key.")]
        public Key keyboardKey = Key.Tab;

        [Header("Input")]
        [Tooltip("Action on the player's PlayerInput that opens the menu (Malbers Inputs > Gameplay > SquadCommands = Button South).")]
        public string openActionName = "SquadCommands";
        [Tooltip("The asset holding the SquadCommand map (Assets/-Scripts/MainInputs.inputactions).")]
        public InputActionAsset commandInputs;
        public string commandMapName = "SquadCommand";
        public string closeActionName = "ReturnToMain";
        [Tooltip("Actions in the SquadCommand map that are not orders (no OrderPressed).")]
        public string[] notOrders = { "ReturnToMain", "SwitchCharacter" };

        [Header("Orders (2026-12-10)")]
        [Tooltip("Picking an order closes the menu and un-pauses, so the squad carries it out straight away.")]
        public bool closeAfterOrder = true;
        [Serializable] public struct KeyOrder { public Key key; public string order; }
        [Tooltip("Keyboard keys for the orders while the menu is up (the SquadCommand map only has gamepad buttons). " +
                 "Arrows mirror the d-pad.")]
        public KeyOrder[] keyboardOrders =
        {
            new KeyOrder { key = Key.Digit1, order = "EngageHold" },   new KeyOrder { key = Key.Digit2, order = "ToggleStealth" },
            new KeyOrder { key = Key.Digit3, order = "SpreadRegroup" }, new KeyOrder { key = Key.Digit4, order = "Flank" },
            new KeyOrder { key = Key.Digit5, order = "TakeCover" },    new KeyOrder { key = Key.Digit6, order = "Charge" },
            new KeyOrder { key = Key.Digit7, order = "Ambush" },       new KeyOrder { key = Key.UpArrow, order = "Advance" },
            new KeyOrder { key = Key.RightArrow, order = "HoldPosition" }, new KeyOrder { key = Key.LeftArrow, order = "Hide" },
            new KeyOrder { key = Key.DownArrow, order = "Retreat" },
        };
        [Tooltip("Keyboard key for Switch Character while the menu is up. None = no key.")]
        public Key keyboardSwitchKey = Key.Q;

        private MAnimal player;
        private PlayerInput playerInput;
        private InputAction openA;
        private InputActionMap commandMap;
        private InputAction closeA;
        private readonly List<Behaviour> inputsTurnedOff = new List<Behaviour>();
        private float oldScale = 1f, dimNow;
        private int openedFrame = -1, closedFrame = -1;
        private GameCamera cam;

        /// <summary> Domain reload is off: clear the statics so a new play session starts clean. </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { IsOpen = false; Instance = null; OrderPressed = null; SwitchPressed = null; Toggled = null; }

        private void OnEnable() { Instance = this; }

        private void OnDisable()
        {
            if (IsOpen) Close();
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            dimNow = 0f;
            if (card != null) card.SetActive(false);
            ApplyDim();
            if (commandInputs != null) commandMap = commandInputs.FindActionMap(commandMapName, false);
            closeA = commandMap?.FindAction(closeActionName, false);
            if (commandMap == null) Debug.LogWarning("[Squad Commands] no '" + commandMapName + "' map - drag MainInputs into Command Inputs. Tab / Esc still work.", this);
        }

        private void Update()
        {
            Bind();
            if (IsOpen)
            {
                if (Time.frameCount != openedFrame && ClosePressed()) Close();
                else if (Time.frameCount != openedFrame) RaiseOrders();
            }
            else if (Time.frameCount != closedFrame && OpenPressed()) TryOpen();

            float goal = IsOpen ? dimAlpha : 0f;
            float rate = dimFadeSeconds > 0f ? Mathf.Max(0.01f, dimAlpha) / dimFadeSeconds : 999f;
            dimNow = Mathf.MoveTowards(dimNow, goal, rate * Time.unscaledDeltaTime);
            ApplyDim();
        }

        /// <summary> Follow the Malbers main player (it can change with a squad switch). </summary>
        private void Bind()
        {
            if (IsOpen) return;   // keep what we switched off until we switch it back
            var p = MAnimal.MainAnimal;
            if (p == player) return;
            player = p;
            playerInput = p != null ? p.GetComponentInChildren<PlayerInput>() : null;
            if (playerInput == null && p != null) playerInput = p.GetComponentInParent<PlayerInput>();
            openA = playerInput != null && playerInput.actions != null ? playerInput.actions.FindAction(openActionName, false) : null;
        }

        private bool KeyPressed() => keyboardKey != Key.None && Keyboard.current != null && Keyboard.current[keyboardKey].wasPressedThisFrame;

        private bool OpenPressed() => (openA != null && openA.enabled && openA.WasPressedThisFrame()) || KeyPressed();

        private bool ClosePressed()
        {
            bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            return (closeA != null && closeA.WasPressedThisFrame()) || KeyPressed() || esc;
        }

        private void RaiseOrders()
        {
            // (2026-12-10) collect first, then act: an order closes the menu, which disables the map mid-loop otherwise
            string given = null;
            bool switched = Keyboard.current != null && keyboardSwitchKey != Key.None && Keyboard.current[keyboardSwitchKey].wasPressedThisFrame;
            if (commandMap != null)
            {
                var sw = commandMap.FindAction("SwitchCharacter", false);
                if (sw != null && sw.WasPressedThisFrame()) switched = true;
                foreach (var a in commandMap.actions)
                    if (Array.IndexOf(notOrders, a.name) < 0 && a.WasPressedThisFrame()) { given = a.name; break; }
            }
            if (given == null && Keyboard.current != null && keyboardOrders != null)
                foreach (var k in keyboardOrders)
                    if (k.key != Key.None && !string.IsNullOrEmpty(k.order) && Keyboard.current[k.key].wasPressedThisFrame) { given = k.order; break; }
            if (switched) SwitchPressed?.Invoke();
            if (given == null) return;
            OrderPressed?.Invoke(given);
            if (closeAfterOrder) Close();
        }

        /// <summary> The player is dead (Death state or Health 0). </summary>
        private static bool IsDead(MAnimal a)
        {
            if (a == null) return true;
            if (a.ActiveStateID != null && a.ActiveStateID.ID == StateEnum.Death) return true;
            var stats = a.GetComponent<Stats>();
            if (stats != null && stats.stats != null)
                foreach (var s in stats.stats) if (s != null && s.ID != null && s.ID.name == "Health" && s.Value <= 0f) return true;
            return false;
        }

        /// <summary> Open the menu if nothing stops it. Returns true when it opened. </summary>
        public bool TryOpen()
        {
            if (IsOpen) return true;
            var p = MAnimal.MainAnimal;
            if (p == null) return false;
            if (Time.timeScale <= 0f) return false;                       // already paused (pause menu, hit stop)
            if (IsDead(p)) return false;
            cam = GameCamera.Main != null ? GameCamera.Main : (Camera.main != null ? Camera.main.GetComponent<GameCamera>() : null);
            if (onlyFromHighestView && cam != null && !cam.AtHighestView) return false;
            Open(p);
            return true;
        }

        private void Open(MAnimal p)
        {
            IsOpen = true; openedFrame = Time.frameCount;
            oldScale = Time.timeScale; Time.timeScale = 0f;
            // the player's Malbers input off (MInputLink zeroes Move when disabled); ZTopia switched the Main map off here
            inputsTurnedOff.Clear();
            foreach (var link in p.GetComponentsInChildren<MInputLink>()) if (link.enabled) { link.enabled = false; inputsTurnedOff.Add(link); }
            commandMap?.Enable();
            if (cam != null && zoomOutCamera) cam.HoldView(cam.HighestView);
            if (card != null) card.SetActive(true);
            Toggled?.Invoke(true);
        }

        /// <summary> Close the menu: un-pause, player input back, camera back, dim fades. </summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false; closedFrame = Time.frameCount;
            commandMap?.Disable();
            foreach (var b in inputsTurnedOff) if (b != null) b.enabled = true;
            inputsTurnedOff.Clear();
            Time.timeScale = oldScale <= 0f ? 1f : oldScale;
            if (cam != null) cam.ReleaseView();
            if (card != null) card.SetActive(false);
            Toggled?.Invoke(false);
        }

        /// <summary> The squad manager handed control to another character while the menu is up: keep the NEW player's input off
        /// until the menu closes, and don't turn the old one's back on (it is AI now). </summary>
        public void PlayerChanged(MAnimal newPlayer)
        {
            if (!IsOpen || newPlayer == null) return;
            inputsTurnedOff.Clear();
            foreach (var link in newPlayer.GetComponentsInChildren<MInputLink>()) if (link.enabled) { link.enabled = false; inputsTurnedOff.Add(link); }
            player = null;   // Bind() picks up the new player's open button after the menu closes
        }

        private void ApplyDim()
        {
            if (dim == null) return;
            var c = dim.color; c.a = dimNow; dim.color = c;
            bool on = dimNow > 0.001f;
            if (dim.gameObject.activeSelf != on) dim.gameObject.SetActive(on);
        }
    }
}
