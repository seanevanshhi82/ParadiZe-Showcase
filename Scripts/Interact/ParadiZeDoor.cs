using MalbersAnimations.Utilities;
using UnityEngine;
using UnityEngine.Events;

namespace ParadiZe.Interact
{
    /// <summary>
    /// (Claude 2026-11-26, Sean: working doors from a door frame prefab + a door prefab.)
    /// Put this on the door's ROOT (the object holding the frame and the door). Pressing the Malbers Interact input inside
    /// the Interact Zone makes the opener's hand reach the handle (DoorOpenerIK), then the door swings 90 degrees away from
    /// them around its hinge. Press again to close. Works with any pivot: the hinge, handle and zone come from the door mesh.
    /// The Interact Zone is a child trigger on the Item layer with a Malbers MInteract (Fran's MInteractor looks for
    /// Animal + Item layers). Made by ParadiZe > Level > Make Working Door From Selected, or add it by hand and set Leaf.
    /// </summary>
    [AddComponentMenu("ParadiZe/Interact/Door")]
    public class ParadiZeDoor : MonoBehaviour, IInfectedDoor
    {
        [Tooltip("The moving door (child of this object). Empty = first child whose name has 'door' but not 'frame'.")]
        public Transform leaf;
        [Tooltip("Hinge on the other side of the door.")]
        public bool flipHinge;
        public float openAngle = 90f;
        [Tooltip("Seconds to swing fully open / closed.")]
        public float openTime = 0.9f;
        [Tooltip("On: swings away from whoever opens it. Off: always the same way (negative Open Angle flips it).")]
        public bool opensBothWays = true;
        public bool startOpen;

        [Header("Lock and key (ported from the HQ pack door scripts, Claude 2026-11-28)")]
        [Tooltip("Locked doors don't open: trying rattles the door and plays Locked Sound. A ParadiZeDoorKey (or Unlock()) opens the lock.")]
        public bool locked;
        [Tooltip("Optional. Keys with this Key Id unlock this door. Empty = only keys that list this door unlock it.")]
        public string keyId = "";
        [Tooltip("Optional padlock with an Animation. Its 'Lock_open' clip plays on the first open after unlocking.")]
        public Animation padlock;
        public string padlockOpenClip = "Lock_open";
        [Tooltip("Seconds the padlock animation plays before the door starts to open.")]
        public float padlockDelay = 1f;
        public AudioClip lockedSound, unlockSound, openSound, closeSound;
        [Range(0f, 1f)] public float soundVolume = 1f;
        [Range(0f, 0.4f)] public float pitchRandom = 0.2f;
        [Tooltip("Fires when someone tries to open it while locked (hook a 'You need a key!' hint here).")]
        public UnityEvent onLockedAttempt = new();
        public UnityEvent onUnlocked = new();
        bool padlockPending;
        AudioSource sfx;

        [Header("Animated (windows, drawers, cupboards: ported from the HQ pack door scripts)")]
        [Tooltip("Set: opening plays this Animation's Open Clip forward, closing plays it backward, instead of swinging on a hinge. " +
                 "Animated openers are not breakable and infected don't route through them.")]
        public Animation openAnimation;
        public string openClip = "Door_open";
        [Tooltip("Optional clip played when it's locked.")]
        public string lockedClip = "";
        public float openSpeed = 1f, closeSpeed = 1.3f;
        [Tooltip("Closing a fully open one starts from this point of the clip (the pack's 'Close Start From').")]
        [Range(0f, 1f)] public float closeStartFrom = 0.6f;
        bool Animated => openAnimation != null;

        [Header("Handle (from the bottom of the door, at the free edge)")]
        public float handleHeight = 1.0f;
        [Tooltip("How far in from the free edge.")]
        public float handleInset = 0.08f;
        [Tooltip("Optional: a real handle object. Its position is used for both faces.")]
        public Transform handle;

        [Header("Interact")]
        [Tooltip("How far in front of / behind the door the opener can stand.")]
        public float interactRange = 1.3f;
        [Tooltip("Add a Door Opener IK to a humanoid opener that has none (Character Setup adds it to survivors).")]
        public bool autoAddOpenerIK = true;
        [Tooltip("Add a Box Collider + kinematic Rigidbody to the door if it has no collider.")]
        public bool autoCollider = true;

