// Squad Manager - 2026-11-18 Claude. A lean rebuild of ZTopia's SquadManager (Assets/-Scripts/Survivor/SquadManager.cs) on Malbers
// (Sean chose "rebuild"). One SquadManager per squad: Player, Allied, Neutral or Hostile.
//
//  - Player squad: the player is its leader. Select (Malbers Inputs > Gameplay > SwitchSquadMember; keyboard `) hands control to the
//    next living member and the Game Camera follows. When the player dies, control passes on by itself. AI members follow the
//    leader in a loose formation (Malbers AI + NavMesh, so they path round buildings) and fight what threatens the squad.
//  - Allied: friends of the player. Neutral: only fight infected that come close. Hostile: fight the player / allied / neutral squads.
//    The non-player squads hold the ground they start on (Guard Radius) and fight what comes close.
//  - Infected (InfectedBehavior) are everyone's enemy.
//  - Orders: the Squad Commands menu (Button South) raises SquadCommandMenu.OrderPressed; the player squad acts on them:
//      Y  Engage / Hold Fire (toggle)     B  Stealth (toggle: crouch)      X  Spread / Regroup (toggle: formation width)
//      D-pad Up Advance   Right Hold Position   Left Hide   Down Retreat
//      LB Take Cover   RB Flank   RT Charge   LT Ambush        Select (in the menu) = switch character
//
// How a member is driven:
//  - Player: PlayerInput + MInputLink on, MAnimalAIControl off, MAnimal.SetMainPlayer(), layer "Player", tag "Player".
//  - AI: PlayerInput off, MAnimalAIControl on (it switches MInputLink off itself), layer "SquadMember" (player squad) or the
//    side's layer (Ally / Neutral / Hostile), tag "CompanionAI". Infected target all of those layers.
//  - Members without Malbers AI get it at runtime: a child "Squad AI Agent" with a NavMeshAgent, and MAnimalAIControl on the root.
//    No prefab is changed. The scene needs a baked NavMesh (NavMeshSurface) for AI members to move.
//  - Fighting: walk / run to the target (MAnimalAIControl.SetTarget), then Malbers mode Attack1 (random ability) at a paced rhythm.
//  - 2026-11-20 (Sean): Select = the TOP living member (first after the leader) takes over; the old leader goes to the BOTTOM and the
//    rest move up one (Members[0] is always the leader). Player Only Inputs (per character) switch the shared-action input scripts off
//    on AI members. Followers keep Personal Space (Malbers external force), walk in formation when the leader has an Experienced Leader
//    trait (Momentum), else a loose random pattern; draw / store weapons with the leader (melee swings use MainAttack); and only fight
//    enemies they have line of sight to (Vision Cone rays).
//
//  - 2026-11-20: members with a gun drawn aim + shoot it and use cover behind any object (-Combat/Shooting/AIGunner.cs).
// From ZTopia, NOT ported (no ParadiZe system yet; noted in Future Changes.txt): relax / base jobs / curfew / jail, vehicles,
// helping push, fence vault follow, surrender, travel adopt (AdoptMembers / TakeControl are kept).
using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Controller.AI;
using MalbersAnimations.InputSystem;
using ParadiZe.CameraSystem;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace ParadiZe.Squad
{
    public enum SquadSide { Player, Allied, Neutral, Hostile }
    public enum SquadOrder { Follow, HoldPosition, Advance, Retreat, Hide, TakeCover, Flank, Charge, Ambush }

    [AddComponentMenu("ParadiZe/Squad/Squad Manager")]
    [DefaultExecutionOrder(50)]
    public class SquadManager : MonoBehaviour
    {
        [Header("Squad")]
        public SquadSide side = SquadSide.Player;
        public string squadName = "Squad";
        [Tooltip("Drag the parent object holding this squad's characters here: they fill Members in hierarchy order (top = first = the " +
                 "leader for AI squads). Empty = a scene object named after the side ('Player Squad', 'Ally Squad', 'Neutral Squad', 'Hostile Squad').")]
        public Transform membersParent;
        [Tooltip("Members (Malbers characters).")]
        public List<MAnimal> members = new List<MAnimal>();
        [Tooltip("Player squad: also take in every humanoid Malbers character no other squad lists (infected and animals are skipped).")]
        public bool autoCollect = true;
        [Tooltip("Player squad: who you play when the scene starts. Empty = the first member.")]
        public MAnimal startLeader;
        [Tooltip("Player squad: also hand control on when the player is only knocked down. Off = only on death (ZTopia default).")]
        public bool switchWhenLeaderDown = false;
        [Tooltip("Keyboard key that switches character (gamepad: Select). None = no key.")]
        public Key switchKey = Key.Backquote;

        [Header("Formation")]
        [Tooltip("Followers keep about this far behind the leader (m), spread sideways by Spacing.")]
        [SerializeField] private float followDistance = 2.5f, spacing = 1.8f;
        [Tooltip("Spread order: formation width and depth are multiplied by this.")]
        [SerializeField] private float spreadMultiplier = 2.2f;
        [Tooltip("A member re-paths when its formation spot moves more than this (m).")]
        [SerializeField] private float repathDistance = 0.75f;
        [Tooltip("Members run (sprint) when their spot is farther than this (m).")]
        [SerializeField] private float sprintBeyond = 6f;

        public enum FollowStyle { ByLeaderTrait, AlwaysFormation, AlwaysLoose }
        [Tooltip("By Leader Trait: formation when the leader has a Momentum trait with Experienced Leader ticked, otherwise a loose random pattern.")]
        public FollowStyle followStyle = FollowStyle.ByLeaderTrait;

        public enum FormationShape { Classic, Point, Line, Square, Spread, Column, TwinColumn, Staggered }
        [Tooltip("2026-11-21: shape used whenever the squad walks in formation. Classic = the original two-per-row line. " +
                 "Point = wedge, leader at the tip. Line = side by side, leader in the middle. Square = box, leader at a front corner. " +
                 "Spread = wide diamond round the leader. Column = single file behind the leader. Twin Column = two files behind the leader. Staggered = two rows, leader mid front, back row in the front row's gaps. " +
                 "Shapes grow with the number of followers.")]
        public FormationShape formationShape = FormationShape.Classic;
        [Tooltip("Gap between neighbours in the preset shapes (m). Spread order multiplies it.")]
        [SerializeField] private float formationGap = 2f;
        [Tooltip("Loose follow: followers pick a random spot this far from the leader (m), mostly behind, and pick again every few seconds.")]
        [SerializeField] private Vector2 looseDistance = new Vector2(2.2f, 4.5f);
        [Tooltip("Characters keep at least this much room between them (m, centre to centre). Followers step aside when closer.")]
        [SerializeField] private float personalSpace = 1.3f;

        [Header("Weapons")]
        [Tooltip("Followers draw their weapon when the leader draws, and put it away when the leader does.")]
        public bool drawWithLeader = true;

        [Header("Fighting")]
        [Tooltip("Only fight enemies the member can see (line of sight rays to chest / feet; walls block). Uses the member's Vision Cone blockers if it has one.")]
        public bool needLineOfSight = true;
        [Tooltip("Layers that block sight when the member has no Vision Cone.")]
        [SerializeField] private LayerMask sightBlockers = ~0;   // 2026-11-21: set to everything except the character layers in Reset / the Scene Manager prefab
        [Tooltip("Fight targets this close to the squad (m). Hostile squads use 1.5 x.")]
        [SerializeField] private float engageRange = 12f;
        [Tooltip("Non-player squads stay within this of where they started (m).")]
        [SerializeField] private float guardRadius = 8f;
        [Tooltip("Swing when the target is this close (m).")]
        [SerializeField] private float attackReach = 1.6f;
        [Tooltip("Seconds between an AI member's swings (random in this range).")]
        [SerializeField] private Vector2 swingEvery = new Vector2(0.9f, 1.8f);
        [Tooltip("Malbers mode used to attack (Attack1 = 1). Ability -1 = random.")]
        [SerializeField] private int attackModeID = 1;
        [Tooltip("Hold Fire: still defend when an enemy is this close (m).")]
        [SerializeField] private float selfDefenceRange = 2.2f;
        [Tooltip("Badly hurt (Health under this fraction) and an enemy close: fall back to the leader / home.")]
        [Range(0f, 1f)] [SerializeField] private float fallBackHealth = 0.3f;

        [Header("Guns (2026-11-20)")]
        [Tooltip("AI members with a gun drawn aim and shoot it (AI Gunner) instead of punching. Members with a weapon manager and no AI Gunner get one at runtime (prefabs unchanged).")]
        public bool aiShootGuns = true;
        [Tooltip("Allied / Neutral / Hostile squads: draw a gun (first holster holding one) when a fight starts.")]
        public bool npcDrawGuns = true;
        [Tooltip("(2026-11-21 Sean) AI members draw their own melee weapon or gun when a target comes into range, even if the leader hasn't.")]
        public bool drawForFights = true;
        [Tooltip("Chance (0-1) a member with plenty of ammo picks its gun for a close fight instead of melee. Re-rolled every few seconds, so fights mix guns and melee (guns only = too easy).")]
        [Range(0f, 1f)] public float gunChance = 0.4f;
        [Tooltip("Seconds between re-picking gun or melee during a fight (random in range).")]
        public Vector2 weaponRollEvery = new Vector2(6f, 10f);
        [Tooltip("Targets farther than this (m) get shot as they approach (when the member has ammo); closer = the gun / melee roll above.")]
        [Min(1f)] public float shootApproachingBeyond = 7f;

        [Header("Orders (player squad)")]
        [SerializeField] private float advanceDistance = 10f;
        [SerializeField] private float retreatSeconds = 5f;
        [Tooltip("Retreat: how far past the leader, away from the nearest enemy, the squad falls back (2026-12-10).")]
        [SerializeField, Min(0f)] private float retreatDistance = 6f;
        [SerializeField] private float coverSearchRadius = 8f;
        [Tooltip("Layers that count as cover (walls, props).")]
        [SerializeField] private LayerMask coverMask = 1;
        [SerializeField] private float flankOffset = 6f;
        [SerializeField] private float chargeRange = 25f;
        [Tooltip("Ambush: everyone attacks when an enemy comes this close to any member (m).")]
        [SerializeField] private float ambushRange = 6f;
        [Tooltip("Show the order name on screen for a moment when it is given.")]
        public bool showOrderToast = true;

        [Header("Squad state hooks (2026-11-21, ready for the Faction / Surrender systems)")]
        [Tooltip("Tick in Play mode (or call BreakupSquad()): members are split up - no following, orders, leader perks or squad support. Untick to regroup.")]
        public bool breakupSquad;
        [Tooltip("Tick in Play mode (or call SurrenderSquad()): every member puts weapons away, stops fighting and moves to the Prisoners layer. Untick to release.")]
        public bool squadSurrendered;
        [Tooltip("Tick in Play mode (or call DisbandSquad()): members abandon their leader (and later their faction) and leave this squad. One-way.")]
        public bool disbandSquad;
        public UnityEngine.Events.UnityEvent onBreakup = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent onRegroup = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent onSurrender = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent onRelease = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent onDisband = new UnityEngine.Events.UnityEvent();

        [Header("Debug")]
        [Tooltip("Show a label over every member: what they are doing and their target.")]
        public bool showDebugLabels = false;

        // ---------------------------------------------------------------- state
        public static readonly List<SquadManager> All = new List<SquadManager>();
        public static SquadManager PlayerSquad { get; private set; }
        public MAnimal Leader { get; private set; }
        public SquadOrder Order { get; private set; } = SquadOrder.Follow;
        public bool HoldFire { get; private set; }
        public bool Stealth { get; private set; }
        public bool Spread { get; private set; }
        /// <summary> Raised when the player squad gets an order or a toggle changes (text = what changed). </summary>
        public static event System.Action<SquadManager, string> OrderChanged;
        /// <summary> Raised when control passes to another member. </summary>
        public static event System.Action<MAnimal> PlayerChanged;
        public bool Has(MAnimal m) => m != null && members.Contains(m);

        private class Brain
        {
            public MAnimalAIControl ai;
            public Vector3 home, holdPoint, lastGoal = new Vector3(9999f, 9999f, 9999f);
            public Transform target, chasing;
            public float nextThink, nextSwing, nextLooseRoll, nextWeaponTry, releaseAttackAt;
            public Vector3 looseOffset;
            public bool hasHold, attackHeld, pushing, wantGun;
            public float nextGunRoll, nextStepAside;
            public MWeaponManager weapons;
            public ParadiZe.AI.Vision.VisionCone vision;
            public ParadiZe.Combat.AIGunner gunner;
            public string doing = "-";
        }
        private readonly Dictionary<MAnimal, Brain> brains = new Dictionary<MAnimal, Brain>();
        private int lastSwitchFrame = -1;
        private float orderUntil, toastUntil;
        private string toast;
        private Transform flankTarget;
        private PlayerInput boundInput;
        private InputAction switchA;

        private static readonly List<InfectedBehavior> infected = new List<InfectedBehavior>();
        private static float infectedRefreshAt = -1f;

        /// <summary> Enter Play Mode Options has domain reload off: clear the statics so a new play session starts clean. </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); PlayerSquad = null; infected.Clear(); infectedRefreshAt = -1f; OrderChanged = null; PlayerChanged = null; SquadBrokenUp = null; SquadRegrouped = null; SquadSurrendered = null; SquadReleased = null; SquadDisbanded = null; SquadDestroyed = null; }

        private void OnEnable()
        {
            All.Add(this);
            if (side == SquadSide.Player) PlayerSquad = this;
            SquadCommandMenu.OrderPressed += OnOrderPressed;
            SquadCommandMenu.SwitchPressed += OnSwitchPressed;
        }

        private void OnDisable()
        {
            All.Remove(this);
            if (PlayerSquad == this) PlayerSquad = null;
            SquadCommandMenu.OrderPressed -= OnOrderPressed;
            SquadCommandMenu.SwitchPressed -= OnSwitchPressed;
        }

        // ---------------------------------------------------------------- members

        /// <summary> The parent object this squad takes its members from (dragged in, or found by name). </summary>
        public Transform MembersParent
        {
            get
            {
                if (membersParent != null) return membersParent;
                string[] names = side switch
                {
                    SquadSide.Player => new[] { "Player Squad" },
                    SquadSide.Allied => new[] { "Ally Squad", "Allied Squad" },
                    SquadSide.Neutral => new[] { "Neutral Squad" },
                    _ => new[] { "Hostile Squad" },
                };
                if (!gameObject.scene.IsValid()) return null;
                foreach (var n in names)
                    foreach (var root in gameObject.scene.GetRootGameObjects())
                    {
                        var t = root.name == n ? root.transform : FindChild(root.transform, n);
                        if (t != null && t.GetComponent<SquadManager>() == null && t.GetComponentInChildren<MAnimal>(true) != null) return t;
                    }
                return null;
            }
        }

        private static Transform FindChild(Transform t, string n) { foreach (Transform c in t) { if (c.name == n) return c; var f = FindChild(c, n); if (f != null) return f; } return null; }

        /// <summary> Members = the characters under the members parent, top to bottom (keeps anyone already listed that is not under it). </summary>
        [Tooltip("2026-11-21: Members = exactly the characters under Members Parent (hierarchy order), kept in sync automatically in the " +
                 "editor and at runtime. Off = also keep members added by hand that are not under the parent (old behaviour).")]
        public bool membersFromParentOnly = true;

        /// <summary> Fills Members from Members Parent. Returns true if the list changed. </summary>
        public bool FillFromParent()
        {
            var parent = MembersParent; if (parent == null) return false;
            var found = new List<MAnimal>();
            foreach (var m in parent.GetComponentsInChildren<MAnimal>(true)) if (!found.Contains(m) && IsSquadCapable(m)) found.Add(m);
            if (!membersFromParentOnly)
                foreach (var m in members) if (m != null && !found.Contains(m)) found.Add(m);
            bool changed = found.Count != members.Count;
            if (!changed) for (int i = 0; i < found.Count; i++) if (found[i] != members[i]) { changed = true; break; }
            if (changed) members = found;
            return changed;
        }

        private int parentSignature = -1; private float nextParentCheck;
        /// <summary> Runtime: characters dropped under (or moved out of) Members Parent join / leave the squad. </summary>
        private void SyncMembersFromParent()
        {
            if (Time.time < nextParentCheck) return;
            nextParentCheck = Time.time + 1f;
            var parent = MembersParent; if (parent == null) return;
            int sig = parent.GetComponentsInChildren<Transform>(true).Length;
            if (sig == parentSignature) return;
            parentSignature = sig;
            var before = new List<MAnimal>(members);
            if (!FillFromParent()) return;
            foreach (var m in members)
                if (m != null && !before.Contains(m)) { Prepare(m); if (!(side == SquadSide.Player && m == Leader)) SetAI(m, true); }
            if (side == SquadSide.Player && Leader == null && members.Count > 0) MakePlayer(members[0]);
        }

        private void OnValidate() { if (membersParent != null) FillFromParent(); }

        /// <summary> A humanoid Malbers character that is not an infected. </summary>
        private static bool IsSquadCapable(MAnimal m)
        {
            if (m == null || m.GetComponentInParent<InfectedBehavior>() != null || m.GetComponentInChildren<InfectedBehavior>() != null) return false;
            var anim = m.GetComponentInChildren<Animator>();
            return anim != null && anim.isHuman;
        }

        private void Start()
        {
            FillFromParent();
            if (side == SquadSide.Player && autoCollect)
            {
                var taken = new HashSet<MAnimal>();
                foreach (var s in All) if (s != this) foreach (var m in s.members) if (m != null) taken.Add(m);
                foreach (var m in FindObjectsByType<MAnimal>())
                    if (!taken.Contains(m) && !members.Contains(m) && IsSquadCapable(m)) members.Add(m);
            }
            members.RemoveAll(m => m == null);
            foreach (var m in members) Prepare(m);

            if (side == SquadSide.Player)
            {
                if (startLeader != null && !members.Contains(startLeader)) members.Insert(0, startLeader);
                // Start Leader wins, else the first member (hierarchy order). Malbers' Is Player can't tell us: every copy of Fran has
                // it ticked and each one that wakes up unticks the one before, so whoever is left ticked is random.
                MAnimal lead = startLeader;
                if (lead == null && members.Count > 0) lead = members[0];
                if (lead != null) MakePlayer(lead);
            }
            else
            {
                Leader = members.Count > 0 ? members[0] : null;
                foreach (var m in members) SetAI(m, true);
            }
        }

        /// <summary> Brain + Malbers AI for a member (added at runtime if the character has none). </summary>
        private Brain Prepare(MAnimal m)
        {
            if (brains.TryGetValue(m, out var b)) return b;
            b = new Brain { home = m.transform.position };
            b.weapons = m.GetComponentInChildren<MWeaponManager>(true);
            b.vision = m.GetComponentInChildren<ParadiZe.AI.Vision.VisionCone>(true);
            b.gunner = m.GetComponentInChildren<ParadiZe.Combat.AIGunner>(true);
            if (b.gunner == null && aiShootGuns && b.weapons != null) b.gunner = m.gameObject.AddComponent<ParadiZe.Combat.AIGunner>();
            b.ai = m.GetComponentInChildren<MAnimalAIControl>(true);
            if (b.ai == null)
            {
                // the agent must be on a child (Malbers rule); add it first so MAnimalAIControl finds it in Awake
                var agentGO = new GameObject("Squad AI Agent");
                agentGO.transform.SetParent(m.transform, false);
                var agent = agentGO.AddComponent<NavMeshAgent>();
                agent.radius = 0.35f; agent.height = 1.8f; agent.baseOffset = 0f;
                agent.updatePosition = false; agent.updateRotation = false;
                b.ai = m.gameObject.AddComponent<MAnimalAIControl>();
                if (b.ai.StopAgentOn == null) b.ai.StopAgentOn = new List<StateID>();
                b.ai.EnableInputAIOff = false;
                b.ai.enabled = false;
            }
            // (2026-11-21) switching the Malbers AI off must not touch the input links: it re-enabled them on AI members
            // ("Player Input is Disabled ... Disabling MInputLink") and could break the leader's input connection. SetAI handles inputs.
            if (b.ai != null) b.ai.EnableInputAIOff = false;
            RootMotionStrafeOnly(m);
            brains[m] = b;
            return b;
        }

        // ---------------------------------------------------------------- player control

        /// <summary> Turn a member into AI (true) or hand it the controls (false). </summary>
        /// <summary> 2026-11-21 (Sean): move a member to the squad of another side (e.g. a Neutral turns Hostile, or joins the player as Allied).
        /// It is moved under that squad's folder (so the auto-fill keeps it there), gets that side's layer, and leaves this squad. </summary>
        public bool MoveMemberTo(MAnimal m, SquadSide to)
        {
            if (m == null || !members.Contains(m) || to == side) return false;
            SquadManager target = null; foreach (var s in All) if (s != null && s.side == to && !s.IsDisbanded) { target = s; break; }
            if (target == null) { Debug.LogWarning("[SquadManager] No " + to + " squad manager in the scene.", this); return false; }
            members.Remove(m); brains.Remove(m);
            var parent = target.MembersParent; if (parent != null) m.transform.SetParent(parent, true);
            if (!target.members.Contains(m)) target.members.Add(m);
            target.Prepare(m);
            if (to == SquadSide.Player && target.Leader == null) target.MakePlayer(m); else target.SetAI(m, true);
            if (Leader == m) Leader = null;
            Debug.Log("[SquadManager] " + m.name + " moved from " + squadName + " to " + target.squadName, m);
            return true;
        }
        /// <summary> Every member of this squad turns against the player (moves to the Hostile squad). </summary>
        public void TurnHostile() { foreach (var m in members.ToArray()) MoveMemberTo(m, SquadSide.Hostile); }
        /// <summary> Every member of this squad joins the player's side (moves to the Allied squad). </summary>
        public void JoinPlayerSide() { foreach (var m in members.ToArray()) MoveMemberTo(m, SquadSide.Allied); }

        /// <summary> Hand this member back to AI (its squad layer / tag). Used by the one-Player rule (PlayerFocus). </summary>
        public void MakeAI(MAnimal m) { if (m != null && members.Contains(m)) SetAI(m, true); }

        private void SetAI(MAnimal m, bool ai)
        {
            var b = Prepare(m);
            var pis = m.GetComponentsInChildren<PlayerInput>(true);
            var links = m.GetComponentsInChildren<MInputLink>(true);
            if (ai)
            {
                if (MAnimal.MainAnimal == m) m.DisableMainPlayer();
                m.isPlayer.Value = false;
                foreach (var pi in pis) pi.enabled = false;
                foreach (var l in links) l.enabled = false;
                var poiAI = m.GetComponent<ParadiZe.Combat.PlayerOnlyInputs>(); if (poiAI != null) poiAI.SetPlayer(false);   // player-only input scripts off
                if (b.ai != null && !b.ai.enabled) b.ai.enabled = true;
                SetLayerAndTag(m, side == SquadSide.Player ? "SquadMember" : side == SquadSide.Allied ? "Ally" : side == SquadSide.Neutral ? "Neutral" : "Hostile", "CompanionAI");
            }
            else
            {
                if (b.ai != null && b.ai.enabled) { b.ai.ClearTarget(); b.ai.enabled = false; }
                b.chasing = null; b.target = null;
                if (b.gunner != null) b.gunner.Disengage();
                m.Sprint = false;
                foreach (var pi in pis) pi.enabled = true;
                foreach (var l in links) l.enabled = true;
                var poi = m.GetComponent<ParadiZe.Combat.PlayerOnlyInputs>(); if (poi != null) poi.SetPlayer(true);   // player-only input scripts on
                if (Gamepad.current != null)
                    foreach (var pi in pis) if (pi != null && pi.enabled && pi.actions != null)
                        pi.SwitchCurrentControlScheme("Gamepad", Gamepad.current);
                if (b.attackHeld && b.weapons != null) { b.weapons.MainAttackReleased(); b.attackHeld = false; }
                if (b.pushing) { m.ExternalForce = Vector3.zero; b.pushing = false; }
                m.SetMainPlayer();
                SetLayerAndTag(m, "Player", "Player");
            }
        }

        private static void SetLayerAndTag(MAnimal m, string layer, string tag)
        {
            int l = LayerMask.NameToLayer(layer);
            if (l >= 0)
            {
                int old = m.gameObject.layer;
                foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (t.gameObject.layer == old) t.gameObject.layer = l;   // root + parts on the root's layer
            }
            try { m.gameObject.tag = tag; } catch (UnityException) { }
        }

        private void MakePlayer(MAnimal m)
        {
            // the ONE place control changes hands: everyone else to AI first, then the new leader on
            foreach (var o in members) if (o != null && o != m) SetAI(o, true);
            foreach (var s in All) if (s != this) foreach (var o in s.members) if (o != null && o.isPlayer.Value) s.SetAI(o, true);
            SetAI(m, false);
            Leader = m;
            if (side == SquadSide.Player && members.IndexOf(m) > 0) { members.Remove(m); members.Insert(0, m); }   // the leader always sits at the top
            foreach (var kv in brains) kv.Value.nextLooseRoll = 0f;   // new leader: everyone picks a new spot
            var cam = GameCamera.Main; if (cam != null) cam.Target = m.transform;
            if (SquadCommandMenu.Instance != null) SquadCommandMenu.Instance.PlayerChanged(m);
            PlayerChanged?.Invoke(m);
        }

        /// <summary> Select: the top living squad member (first after the leader) becomes the player (Player layer + inputs, camera
        /// follows); the old leader goes to the bottom of the list and everyone else moves up one place. </summary>
        public MAnimal SwitchNext()
        {
            if (members.Count == 0 || Time.frameCount == lastSwitchFrame) return null;
            lastSwitchFrame = Time.frameCount;
            var old = Leader;
            foreach (var m in members)
            {
                if (m == null || m == old) continue;
                if (IsDead(m) || !m.isActiveAndEnabled) { Debug.Log("[SquadManager] Switch skipped " + m.name + ": " + (!m.isActiveAndEnabled ? "object or MAnimal is off" : "dead"), m); continue; }
                members.Remove(m); members.Insert(0, m);
                if (old != null) { members.Remove(old); members.Add(old); }
                MakePlayer(m);
                Debug.Log("[SquadManager] Switched to " + m.name + ". Order: " + string.Join(", ", members.ConvertAll(x => x != null ? x.name : "-")), m);
                return m;
            }
            return null;
        }

        // ---------------------------------------------------------------- squad state hooks (2026-11-21)
        public bool IsBrokenUp { get; private set; }
        public bool IsSurrendered { get; private set; }
        public bool IsDisbanded { get; private set; }
        /// <summary> Members when the squad disbanded (for the Faction system). </summary>
        public readonly List<MAnimal> formerMembers = new List<MAnimal>();
        /// <summary> Squad bonuses (leader perks, suppression / covering fire, formation) apply only while this is true. </summary>
        public bool SquadBonusesActive => !IsBrokenUp && !IsSurrendered && !IsDisbanded;
        public static event System.Action<SquadManager> SquadBrokenUp, SquadRegrouped, SquadSurrendered, SquadReleased, SquadDisbanded;
        public const string PrisonerLayer = "Prisoners";
        private readonly Dictionary<MAnimal, (int layer, string tag)> preSurrender = new Dictionary<MAnimal, (int, string)>();

        /// <summary> The squad this character is in (null = none). </summary>
        public static SquadManager Of(MAnimal m) { foreach (var s in All) if (s != null && s.Has(m)) return s; return null; }
        /// <summary> For Momentum / perks: does this character get squad bonuses right now? (No squad = no squad bonuses.) </summary>
        public static bool BonusesActive(MAnimal m) { var s = Of(m); return s != null && s.SquadBonusesActive; }

        /// <summary> Split the squad up: each member fends for itself where it stands. </summary>
        public void BreakupSquad()
        {
            if (IsBrokenUp || IsDisbanded) return;
            IsBrokenUp = breakupSquad = true;
            foreach (var kv in brains) if (kv.Key != null) { kv.Value.home = kv.Key.transform.position; kv.Value.hasHold = false; }
            Order = SquadOrder.Follow;
            Announce("Squad broken up"); onBreakup.Invoke(); SquadBrokenUp?.Invoke(this);
        }

        /// <summary> Undo Breakup Squad. </summary>
        public void RegroupSquad()
        {
            if (!IsBrokenUp) return;
            IsBrokenUp = breakupSquad = false;
            Announce("Squad regrouped"); onRegroup.Invoke(); SquadRegrouped?.Invoke(this);
        }

        /// <summary> Everyone puts weapons away, stops and goes to the Prisoners layer (old layer / tag kept for ReleaseSurrender). </summary>
        public void SurrenderSquad()
        {
            if (IsSurrendered) return;
            IsSurrendered = squadSurrendered = true;
            int pl = LayerMask.NameToLayer(PrisonerLayer);
            if (pl < 0) Debug.LogWarning("[SquadManager] No '" + PrisonerLayer + "' layer: add it in Tags and Layers.", this);
            foreach (var m in members)
            {
                if (m == null) continue;
                var w = m.GetComponentInChildren<MWeaponManager>();
                if (w != null) { w.Aim_Set(false); w.Store_Weapon(); }
                if (brains.TryGetValue(m, out var b)) { if (b.gunner != null && b.gunner.Engaged) b.gunner.Disengage(); if (b.ai != null) Stop(m, b); b.target = b.chasing = null; }
                if (!preSurrender.ContainsKey(m)) preSurrender[m] = (m.gameObject.layer, m.gameObject.tag);
                if (pl >= 0) SetLayerAndTag(m, PrisonerLayer, m.gameObject.tag);
            }
            Announce("Squad surrendered"); onSurrender.Invoke(); SquadSurrendered?.Invoke(this);
        }

        /// <summary> Undo Squad Surrendered: layers / tags back as they were. </summary>
        public void ReleaseSurrender()
        {
            if (!IsSurrendered) return;
            IsSurrendered = squadSurrendered = false;
            foreach (var kv in preSurrender)
            {
                var m = kv.Key; if (m == null) continue;
                SetLayerAndTag(m, LayerMask.LayerToName(kv.Value.layer), kv.Value.tag);
            }
            preSurrender.Clear();
            Announce("Squad released"); onRelease.Invoke(); SquadReleased?.Invoke(this);
        }

        /// <summary> Members abandon the leader and leave the squad (kept in formerMembers). The player keeps their character. </summary>
        public void DisbandSquad()
        {
            if (IsDisbanded) return;
            IsDisbanded = disbandSquad = true;
            formerMembers.Clear(); formerMembers.AddRange(members);
            foreach (var m in members)
                if (m != null && brains.TryGetValue(m, out var b) && b.ai != null && !m.isPlayer.Value) { Stop(m, b); b.target = b.chasing = null; }
            members.Clear();
            Announce("Squad disbanded"); onDisband.Invoke(); SquadDisbanded?.Invoke(this);
        }

        /// <summary> Inspector ticks in Play mode call the hooks. </summary>
        private void SyncStateToggles()
        {
            if (breakupSquad != IsBrokenUp) { if (breakupSquad) BreakupSquad(); else RegroupSquad(); }
            if (squadSurrendered != IsSurrendered) { if (squadSurrendered) SurrenderSquad(); else ReleaseSurrender(); }
            if (disbandSquad && !IsDisbanded) DisbandSquad();
            else if (!disbandSquad && IsDisbanded) disbandSquad = true;   // one-way
        }

        /// <summary> Raised when a non-player squad has no living members left (the squad is then destroyed). </summary>
        public static event System.Action<SquadManager> SquadDestroyed;
        private bool hadMembers;

        /// <summary> 2026-11-21 (Sean): non-player squads are never led by the player. When their leader is down or dead, the first
        /// living member in the list (not down) leads. No one left = the squad is destroyed (this manager's object, at runtime only).
        /// Returns false once destroyed. </summary>
        private bool UpdateNpcLeader()
        {
            if (members.Count > 0) hadMembers = true;
            if (Leader != null && !IsDead(Leader) && !IsDown(Leader) && members.Contains(Leader)) return true;
            MAnimal next = null, downed = null;
            foreach (var m in members)
            {
                if (m == null || IsDead(m)) continue;
                if (IsDown(m)) { if (downed == null) downed = m; continue; }
                next = m; break;
            }
            if (next == null) next = downed;   // only knocked-down members left: the first of them leads until someone is up
            if (next != null) { Leader = next; return true; }
            if (!hadMembers || members.Count == 0) { Leader = null; return true; }   // empty (never filled, or everyone moved to another squad): not destroyed
            Leader = null;
            Debug.Log("[SquadManager] " + squadName + " (" + side + ") has no living members: squad destroyed.", this);
            SquadDestroyed?.Invoke(this);
            Destroy(gameObject);
            return false;
        }

        private void Reset() { sightBlockers = ParadiZe.AI.Vision.LineOfSight.SightBlockers(); }

        /// <summary> Hand control to this member from outside (kept from ZTopia for a future travel system). </summary>
        public void TakeControl(MAnimal m) { if (m == null || side != SquadSide.Player) return;   // the player never leads other squads
            if (!members.Contains(m)) { members.Insert(0, m); Prepare(m); } MakePlayer(m); }

        /// <summary> Characters that arrived from elsewhere join this squad (front of the list) and 'leader' is played. </summary>
        public void AdoptMembers(IList<MAnimal> arrived, MAnimal leader)
        {
            if (arrived == null) return;
            for (int i = arrived.Count - 1; i >= 0; i--)
            {
                var m = arrived[i]; if (m == null) continue;
                foreach (var s in All) if (s != this) s.members.Remove(m);
                members.Remove(m); members.Insert(0, m); Prepare(m);
            }
            members.RemoveAll(m => m == null);
            if (leader != null) TakeControl(leader);
        }

        private void OnSwitchPressed() { if (side == SquadSide.Player) SwitchNext(); }

        private void BindSwitch()
        {
            var pi = Leader != null ? Leader.GetComponentInChildren<PlayerInput>() : null;
            if (pi == boundInput) return;
            boundInput = pi;
            switchA = pi != null && pi.actions != null ? pi.actions.FindAction("SwitchSquadMember", false) : null;
        }

        // ---------------------------------------------------------------- health

        public static bool IsDead(MAnimal m)
        {
            if (m == null) return true;
            if (m.ActiveStateID != null && m.ActiveStateID.ID == StateEnum.Death) return true;
            return HealthFraction(m) <= 0f;
        }

        /// <summary> Health stat value / max (1 when there is no Health stat). </summary>
        public static float HealthFraction(MAnimal m)
        {
            var stats = m != null ? m.GetComponent<Stats>() : null;
            if (stats != null && stats.stats != null)
                foreach (var s in stats.stats)
                    if (s != null && s.ID != null && s.ID.name == "Health") return s.MaxValue > 0f ? s.Value / s.MaxValue : (s.Value > 0f ? 1f : 0f);
            return 1f;
        }

        /// <summary> Knocked down = playing the Knock Back mode (Malbers ID 10). </summary>
        private static bool IsDown(MAnimal m) => m != null && m.IsPlayingMode && m.ActiveModeID == 10;

        // ---------------------------------------------------------------- orders

        private void OnOrderPressed(string action)
        {
            if (side != SquadSide.Player) return;
            switch (action)
            {
                case "EngageHold": HoldFire = !HoldFire; Announce(HoldFire ? "Hold Fire" : "Engage"); break;
                case "ToggleStealth": SetStealth(!Stealth); Announce(Stealth ? "Stealth on" : "Stealth off"); break;
                case "SpreadRegroup": Spread = !Spread; Announce(Spread ? "Spread Out" : "Regroup"); break;
                case "Advance": Give(SquadOrder.Advance); break;
                case "HoldPosition": Give(Order == SquadOrder.HoldPosition ? SquadOrder.Follow : SquadOrder.HoldPosition); break;
                case "Hide": Give(SquadOrder.Hide); break;
                case "Retreat": Give(SquadOrder.Retreat); break;
                case "TakeCover": Give(SquadOrder.TakeCover); break;
                case "Flank": Give(SquadOrder.Flank); break;
                case "Charge": Give(SquadOrder.Charge); break;
                case "Ambush": Give(SquadOrder.Ambush); break;
                default: Debug.Log("[SquadManager] no order for '" + action + "'"); break;
            }
        }

        /// <summary> Give the player squad an order (also callable from code / UI). </summary>
        public void Give(SquadOrder o)
        {
            Order = o;
            orderUntil = o == SquadOrder.Retreat ? Time.time + retreatSeconds : 0f;
            flankTarget = null;
            foreach (var kv in brains) { kv.Value.hasHold = false; kv.Value.lastGoal = new Vector3(9999f, 9999f, 9999f); }
            if (o == SquadOrder.Flank)
            {
                flankTarget = Leader != null ? NearestEnemy(Leader, Leader.transform.position, chargeRange) : null;
                if (flankTarget == null) { Order = SquadOrder.Follow; Announce("Flank: no enemy in sight"); return; }
            }
            if (o == SquadOrder.Hide || o == SquadOrder.Ambush) SetStealth(true);
            Announce(Nice(o));
        }

        private static string Nice(SquadOrder o) => o switch
        {
            SquadOrder.HoldPosition => "Hold Position",
            SquadOrder.TakeCover => "Take Cover",
            _ => o.ToString(),
        };

        private void SetStealth(bool on)
        {
            Stealth = on;
            foreach (var m in members) if (m != null && m != Leader && !IsDead(m)) SetCrouch(m, on);
        }

        private static void SetCrouch(MAnimal m, bool on)
        {
            if (on) { foreach (var s in m.Stances) if (s != null && s.ID != null && s.ID.name == "Crouch") { m.Stance_Set(s.ID); return; } }
            else if (m.ActiveStance != null && m.ActiveStance.ID != null && m.ActiveStance.ID.name == "Crouch") m.Stance_Reset();
        }

        private void Announce(string what)
        {
            toast = what; toastUntil = Time.unscaledTime + 2f;
            Debug.Log("[SquadManager] " + squadName + ": " + what);
            OrderChanged?.Invoke(this, what);
        }

        // ---------------------------------------------------------------- update

        private void Update()
        {
            SyncStateToggles();
            if (IsDisbanded) return;
            SyncMembersFromParent();
            if (side == SquadSide.Player)
            {
                if (Leader == null || (!Leader.isPlayer.Value && MAnimal.MainAnimal != null && members.Contains(MAnimal.MainAnimal))) { if (MAnimal.MainAnimal != null) Leader = MAnimal.MainAnimal; }
                BindSwitch();
                if (!SquadCommandMenu.IsOpen)
                {
                    bool key = switchKey != Key.None && Keyboard.current != null && Keyboard.current[switchKey].wasPressedThisFrame;
                    if (key || (switchA != null && switchA.enabled && switchA.WasPressedThisFrame())) SwitchNext();
                }
                if (Leader != null && Time.frameCount != lastSwitchFrame && (IsDead(Leader) || (switchWhenLeaderDown && IsDown(Leader)))) SwitchNext();
                LeaderInputWatchdog();
                if (Order == SquadOrder.Retreat && Time.time > orderUntil) { Order = SquadOrder.Follow; Announce("Follow"); }
            }
            else if (!UpdateNpcLeader()) return;
            if (Time.timeScale <= 0f) return;
            RefreshInfected();

            int slot = 0;
            followerCount = 0;
            foreach (var m in members) if (m != null && m != Leader && !IsDead(m)) followerCount++;
            foreach (var m in members)
            {
                if (m == null || m == Leader && side == SquadSide.Player) continue;
                if (!m.isActiveAndEnabled || m.isPlayer.Value) continue;
                var b = Prepare(m);
                if (IsDead(m)) { if (b.ai != null && b.ai.enabled) b.ai.enabled = false; b.doing = "Dead"; continue; }
                if (b.ai != null && !b.ai.enabled) b.ai.enabled = true;
                int mySlot = slot++;
                Separate(m, b);
                if (side == SquadSide.Player && drawWithLeader && !IsBrokenUp && !IsSurrendered) SyncWeapon(m, b);
                if (b.attackHeld && Time.time >= b.releaseAttackAt) { if (b.weapons != null) b.weapons.MainAttackReleased(); b.attackHeld = false; }
                // swings need the frame rate; thinking (targets, paths) runs ~5 times a second
                if (b.chasing != null) TrySwing(m, b);
                if (Time.time < b.nextThink) continue;
                b.nextThink = Time.time + 0.2f + Random.value * 0.05f;
                Think(m, b, mySlot);
            }
        }

        // ---------------------------------------------------------------- AI

        private void Think(MAnimal m, Brain b, int slot)
        {
            if (IsSurrendered) { b.doing = "Surrendered"; Stop(m, b); return; }
            bool asSquad = side == SquadSide.Player && !IsBrokenUp;   // broken up: no orders / following, fend for itself where it stands
            Vector3 anchor = asSquad && Leader != null ? Leader.transform.position : b.home;
            float range = side == SquadSide.Hostile ? engageRange * 1.5f : engageRange;
            Vector3 pos = m.transform.position;

            // ---- pick a fight
            Transform t = null;
            bool gun = aiShootGuns && b.gunner != null && b.gunner.CanShoot;
            bool defendOnly = asSquad && (HoldFire || Order == SquadOrder.Retreat || Order == SquadOrder.Hide || Order == SquadOrder.Ambush || (Order == SquadOrder.TakeCover && !gun));   // in cover: only fight what reaches them (guns shoot from cover)
            if (asSquad && Order == SquadOrder.Charge) t = NearestEnemy(m, pos, chargeRange);
            else if (asSquad && Order == SquadOrder.Flank && flankTarget != null && IsEnemyAlive(flankTarget))
            {
                if (Flat(flankTarget.position - pos).magnitude < 3f) t = flankTarget;
            }
            else if (asSquad && Order == SquadOrder.Ambush)
            {
                // spring the ambush once anything comes close to any member
                foreach (var o in members)
                    if (o != null && !IsDead(o) && NearestEnemy(o, o.transform.position, ambushRange, true) != null) { Order = SquadOrder.Charge; SetStealth(false); Announce("Ambush sprung"); t = NearestEnemy(m, pos, chargeRange); break; }
            }
            if (t == null)
            {
                t = defendOnly ? NearestEnemy(m, pos, selfDefenceRange, true) : NearestEnemy(m, anchor, range + (side == SquadSide.Player ? 0f : guardRadius));
                if (t == null && !defendOnly) t = NearestEnemy(m, pos, selfDefenceRange, true);
                if (t == null && !defendOnly)
                    foreach (var o in members)   // a squad mate under attack comes first
                    {
                        if (o == null || o == m || IsDead(o)) continue;
                        var e = NearestEnemy(o, o.transform.position, 1.6f, true);
                        if (e != null && Flat(e.position - pos).magnitude <= range) { t = e; break; }
                    }
            }

            if (t != null)
            {
                // badly hurt with the enemy close: fall back toward the leader / home
                float d = Flat(t.position - pos).magnitude;
                if (HealthFraction(m) < fallBackHealth && d < 3f && Order != SquadOrder.Charge)
                {
                    Vector3 away = Flat(pos - t.position).normalized * 6f + Flat(anchor - pos).normalized * 3f;
                    b.doing = "Falling back (hurt)";
                    MoveTo(m, b, pos + away, true);
                    return;
                }
                b.target = t;
                bool mayHit = !screenRange || side == SquadSide.Player || side == SquadSide.Allied || ParadiZe.CameraSystem.ScreenRange.CanBeTargeted(t.position);
                if (!mayHit)
                {   // enemy chasing a target off the player's screen: close in, no attacks yet
                    if (b.gunner != null && b.gunner.Engaged) b.gunner.Disengage();
                    if (b.chasing != t) { b.chasing = t; b.ai.SetTarget(t, true); b.lastGoal = new Vector3(9999f, 9999f, 9999f); }
                    b.doing = "Stalking " + t.name + " (off screen)";
                    return;
                }
                // (2026-11-21 Sean) pick gun or melee for this fight and draw it, whatever the leader holds
                bool useGun = WantsGun(m, b, t);
                if (drawForFights) EquipFor(b, useGun);
                if (useGun && TryShoot(m, b, t)) return;   // gun out: aim + shoot / cover (AI Gunner) instead of closing to punch
                if (b.gunner != null && b.gunner.Engaged) b.gunner.Disengage();
                if (b.chasing != t) { b.chasing = t; b.ai.SetTarget(t, true); b.lastGoal = new Vector3(9999f, 9999f, 9999f); }
                m.Sprint = d > sprintBeyond || Order == SquadOrder.Charge;
                b.doing = (d > attackReach ? "Closing on " : "Fighting ") + t.name;
                return;
            }
            if (b.chasing != null) { b.chasing = null; b.target = null; b.ai.ClearTarget(); }
            if (b.gunner != null && b.gunner.Engaged) b.gunner.Disengage();

            // ---- non-player squads: hold their ground
            if (!asSquad)
            {
                b.doing = "Holding ground";
                if (Flat(b.home - pos).magnitude > 1.5f) MoveTo(m, b, b.home, false); else Stop(m, b);
                return;
            }
            if (Leader == null) { Stop(m, b); return; }

            // ---- player squad orders
            float spreadK = Spread ? spreadMultiplier : 1f;
            if (Stealth && (m.ActiveStance == null || m.ActiveStance.ID == null || m.ActiveStance.ID.name != "Crouch")) SetCrouch(m, true);
            switch (Order)
            {
                case SquadOrder.HoldPosition:
                case SquadOrder.Ambush:
                    if (!b.hasHold) { b.holdPoint = pos; b.hasHold = true; }
                    b.doing = Order == SquadOrder.Ambush ? "Lying in wait" : "Holding position";
                    if (Flat(b.holdPoint - pos).magnitude > 1f) MoveTo(m, b, b.holdPoint, false); else Stop(m, b);
                    return;
                case SquadOrder.Advance:
                    if (!b.hasHold) { b.holdPoint = FormationSpot(slot, Leader.transform.position + Leader.transform.forward * advanceDistance, Leader.transform, spreadK); b.hasHold = true; }
                    b.doing = "Advancing";
                    if (Flat(b.holdPoint - pos).magnitude > 1f) MoveTo(m, b, b.holdPoint, false); else { b.doing = "Holding (advanced)"; Stop(m, b); }
                    return;
                case SquadOrder.Hide:
                case SquadOrder.TakeCover:
                    if (!b.hasHold) { b.holdPoint = FindCover(m, slot); b.hasHold = true; }
                    b.doing = Order == SquadOrder.Hide ? "Hiding" : "In cover";
                    if (Flat(b.holdPoint - pos).magnitude > 0.8f) { b.doing = "Going to cover"; MoveTo(m, b, b.holdPoint, true); } else Stop(m, b);
                    return;
                case SquadOrder.Flank:
                    if (flankTarget == null || !IsEnemyAlive(flankTarget)) { Order = SquadOrder.Follow; Announce("Flank done"); break; }
                    {
                        Vector3 toEnemy = Flat(flankTarget.position - Leader.transform.position).normalized;
                        if (toEnemy.sqrMagnitude < 0.01f) toEnemy = Leader.transform.forward;
                        Vector3 sideDir = Vector3.Cross(Vector3.up, toEnemy) * (slot % 2 == 0 ? 1f : -1f);
                        Vector3 spot = flankTarget.position + sideDir * flankOffset - toEnemy * 1.5f;
                        if (ParadiZe.Combat.Advantage.MomentumBalance.Get().squadFlankExposesBack)   // Momentum Stage 4: go for its back by its facing
                            spot = ParadiZe.Combat.Advantage.MomentumAI.FlankSpot(flankTarget, slot, flankOffset);
                        b.doing = "Flanking " + flankTarget.name + (slot % 2 == 0 ? " (right)" : " (left)");
                        if (Flat(spot - pos).magnitude > 1.5f) MoveTo(m, b, spot, true);
                        else { b.chasing = flankTarget; b.ai.SetTarget(flankTarget, true); }
                    }
                    return;
                case SquadOrder.Charge:
                    Order = SquadOrder.Follow; Announce("Charge over: no enemies"); break;   // nothing left to charge
            }

            // follow the leader in formation (Retreat = the same, tight, running, no fighting)
            // Experienced Leader (trait) = formation; otherwise a loose random spot around the leader
            bool formation = Order == SquadOrder.Retreat || UseFormation;
            Vector3 front = Leader.transform.position;
            if (Order == SquadOrder.Retreat)
            {   // (2026-12-10) fall back past the leader, away from the nearest threat (no threat: just close in tight on the leader)
                var threat = NearestEnemy(Leader, front, engageRange);
                if (threat != null) { Vector3 away = Flat(front - threat.position).normalized; if (away.sqrMagnitude > 0.01f) front += away * retreatDistance; }
            }
            Vector3 goal = formation ? FormationSpot(slot, front, Leader.transform, Order == SquadOrder.Retreat ? 0.7f : spreadK)
                                     : LooseSpot(m, b, spreadK);
            float dist = Flat(goal - pos).magnitude;
            if (!Stealth) MatchLeaderStance(m);
            b.doing = Order == SquadOrder.Retreat ? "Retreating" : dist > 1.2f ? "Following " + Leader.name + (formation ? " (formation)" : " (loose)") : formation ? "In formation" : "Near leader";
            if (dist > 1.2f) MoveTo(m, b, goal, Order == SquadOrder.Retreat || dist > sprintBeyond || Leader.Sprint);
            else Stop(m, b);
        }

        // ---------------------------------------------------------------- leader input watchdog (2026-11-21)
        // Sean: "the leader freezes mid-step after infected die". Reproduced: the leader's MInputLink stays enabled but loses its
        // action callbacks (the Move action reads the stick, MAnimal gets 0) after other members' AI / PlayerInputs are switched.
        // Turning the link off and on reconnects it, so do that whenever the stick is pushed and the leader gets nothing.
        private float deadInputFor;
        private PlayerInput watchPI; private MAnimal watchFor;
        private void LeaderInputWatchdog()
        {
            var l = Leader;
            if (l == null || !l.isPlayer.Value || !l.enabled || Time.timeScale <= 0f || SquadCommandMenu.IsOpen || l.LockInput || l.LockMovement || l.InTimeline || IsDead(l))
            { deadInputFor = 0f; return; }
            if (watchFor != l) { watchFor = l; watchPI = l.GetComponentInChildren<PlayerInput>(); deadInputFor = 0f; }
            if (watchPI == null || !watchPI.enabled || watchPI.actions == null) return;
            FollowActiveDevice(watchPI);
            var move = watchPI.actions.FindAction("Move");
            if (move == null || !move.enabled || move.ReadValue<Vector2>().sqrMagnitude < 0.25f || l.RawInputAxis.sqrMagnitude > 0.01f) { deadInputFor = 0f; return; }
            deadInputFor += Time.unscaledDeltaTime;
            if (deadInputFor < 0.3f) return;
            deadInputFor = 0f;
            foreach (var link in l.GetComponentsInChildren<MInputLink>()) if (link.enabled) { link.enabled = false; link.enabled = true; }
            Debug.LogWarning("[SquadManager] " + l.name + ": stick pushed but no movement reached the character - reconnected its input link.", l);
        }

        /// <summary> (2026-11-22 Sean: "Fran was frozen at the start") At scene load every character's PlayerInput wakes up and they
        /// fight over devices ("Cannot find matching control scheme for BexModel"), so the leader can end up on Keyboard and Mouse
        /// and ignore the pad. Several PlayerInputs = no Unity auto-switch, so do it here: the device you actually touch wins. </summary>
        private static void FollowActiveDevice(PlayerInput pi)
        {
            var pad = Gamepad.current;
            if (pad != null && pad.enabled && !HasDev(pi, pad) && PadTouched(pad)) SwitchTo(pi, pad);
            var kb = Keyboard.current;
            if (kb != null && kb.enabled && !HasDev(pi, kb) && kb.anyKey.isPressed) SwitchTo(pi, kb, Mouse.current);
        }

        private static bool HasDev(PlayerInput pi, InputDevice d) { foreach (var x in pi.devices) if (x == d) return true; return false; }

        private static bool PadTouched(Gamepad p) =>
            p.leftStick.ReadValue().sqrMagnitude > 0.09f || p.rightStick.ReadValue().sqrMagnitude > 0.09f || p.leftTrigger.isPressed || p.rightTrigger.isPressed
            || p.buttonSouth.isPressed || p.buttonEast.isPressed || p.buttonWest.isPressed || p.buttonNorth.isPressed || p.leftShoulder.isPressed || p.rightShoulder.isPressed
            || p.dpad.ReadValue().sqrMagnitude > 0.09f || p.startButton.isPressed || p.selectButton.isPressed;

        private static void SwitchTo(PlayerInput pi, InputDevice main, InputDevice extra = null)
        {
            foreach (var scheme in pi.actions.controlSchemes)
            {
                if (!scheme.SupportsDevice(main)) continue;
                if (extra != null && extra.enabled && scheme.SupportsDevice(extra)) pi.SwitchCurrentControlScheme(scheme.name, main, extra); else pi.SwitchCurrentControlScheme(scheme.name, main);
                Debug.Log("[SquadManager] " + pi.name + " now uses " + scheme.name + " (" + main.displayName + ").", pi);
                return;
            }
        }

        // ---------------------------------------------------------------- gun or melee (2026-11-21, Sean)
        // Guns any time, but not only guns: far targets get shot as they come in; close fights roll gun / melee every few seconds.
        // Stealth = no gunfire. Low ammo (Ammo Stats) = melee unless outnumbered close in or badly hurt.

        private bool WantsGun(MAnimal m, Brain b, Transform t)
        {
            if (!aiShootGuns || b.gunner == null || !b.gunner.useGuns || b.weapons == null || !HasHolster(b.weapons, true)) return false;
            if (side != SquadSide.Player && !npcDrawGuns) return false;
            if (side == SquadSide.Player && Stealth) return false;
            var ammo = ParadiZe.Combat.AmmoStats.Of(m.transform);
            if (ammo != null && ammo.Current <= 0) return false;
            int close = CountEnemies(m, m.transform.position, ammo != null ? ammo.dangerRange : 6f);
            bool pressed = close >= (ammo != null ? ammo.outnumberedAt : 3) || HealthFraction(m) < (ammo != null ? ammo.desperateHealth : 0.3f);
            if (ammo != null && ammo.IsLow) return pressed;
            if (pressed) return true;
            if (t != null && Flat(t.position - m.transform.position).magnitude > shootApproachingBeyond) return true;
            if (Time.time >= b.nextGunRoll) { b.nextGunRoll = Time.time + Random.Range(weaponRollEvery.x, weaponRollEvery.y); b.wantGun = Random.value < gunChance; }
            return b.wantGun;
        }

        private static bool HasHolster(MWeaponManager w, bool gun)
        {
            if (w.holsters == null) return false;
            foreach (var h in w.holsters)
                if (h != null && h.ID != null && h.Weapon != null && (gun ? h.Weapon is MalbersAnimations.Weapons.MShootable : h.Weapon is MalbersAnimations.Weapons.MMelee)) return true;
            return false;
        }

        /// <summary> Draw a gun (true) or a melee weapon (false); no melee weapon = put the gun away and fight unarmed. </summary>
        private void EquipFor(Brain b, bool gun)
        {
            var w = b.weapons;
            if (w == null || Time.time < b.nextWeaponTry) return;
            if (w.WeaponAction != MalbersAnimations.Weapons.Weapon_Action.Idle && w.WeaponAction != MalbersAnimations.Weapons.Weapon_Action.None) return;
            bool haveGun = w.CombatMode && w.Weapon is MalbersAnimations.Weapons.MShootable;
            bool haveMelee = w.CombatMode && w.Weapon is MalbersAnimations.Weapons.MMelee;
            if (gun ? haveGun : haveMelee) return;
            b.nextWeaponTry = Time.time + 1f;
            if (w.holsters != null)
                foreach (var h in w.holsters)
                    if (h != null && h.ID != null && h.Weapon != null && (gun ? h.Weapon is MalbersAnimations.Weapons.MShootable : h.Weapon is MalbersAnimations.Weapons.MMelee))
                    { if (w.Aim) w.Aim_Set(false); w.Holster_Equip(h.ID); return; }
            if (!gun && haveGun) { w.Aim_Set(false); w.Store_Weapon(); }
        }

        private int CountEnemies(MAnimal me, Vector3 around, float range)
        {
            int n = 0; float r2 = range * range;
            foreach (var ib in infected)
                if (ib != null && !ib.IsDead && !ib.IsCorpse && ib.isActiveAndEnabled && Flat(ib.transform.position - around).sqrMagnitude < r2) n++;
            foreach (var s in All)
            {
                if (s == this || !HostileTo(s.side)) continue;
                foreach (var o in s.members) if (o != null && o != me && !IsDead(o) && Flat(o.transform.position - around).sqrMagnitude < r2) n++;
            }
            return n;
        }

        /// <summary> (2026-11-20) Fight 't' with a gun through the AI Gunner. False = no usable gun (melee as before). </summary>
        private bool TryShoot(MAnimal m, Brain b, Transform t)
        {
            if (!aiShootGuns || b.gunner == null) return false;
            if (side != SquadSide.Player && npcDrawGuns && b.weapons != null && !b.weapons.CombatMode && Time.time >= b.nextWeaponTry)
            {   // NPC squads: draw a gun for the fight
                b.nextWeaponTry = Time.time + 1f;
                if (b.weapons.holsters != null)
                    foreach (var h in b.weapons.holsters)
                        if (h != null && h.ID != null && h.Weapon is MalbersAnimations.Weapons.MShootable) { b.weapons.Holster_Equip(h.ID); break; }
            }
            if (!b.gunner.CanShoot) return false;
            if (b.chasing != null) { b.chasing = null; b.ai.ClearTarget(); b.lastGoal = new Vector3(9999f, 9999f, 9999f); }
            bool orderedCover = side == SquadSide.Player && (Order == SquadOrder.TakeCover || Order == SquadOrder.Hide);
            var plan = b.gunner.Engage(t, orderedCover, out var goal, out var run);
            if (plan == ParadiZe.Combat.AIGunner.Plan.None) return false;
            if (plan == ParadiZe.Combat.AIGunner.Plan.MoveTo) MoveTo(m, b, goal, run); else Stop(m, b);
            b.doing = b.gunner.Doing;
            return true;
        }

        private void MatchLeaderStance(MAnimal m)
        {
            bool leaderCrouch = Leader.ActiveStance != null && Leader.ActiveStance.ID != null && Leader.ActiveStance.ID.name == "Crouch";
            bool meCrouch = m.ActiveStance != null && m.ActiveStance.ID != null && m.ActiveStance.ID.name == "Crouch";
            if (leaderCrouch != meCrouch) SetCrouch(m, leaderCrouch);   // sneak along with the leader
        }

        // ---------------------------------------------------------------- follow style / spacing / weapons / sight (2026-11-20)

        private MAnimal traitLeader; private bool traitExperienced;
        /// <summary> Followers walk in formation: Follow Style, or the leader has a Momentum trait with Experienced Leader ticked. </summary>
        public bool UseFormation
        {
            get
            {
                if (followStyle != FollowStyle.ByLeaderTrait) return followStyle == FollowStyle.AlwaysFormation;
                if (Leader != traitLeader)
                {
                    traitLeader = Leader; traitExperienced = false;
                    var mo = Leader != null ? Leader.GetComponentInChildren<ParadiZe.Combat.Advantage.Momentum>(true) : null;
                    if (mo != null && mo.traits != null) foreach (var t in mo.traits) if (t != null && t.experiencedLeader) traitExperienced = true;
                }
                return traitExperienced;
            }
        }

        /// <summary> Loose follow: a random spot mostly behind the leader (re-picked every 4-8 s), kept clear of the other followers' spots. </summary>
        private Vector3 LooseSpot(MAnimal m, Brain b, float k)
        {
            if (Time.time >= b.nextLooseRoll || b.looseOffset == Vector3.zero)
            {
                b.nextLooseRoll = Time.time + Random.Range(4f, 8f);
                for (int tries = 0; tries < 8; tries++)
                {
                    float ang = Random.Range(110f, 250f);   // degrees from the leader's facing: behind and to the sides
                    Vector3 off = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * Random.Range(looseDistance.x, looseDistance.y) * k;
                    bool clear = true;
                    foreach (var kv in brains) if (kv.Value != b && kv.Value.looseOffset != Vector3.zero && (kv.Value.looseOffset - off).magnitude < personalSpace * 1.3f) { clear = false; break; }
                    b.looseOffset = off;
                    if (clear) break;
                }
            }
            Vector3 fwd = Flat(Leader.transform.forward).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 p = Leader.transform.position + Quaternion.LookRotation(fwd) * b.looseOffset;
            return NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;
        }

        /// <summary> Step out of anyone's personal space (squad mates + leader) with a small Malbers external force. </summary>
        private void Separate(MAnimal m, Brain b)
        {
            Vector3 pos = m.transform.position, push = Vector3.zero;
            foreach (var o in members)
            {
                if (o == null || o == m || !o.isActiveAndEnabled || IsDead(o)) continue;
                Vector3 d = Flat(pos - o.transform.position); float mag = d.magnitude;
                if (mag >= personalSpace) continue;
                Vector3 dir = mag > 0.01f ? d / mag : Quaternion.Euler(0f, ((m.name.GetHashCode() & 0x7fff) % 360), 0f) * Vector3.forward;
                push += dir * (1f - mag / personalSpace) * (o == Leader ? 1.5f : 1f);   // give the leader extra room
            }
            // (2026-11-22 Sean: "they slide when aiming / shooting") no more external-force push: a standing member WALKS a short step
            // out of the way on the NavMesh, so the walk / aim-walk animations (root motion) move it and it can keep firing.
            if (b.pushing) { m.ExternalForce = Vector3.zero; b.pushing = false; }
            if (push.sqrMagnitude < 0.04f || m.IsPlayingMode || b.ai == null || !b.ai.enabled || Time.time < b.nextStepAside) return;
            if (b.lastGoal.x < 9000f) return;   // already walking somewhere: the path keeps them apart
            b.nextStepAside = Time.time + 1.2f;
            Vector3 spot = pos + push.normalized * (personalSpace * 0.8f + 0.4f);
            if (NavMesh.SamplePosition(spot, out var hit, 1f, NavMesh.AllAreas)) b.ai.SetDestination(hit.position, true);
        }

        /// <summary> (2026-11-22) Sean: all movement is root motion. Malbers "Strafe Speed" adds extra speed on top of the aim-walk
        /// root motion (Fran's Ground set: 1.6 / 3 m/s), so aiming characters slid. Zeroed on this character's instance at runtime
        /// (prefabs untouched). Tested: aim-walk 5.4 m/s with it (2.4 from the clip), 2.5 m/s without. </summary>
        private static void RootMotionStrafeOnly(MAnimal m)
        {
            if (m == null || m.speedSets == null) return;
            foreach (var set in m.speedSets)
            {
                if (set == null || set.name != "Ground" || set.Speeds == null) continue;
                foreach (var s in set.Speeds) if (s.strafeSpeed != null) { s.strafeSpeed.UseConstant = true; s.strafeSpeed.ConstantValue = 0f; }
            }
        }

        /// <summary> Draw when the leader draws, put away when the leader does (throttled, only while the weapon is idle). </summary>
        private void SyncWeapon(MAnimal m, Brain b)
        {
            if (b.weapons == null || Leader == null || Time.time < b.nextWeaponTry) return;
            if (drawForFights && b.target != null) return;   // fighting: the member picked its own weapon (EquipFor)
            b.nextWeaponTry = Time.time + 0.75f;
            var lw = Leader.GetComponentInChildren<MWeaponManager>();
            bool leaderArmed = lw != null && lw.CombatMode;
            var w = b.weapons;
            if (leaderArmed == w.CombatMode) return;
            if (w.WeaponAction != MalbersAnimations.Weapons.Weapon_Action.Idle && w.WeaponAction != MalbersAnimations.Weapons.Weapon_Action.None) return;
            if (leaderArmed)
            {
                if (w.ActiveHolster != null && w.ActiveHolster.Weapon != null) w.Draw_Weapon();
                else if (w.holsters != null)
                    foreach (var h in w.holsters) if (h != null && h.Weapon != null && h.ID != null) { w.Holster_Equip(h.ID); break; }
            }
            else { w.Aim_Set(false); w.Store_Weapon(); }
        }

        /// <summary> Can 'me' see 't' (rays to its chest / feet)? Uses the member's Vision Cone blockers when it has one. </summary>
        private bool CanSee(MAnimal me, Transform t)
        {
            if (!needLineOfSight || me == null || t == null) return true;
            if (brains.TryGetValue(me, out var b) && b.vision != null) return b.vision.HasLineOfSight(t);
            var bp = ParadiZe.AI.Vision.LineOfSight.GetBodyPoints(t);
            Vector3 eye = ParadiZe.AI.Vision.LineOfSight.GetEyePosition(me.transform);
            return ParadiZe.AI.Vision.LineOfSight.RayClear(eye, bp.Chest, me.transform, t, sightBlockers)
                || ParadiZe.AI.Vision.LineOfSight.RayClear(eye, bp.Ankle, me.transform, t, sightBlockers);
        }

        /// <summary> Spot 'slot' in a loose line behind 'front' (two per row, alternating sides). </summary>
        private int followerCount;

        /// <summary> Preset shape offset for follower 'slot' of 'n' (x = right, y = forward, leader at 0,0), in units of 'g' metres. </summary>
        public static Vector2 ShapeOffset(FormationShape shape, int slot, int n, float g)
        {
            int side = slot % 2 == 0 ? -1 : 1, pair = slot / 2 + 1;
            switch (shape)
            {
                case FormationShape.Point: return new Vector2(side * pair * g * 0.8f, -pair * g * 0.8f);   // wedge opening backwards
                case FormationShape.Line: return new Vector2(side * pair * g, 0f);
                case FormationShape.Column: return new Vector2(0f, -(slot + 1) * g);
                case FormationShape.Staggered:
                    {   // pairs alternate rows: front row at +-1g, +-2g..., back row in its gaps at +-0.5g, +-1.5g...
                        int p = slot / 2, idx = p / 2 + 1;
                        return p % 2 == 0 ? new Vector2(side * idx * g, 0f) : new Vector2(side * (idx - 0.5f) * g, -g * 0.8f);
                    }
                case FormationShape.TwinColumn:
                    {   // leader heads the left file; followers fill right then left, row by row
                        int i = slot + 1; return new Vector2(i % 2 == 1 ? g : 0f, -(i / 2) * g);
                    }
                case FormationShape.Spread:
                    {   // diamond corners round the leader, next ring wider
                        int ring = slot / 4 + 1; float a = ring * g * 1.2f;
                        switch (slot % 4) { case 0: return new Vector2(-a, a); case 1: return new Vector2(a, a); case 2: return new Vector2(-a, -a); default: return new Vector2(a, -a); }
                    }
                case FormationShape.Square:
                    {   // leader = front-right corner of a box that grows so everyone fits on its edge
                        int total = n + 1, perSide = Mathf.Max(1, Mathf.CeilToInt(total / 4f)); float w = perSide * g;
                        int i = slot + 1;   // perimeter walk from the leader: left along the front, down the left, right along the back, up the right
                        float d = i * (4f * w / Mathf.Max(4, total));
                        if (d <= w) return new Vector2(-d, 0f);
                        if (d <= 2f * w) return new Vector2(-w, -(d - w));
                        if (d <= 3f * w) return new Vector2(-w + (d - 2f * w), -w);
                        return new Vector2(0f, -w + (d - 3f * w));
                    }
            }
            return Vector2.zero;
        }

        private Vector3 FormationSpot(int slot, Vector3 front, Transform facing, float k)
        {
            if (formationShape != FormationShape.Classic)
            {
                Vector3 f = Flat(facing.forward).normalized; if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
                Vector3 r = Vector3.Cross(Vector3.up, f);
                Vector2 o = ShapeOffset(formationShape, slot, Mathf.Max(followerCount, slot + 1), formationGap * k);
                Vector3 q = front + r * o.x + f * o.y;
                return NavMesh.SamplePosition(q, out var qh, 3f, NavMesh.AllAreas) ? qh.position : q;
            }
            int row = slot / 2 + 1;
            float sideOff = (slot % 2 == 0 ? -1f : 1f) * spacing * k * ((slot / 2) % 2 == 0 ? 0.5f : 1f);
            Vector3 fwd = Flat(facing.forward).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 p = front - fwd * followDistance * row * Mathf.Lerp(1f, k, 0.5f) + right * sideOff;
            return NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;
        }

        /// <summary> Nearest cover face within Cover Search Radius, on the side away from the nearest enemy (else away from where the leader faces). </summary>
        private Vector3 FindCover(MAnimal m, int slot)
        {
            Vector3 from = m.transform.position + Vector3.up * 0.5f;
            var threat = NearestEnemy(m, m.transform.position, chargeRange);
            Vector3 threatPos = threat != null ? threat.position : Leader.transform.position + Leader.transform.forward * 20f;
            Vector3 best = m.transform.position; float bd = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f + slot * 7f, 0f) * Vector3.forward;
                if (!Physics.Raycast(from, dir, out var hit, coverSearchRadius, coverMask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.GetComponentInParent<MAnimal>() != null) continue;
                Vector3 behind = hit.point + hit.normal * 0.6f;
                // the cover must sit between the spot and the threat
                float facing = Vector3.Dot(-Flat(hit.normal).normalized, Flat(threatPos - behind).normalized);
                if (facing < 0.3f) continue;
                float d = hit.distance;
                if (d < bd && NavMesh.SamplePosition(behind, out var nh, 1.5f, NavMesh.AllAreas)) { bd = d; best = nh.position; }
            }
            return best;
        }

        private void MoveTo(MAnimal m, Brain b, Vector3 goal, bool run)
        {
            if (b.chasing != null) { b.chasing = null; b.ai.ClearTarget(); }
            m.Sprint = run;
            if ((goal - b.lastGoal).sqrMagnitude > repathDistance * repathDistance)
            {
                b.lastGoal = goal;
                b.ai.SetDestination(goal, true);
            }
        }

        private void Stop(MAnimal m, Brain b)
        {
            m.Sprint = false;
            if (b.lastGoal.x < 9000f) { b.lastGoal = new Vector3(9999f, 9999f, 9999f); b.ai.Stop(); }
        }

        private void TrySwing(MAnimal m, Brain b)
        {
            var t = b.chasing;
            if (t == null || !IsEnemyAlive(t)) { b.chasing = null; b.target = null; if (b.ai.enabled) b.ai.ClearTarget(); return; }
            float d = Flat(t.position - m.transform.position).magnitude;
            if (d > attackReach || m.IsPlayingMode || Time.time < b.nextSwing) return;
            // face the target before swinging
            Vector3 to = Flat(t.position - m.transform.position);
            if (to.sqrMagnitude > 0.01f && Vector3.Angle(Flat(m.transform.forward), to) > 35f) { m.transform.rotation = Quaternion.RotateTowards(m.transform.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime); return; }
            b.nextSwing = Time.time + Random.Range(swingEvery.x, swingEvery.y);
            // melee weapon drawn: swing it like the player's RT (Malbers MainAttack); otherwise the unarmed attack mode
            if (b.weapons != null && b.weapons.CombatMode && b.weapons.Weapon is MalbersAnimations.Weapons.MMelee)
            {
                b.weapons.MainAttack(); b.attackHeld = true; b.releaseAttackAt = Time.time + 0.15f;
            }
            else m.Mode_TryActivate(attackModeID, -1);
        }

        // ---------------------------------------------------------------- who is an enemy

        private static void RefreshInfected()
        {
            if (Time.time < infectedRefreshAt) return;
            infectedRefreshAt = Time.time + 1f;
            infected.Clear();
            infected.AddRange(FindObjectsByType<InfectedBehavior>());
        }

        private static bool IsEnemyAlive(Transform t)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            var ib = t.GetComponent<InfectedBehavior>();
            if (ib != null) return !ib.IsDead && !ib.IsCorpse;
            var a = t.GetComponent<MAnimal>();
            return a == null || !IsDead(a);
        }

        private bool HostileTo(SquadSide other)
        {
            if (side == SquadSide.Hostile) return other != SquadSide.Hostile;
            if (side == SquadSide.Neutral) return false;               // neutral: only infected
            return other == SquadSide.Hostile;                          // player / allied vs hostile
        }

        /// <summary> Nearest living enemy within 'range' of 'around' (infected + members of hostile squads). </summary>
        [Header("Screen range (2026-11-21)")]
        [Tooltip("Fights follow the player's screen: player / allied members on screen engage anything inside a screen-sized box round " +
                 "themselves (range changes with zoom); hostile / neutral squads only target characters on the player's screen.")]
        public bool screenRange = true;

        /// <summary> close = a short-range check (self defence, ambush trigger): keeps its own range even with Screen Range on. </summary>
        private Transform NearestEnemy(MAnimal me, Vector3 around, float range, bool close = false)
        {
            bool friendly = side == SquadSide.Player || side == SquadSide.Allied;
            bool screen = screenRange && ParadiZe.CameraSystem.ScreenRange.Enabled && Application.isPlaying;
            if (screen && friendly && !close)
            {
                if (me == null || !ParadiZe.CameraSystem.ScreenRange.OnScreen(me.transform.position)) return null;   // off the leader's screen: no fights
                range = 1000f; around = me.transform.position;   // the screen box limits it instead
            }
            Transform best = null; float bd = range * range;
            foreach (var ib in infected)
            {
                if (ib == null || ib.IsDead || ib.IsCorpse || !ib.isActiveAndEnabled) continue;
                float d = (Flat(ib.transform.position - around)).sqrMagnitude;
                if (d < bd && ScreenOk(me, ib.transform, friendly, screen) && CanSee(me, ib.transform)) { bd = d; best = ib.transform; }
            }
            foreach (var s in All)
            {
                if (s == this || !HostileTo(s.side)) continue;
                foreach (var o in s.members)
                {
                    if (o == null || o == me || IsDead(o)) continue;
                    float d = Flat(o.transform.position - around).sqrMagnitude;
                    if (d < bd && ScreenOk(me, o.transform, friendly, screen) && CanSee(me, o.transform)) { bd = d; best = o.transform; }
                }
            }
            return best;
        }

        private static bool ScreenOk(MAnimal me, Transform t, bool friendly, bool screen)
        {
            if (!screen) return true;
            return friendly ? ParadiZe.CameraSystem.ScreenRange.InViewBoxOf(me.transform.position, t.position)
                            : true;   // enemies may chase from off screen; attacks are gated in Think (Sean 2026-11-21)
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---------------------------------------------------------------- on screen

        private GUIStyle labelStyle, toastStyle;
        private void OnGUI()
        {
            if (side == SquadSide.Player && showOrderToast && Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toast))
            {
                if (toastStyle == null) toastStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 28, fontStyle = FontStyle.Bold };
                var r = new Rect(0f, Screen.height * 0.12f, Screen.width, 40f);
                GUI.color = Color.black; GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), toast, toastStyle);
                GUI.color = Color.white; GUI.Label(r, toast, toastStyle);
            }
            if (!showDebugLabels || Camera.main == null) return;
            if (labelStyle == null) labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 11, normal = { textColor = Color.white } };
            foreach (var m in members)
            {
                if (m == null || !m.isActiveAndEnabled) continue;
                Vector3 sp = Camera.main.WorldToScreenPoint(m.transform.position + Vector3.up * 2.1f);
                if (sp.z <= 0f) continue;
                string what = m.isPlayer.Value ? "PLAYER" : brains.TryGetValue(m, out var b) ? b.doing : "-";
                string text = m.name + "\n" + what + "\nhealth " + (HealthFraction(m) * 100f).ToString("0") + "%" + (side == SquadSide.Player ? "  order " + Nice(Order) : "");
                var r = new Rect(sp.x - 130f, Screen.height - sp.y - 60f, 260f, 58f);
                GUI.color = Color.black; GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, labelStyle);
                GUI.color = side == SquadSide.Player ? Color.white : side == SquadSide.Hostile ? new Color(1f, 0.6f, 0.6f) : new Color(0.7f, 0.9f, 1f);
                GUI.Label(r, text, labelStyle); GUI.color = Color.white;
            }
        }
    }
}