        [Header("Breakable (infected bang on it, then bust it)")]
        [Tooltip("Off: infected ignore this door.")]
        public bool breakable = true;
        [Tooltip("Health when the door / leaf has no Durability component. With one: Durability x Horde Balance 'Cover Health Per Durability'.")]
        [Min(1f)] public float maxHealth = 150f;
        [Tooltip("Push on the door when it is busted (away from the infected).")]
        public float breakForce = 6f;
        [Tooltip("Seconds into the infected's Bust Through Door clip before the door actually gives (the shoulder hit).")]
        public float bustDelay = 0.5f;
        public UnityEvent onDamaged = new(), onBroken = new();

        public UnityEvent onOpenStart = new(), onCloseStart = new(), onOpened = new(), onClosed = new();

        // all in this object's local space
        Vector3 hinge, widthDir, normalDir, closedPos;
        Quaternion closedRot;
        float width, thickness, bottom, height;
        Vector3 center;
        bool ready, open, moving, reaching, broken;
        float health = -1f, rattle;
        bool bustPending;
        float t, sign = 1f;   // t: 0 closed .. 1 open

        public bool IsOpen => open;
        public bool IsBroken => broken;

        // ------------------------------------------------------------------ routing (Claude 2026-11-27)
        public static readonly System.Collections.Generic.List<ParadiZeDoor> All = new();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        /// <summary> Signed distance of p from the door plane (+ = the normalDir side). </summary>
        float Side(Vector3 p) => Vector3.Dot(transform.InverseTransformPoint(p) - center, normalDir) * transform.lossyScale.x;

        /// <summary> The nearest door (within 'range' of 'from') that has 'from' and 'to' on opposite sides. </summary>
        public static ParadiZeDoor BestBetween(Vector3 from, Vector3 to, float range)
        {
            ParadiZeDoor best = null; float bestCost = float.MaxValue;
            foreach (var d in All)
            {
                if (d == null || !d.ready || d.Animated) continue;
                if (Mathf.Sign(d.Side(from)) == Mathf.Sign(d.Side(to))) continue;
                Vector3 c = d.transform.TransformPoint(d.center);
                float df = Vector3.Distance(from, c); if (df > range) continue;
                float cost = df + Vector3.Distance(c, to);
                if (cost < bestCost) { bestCost = cost; best = d; }
            }
            return best;
        }

        /// <summary> Where to walk to get through this door from 'from': first a spot in front of it, then straight through. </summary>
        public Vector3 ApproachPoint(Vector3 from)
        {
            Vector3 c = transform.TransformPoint(center), n = transform.TransformDirection(normalDir).normalized, w = transform.TransformDirection(widthDir).normalized;
            c.y = from.y;
            float along = Vector3.Dot(from - c, n), lateral = Vector3.Dot(from - c, w);
            float s = along >= 0f ? 1f : -1f;
            float halfW = width * transform.lossyScale.x * 0.5f;
            if (Mathf.Abs(along) < 1.2f && Mathf.Abs(lateral) < halfW * 0.6f) return c - n * s * 1.5f;   // lined up: go through
            return c + n * s * 1.0f;                                                                    // get in front first
        }

        // ------------------------------------------------------------------ IInfectedDoor (Claude 2026-11-27)
        public float DoorHealth
        {
            get
            {
                if (!breakable || Animated) return float.MaxValue;
                if (health < 0f)
                {
                    var d = leaf != null ? leaf.GetComponentInParent<Combat.Durability>() : GetComponent<Combat.Durability>();
                    health = d != null ? Mathf.Max(1f, d.durability) * Infected.Horde.HordeBalance.Get().coverHealthPerDurability : maxHealth;
                }
                return broken ? 0f : health;
            }
        }

        public void DamageDoor(float amount, InfectedBehavior attacker)
        {
            if (!breakable || broken || Animated) return;
            health = DoorHealth - amount;
            if (!open) rattle = 0.25f;
            onDamaged.Invoke();
        }

        /// <summary> Sent by InfectedBehavior.BustDoor (SendMessageUpwards). Knocks the door off its hinges. </summary>
        void OnInfectedBust(InfectedBehavior by)
        {
            if (broken || bustPending || Animated) return;
            bustPending = true;
            Vector3 from = by != null ? by.transform.position : transform.position - transform.forward;
            if (bustDelay <= 0f) Break(from); else StartCoroutine(BreakLater(from));
        }

        System.Collections.IEnumerator BreakLater(Vector3 from)
        {
            yield return new WaitForSeconds(bustDelay);
            Break(from);
        }

        /// <summary> Knocks the door off: it falls as a physics object away from 'from'. The frame stays, it stops being a door. </summary>
        public void Break(Vector3 from)
        {
            if (broken || leaf == null || Animated) return;
            broken = true; moving = false; health = 0f;
            leaf.SetParent(null, true);
            foreach (var mc in leaf.GetComponentsInChildren<MeshCollider>()) mc.convex = true;
            if (leaf.GetComponentInChildren<Collider>() == null) leaf.gameObject.AddComponent<BoxCollider>();
            var rb = leaf.GetComponent<Rigidbody>(); if (rb == null) rb = leaf.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = false; rb.useGravity = true; rb.mass = 25f;
            Vector3 push = leaf.position - from; push.y = 0f;
            push = push.sqrMagnitude > 0.001f ? push.normalized : transform.forward;
            rb.AddForceAtPosition(push * breakForce * rb.mass, leaf.position + Vector3.up * height * 0.3f, ForceMode.Impulse);
            var zone = transform.Find("Interact Zone"); if (zone != null) zone.gameObject.SetActive(false);
            onBroken.Invoke();   // the component stays: a broken door is an open doorway for routing, infected never pound it
        }

        void Reset()
        {
            if (leaf == null)
                foreach (Transform c in transform)
                {
                    string n = c.name.ToLower();
                    if (n.Contains("door") && !n.Contains("frame") && !n.Contains("zone")) { leaf = c; break; }
                }
        }

        void Awake()
        {
            if (Animated)
            {
                if (leaf == null) leaf = openAnimation.transform;
                ReparentBorders();
            }
            if (leaf == null) Reset();
            if (!Measure()) { Debug.LogWarning("[ParadiZeDoor] " + name + ": no door mesh found, set Leaf.", this); enabled = false; return; }
            if (autoCollider && leaf.GetComponentInChildren<Collider>() == null)
            {
                leaf.gameObject.AddComponent<BoxCollider>();
                var rb = leaf.GetComponent<Rigidbody>(); if (rb == null) rb = leaf.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true; rb.useGravity = false;
            }
            var zone = BuildZone();
            var mi = zone.GetComponent<MInteract>();
            mi.OnInteractWithGO.AddListener(Interact);
            if (startOpen)
            {
                open = true; t = 1f;
                if (Animated) SampleClip(1f); else Apply();
            }
        }

        /// <summary> Pack doors with "Joint01/Joint02" move their "Door_bottom01/02" borders with the joints (from the pack script). </summary>
        void ReparentBorders()
        {
            Transform j1 = null, j2 = null;
            var all = GetComponentsInChildren<Transform>(true);
            foreach (var c in all) { if (c.name == "Joint01") j1 = c; else if (c.name == "Joint02") j2 = c; }
            foreach (var c in all)
            {
                if (c.name == "Door_bottom01" && j1 != null) c.SetParent(j1, true);
                else if (c.name == "Door_bottom02" && j2 != null) c.SetParent(j2, true);
            }
        }

        AnimationState Clip(string n) => openAnimation != null && !string.IsNullOrEmpty(n) ? openAnimation[n] : null;

        void SampleClip(float time01)
        {
            var s = Clip(openClip); if (s == null) return;
            openAnimation.Play(openClip);
            s.normalizedTime = time01; s.speed = 0f;
            openAnimation.Sample();
        }

        /// <summary> Plays the open clip forward (open) or backward (close), like the pack scripts did. </summary>
        void PlayAnimated(bool opening)
        {
            var s = Clip(openClip);
            if (s == null) { Debug.LogWarning("[ParadiZeDoor] " + name + ": no clip '" + openClip + "' on " + openAnimation.name, this); moving = false; return; }
            float now = openAnimation.IsPlaying(openClip) ? s.normalizedTime : (opening ? 0f : 1f);
            if (opening) { s.speed = openSpeed; s.normalizedTime = Mathf.Clamp01(now); }
            else { s.speed = -closeSpeed; s.normalizedTime = now >= 0.98f || now <= 0f ? closeStartFrom : Mathf.Min(now, closeStartFrom); }
            s.wrapMode = WrapMode.ClampForever;
            openAnimation.Play(openClip);
        }

        /// <summary> Reads the door mesh: width / thickness axes, hinge end, bottom, centre. </summary>
        bool Measure()
        {
            if (ready) return true;
            if (leaf == null) return false;
            bool any = false;
            Vector3 min = Vector3.one * float.MaxValue, max = -min;
            foreach (var mf in leaf.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                Matrix4x4 m = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    min = Vector3.Min(min, p); max = Vector3.Max(max, p); any = true;
                }
            }
            if (!any) return false;
            Vector3 size = max - min;
            center = (min + max) * 0.5f;
            bottom = min.y; height = size.y;
            bool alongX = size.x >= size.z;
            Vector3 w = alongX ? Vector3.right : Vector3.forward;
            normalDir = alongX ? Vector3.forward : Vector3.right;
            width = alongX ? size.x : size.z;
            thickness = alongX ? size.z : size.x;

            // hinge: the end the door's pivot sits at (doors usually pivot on the hinge); centred pivot = the -X / -Z end
            closedPos = transform.InverseTransformPoint(leaf.position);
            closedRot = Quaternion.Inverse(transform.rotation) * leaf.rotation;
            float pivotOff = Vector3.Dot(closedPos - center, w);
            float hingeEnd = Mathf.Abs(pivotOff) > width * 0.15f ? Mathf.Sign(pivotOff) : -1f;
            if (flipHinge) hingeEnd = -hingeEnd;
            hinge = center + w * (hingeEnd * width * 0.5f); hinge.y = 0f;
            widthDir = -w * hingeEnd;
            ready = true;
            return true;
        }

        /// <summary> Makes (or finds) the "Interact Zone" child trigger with a Malbers MInteract. Also used by the editor builder. </summary>
        public GameObject BuildZone()
        {
            Measure();
            var zt = transform.Find("Interact Zone");
            var zone = zt ? zt.gameObject : new GameObject("Interact Zone");
            zone.transform.SetParent(transform, false);
            zone.transform.localPosition = Vector3.zero; zone.transform.localRotation = Quaternion.identity; zone.transform.localScale = Vector3.one;
            int item = LayerMask.NameToLayer("Item");
            if (item >= 0) zone.layer = item;
            var box = zone.GetComponent<BoxCollider>(); if (box == null) box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = center;
            Vector3 s = widthDir * width + normalDir * (thickness + interactRange * 2f / Mathf.Max(0.001f, transform.lossyScale.x));   // range in metres
            box.size = new Vector3(Mathf.Abs(s.x), height, Mathf.Abs(s.z));
            if (zone.GetComponent<MInteract>() == null) zone.AddComponent<MInteract>();
            return zone;
        }

        /// <summary> Called by the Malbers MInteract (Interact input). Also callable from UnityEvents / other scripts. </summary>
        public void Interact(GameObject user)
        {
            if (!ready || moving || reaching || broken) return;
            if (locked)
            {
                var lc = Clip(lockedClip);
                if (lc != null) { lc.speed = 1f; lc.normalizedTime = 0f; openAnimation.Play(lockedClip); }
                else if (!Animated) rattle = 0.25f;
                PlaySound(lockedSound);
                onLockedAttempt.Invoke();
                return;
            }
            bool opening = !open;
            if (opening && opensBothWays && user != null)
            {   // swing away from the user: +angle moves the free edge toward cross(up, widthDir)
                float userSide = Mathf.Sign(Vector3.Dot(transform.InverseTransformPoint(user.transform.position) - center, normalDir));
                sign = Vector3.Dot(Vector3.Cross(Vector3.up, widthDir), normalDir) * userSide > 0f ? -1f : 1f;
            }
            else if (opening) sign = 1f;

            DoorOpenerIK ik = null;
            if (user != null)
            {
                ik = user.GetComponentInChildren<DoorOpenerIK>();
                if (ik == null && autoAddOpenerIK)
                {
                    var a = user.GetComponentInChildren<Animator>();
                    if (a != null && a.isHuman) ik = user.AddComponent<DoorOpenerIK>();
                }
            }
            reaching = true;   // blocks double presses while the hand reaches
            if (ik != null && ik.isActiveAndEnabled)
            {
                Transform u = user.transform;
                ik.Reach(() => HandlePoint(u.position), StartMove);
            }
            else StartMove();
        }

        public void Interact() => Interact(null);

        void StartMove()
        {
            if (!open && padlockPending && padlock != null)
            {   // first open after unlocking: the padlock animates, then the door swings
                padlockPending = false;
                if (padlock[padlockOpenClip] != null) padlock.Play(padlockOpenClip);
                Invoke(nameof(StartMove), padlockDelay);
                return;
            }
            reaching = false;
            open = !open;
            moving = true;
            if (Animated) PlayAnimated(open);
            PlaySound(open ? openSound : closeSound);
            (open ? onOpenStart : onCloseStart).Invoke();
        }

        /// <summary> Opens the lock (keys call this). The door stays shut until someone opens it. </summary>
        public void Unlock()
        {
            if (!locked) return;
            locked = false;
            padlockPending = padlock != null;
            PlaySound(unlockSound);
            onUnlocked.Invoke();
        }

        public void Lock() => locked = true;

        /// <summary> True if a key with this id (or listing this door) may unlock it. </summary>
        public bool AcceptsKey(string id) => !string.IsNullOrEmpty(keyId) && keyId == id;

        void PlaySound(AudioClip clip)
        {
            if (clip == null) return;
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false; sfx.spatialBlend = 1f;
            }
            sfx.pitch = Random.Range(1f - pitchRandom, 1f + pitchRandom);
            sfx.PlayOneShot(clip, soundVolume);
        }

        /// <summary> World position of the handle face nearest to 'from', where the door is right now. </summary>
        public Vector3 HandlePoint(Vector3 from)
        {
            Quaternion q = Swing();
            Vector3 p, n = q * normalDir;
            if (handle != null) p = transform.InverseTransformPoint(handle.position);
            else
            {
                Vector3 ls = transform.lossyScale;   // handle height / inset are metres, the door may be scaled
                Vector3 closed = hinge + widthDir * (width - handleInset / Mathf.Max(0.001f, ls.x)) + Vector3.up * (bottom + handleHeight / Mathf.Max(0.001f, ls.y));
                closed += normalDir * Vector3.Dot(center - closed, normalDir);   // middle of the door's thickness
                p = hinge + q * (closed - hinge);
            }
            Vector3 fromL = transform.InverseTransformPoint(from);
            float face = Mathf.Sign(Vector3.Dot(fromL - p, n));
            return transform.TransformPoint(p + n * face * (thickness * 0.5f + 0.03f / Mathf.Max(0.001f, transform.lossyScale.x)));
        }

        Quaternion Swing() => Quaternion.AngleAxis(sign * openAngle * Mathf.SmoothStep(0f, 1f, t)
            + (rattle > 0f ? Mathf.Sin(Time.time * 70f) * 2.5f * rattle / 0.25f : 0f), Vector3.up);

        void Update()
        {
            if (!ready || broken) return;
            if (Animated)
            {
                if (!moving) return;
                var s = Clip(openClip);
                bool done = s == null || (open ? s.normalizedTime >= 1f : s.normalizedTime <= 0f);
                if (done)
                {
                    if (s != null) { s.normalizedTime = open ? 1f : 0f; s.speed = 0f; }
                    moving = false; t = open ? 1f : 0f;
                    (open ? onOpened : onClosed).Invoke();
                }
                return;
            }
            if (rattle > 0f) { rattle -= Time.deltaTime; Apply(); if (!moving) return; }
            if (!moving) return;
            float goal = open ? 1f : 0f;
            t = Mathf.MoveTowards(t, goal, Time.deltaTime / Mathf.Max(0.05f, openTime));
            Apply();
            if (Mathf.Approximately(t, goal))
            {
                moving = false;
                (open ? onOpened : onClosed).Invoke();
            }
        }

        void Apply()
        {
            Quaternion q = Swing();
            leaf.position = transform.TransformPoint(hinge + q * (closedPos - hinge));
            leaf.rotation = transform.rotation * q * closedRot;
        }

        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying) { ready = false; if (!Measure()) return; }
            Gizmos.color = Color.yellow;
            Vector3 a = transform.TransformPoint(hinge + Vector3.up * bottom), b = transform.TransformPoint(hinge + Vector3.up * (bottom + height));
            Gizmos.DrawLine(a, b);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(HandlePoint(transform.TransformPoint(center + normalDir)), 0.04f);
            Gizmos.DrawWireSphere(HandlePoint(transform.TransformPoint(center - normalDir)), 0.04f);
        }
    }
}
