// ParadiZe Melee Feel (Claude 2026-11-18). Put it on a Malbers melee weapon (MMelee). It adds:
//  - a weapon trail at the blade tip that only shows while the weapon's damage trigger is on (Malbers OnCauseDamage)
//  - the weapon's impact layer (blade slice / blunt thud) and an impact particle (sparks), played by the victim's Hit Feedback
//  - which attacks count as Light / Medium / Heavy (by Malbers mode ability number) and a hit stop scale for this weapon
// Fran's weapon modes: abilities 1-3 Light, 4-6 Strong (Heavy), 7-12 jump / run / roll attacks (Medium).
using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Melee Feel")]
    public class MeleeFeel : MonoBehaviour
    {
        public MMelee weapon;

        [Header("Tiers (Malbers ability number of the attack; 110004 counts as 4)")]
        public int[] lightAbilities = { 1, 2, 3 };
        public int[] heavyAbilities = { 4, 5, 6 };
        [Tooltip("Anything not listed above.")]
        public HitTier otherAbilities = HitTier.Medium;
        [Tooltip("Heavier weapons stop longer (greatsword 1.3, daggers 0.7).")]
        [Range(0f, 3f)] public float hitStopScale = 1f;

        [Header("Impact (played on the victim)")]
        [Tooltip("Weapon layer of the impact sound: blade slice, bat thud...")]
        public SoundLayer impactSound = new SoundLayer();
        [Tooltip("Sparks / debris at the hit point (blood comes from the victim's profile).")]
        public GameObject impactPrefab;
        [Min(0.1f)] public float impactLife = 1.5f;

        [Header("Swing")]
        [Tooltip("Whoosh when the damage trigger opens.")]
        public SoundLayer swingSound = new SoundLayer { pitch = new Vector2(0.9f, 1.15f), volume = 0.7f };

        [Header("Weapon trail")]
        public bool trail = true;
        [Tooltip("Tip of the blade. Empty = worked out from the weapon's mesh (the end furthest from the grip).")]
        public Transform trailTip;
        [Tooltip("Trail material (Assets/-Scripts/-Combat/Feel/Materials/Weapon Trail.mat).")]
        public Material trailMaterial;
        public Gradient trailColor = DefaultGradient();
        [Min(0f)] public float trailWidth = 0.18f;
        [Min(0.01f)] public float trailTime = 0.14f;
        [Tooltip("Keep the trail on this long after the damage trigger closes.")]
        [Min(0f)] public float trailLinger = 0.05f;

        TrailRenderer tr; float trailOff = -1f;

        public static Gradient DefaultGradient()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.85f, 1f), 1f) },
                      new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        public static HitTier DefaultTier(int ability)
        {
            int a = ability > 100 ? ability % 100 : ability;
            if (a >= 1 && a <= 3) return HitTier.Light;
            if (a >= 4 && a <= 6) return HitTier.Heavy;
            return HitTier.Medium;
        }

        public HitTier TierFor(int ability)
        {
            int a = ability > 100 ? ability % 100 : ability;
            if (lightAbilities != null) foreach (var x in lightAbilities) if (x == a || x == ability) return HitTier.Light;
            if (heavyAbilities != null) foreach (var x in heavyAbilities) if (x == a || x == ability) return HitTier.Heavy;
            return otherAbilities;
        }

        void Reset() { weapon = GetComponent<MMelee>(); }

        void Awake()
        {
            if (weapon == null) weapon = GetComponent<MMelee>();
        }

        // Start, not Awake: Combat Feel Auto Attach fills the fields right after AddComponent.
        void Start()
        {
            if (trail && trailMaterial != null)
            {
                if (trailTip == null) trailTip = MakeTip();
                tr = trailTip.gameObject.AddComponent<TrailRenderer>();
                tr.sharedMaterial = trailMaterial; tr.colorGradient = trailColor; tr.time = trailTime;
                tr.widthMultiplier = trailWidth; tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.1f);
                tr.minVertexDistance = 0.02f; tr.emitting = false; tr.autodestruct = false;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tr.receiveShadows = false;
            }
        }

        /// <summary> A child at the end of the weapon's mesh furthest from the grip (the weapon's pivot). </summary>
        Transform MakeTip()
        {
            var t = new GameObject("Melee Feel Tip").transform; t.SetParent(transform, false);
            Bounds b = default; bool any = false;
            foreach (var mf in GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            if (!any) { t.localPosition = Vector3.forward * 0.8f; return t; }
            Vector3 s = b.size; int ax = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            Vector3 lo = b.center, hi = b.center; lo[ax] = b.min[ax]; hi[ax] = b.max[ax];
            Vector3 tip = Mathf.Abs(hi[ax]) >= Mathf.Abs(lo[ax]) ? hi : lo;
            t.localPosition = Vector3.Lerp(b.center, tip, 0.92f);
            return t;
        }

        void OnEnable() { if (weapon != null) weapon.OnCauseDamage.AddListener(OnDamageWindow); }
        void OnDisable()
        {
            if (weapon != null) weapon.OnCauseDamage.RemoveListener(OnDamageWindow);
            if (tr != null) { tr.emitting = false; tr.Clear(); }
        }

        void OnDamageWindow(bool open)
        {
            if (open)
            {
                swingSound.Play(transform.position, 1f, 0.6f);
                if (tr != null) { tr.Clear(); tr.emitting = true; }
                trailOff = -1f;
            }
            else trailOff = Time.time + trailLinger;
        }

        void Update()
        {
            if (tr != null && trailOff > 0f && Time.time >= trailOff) { tr.emitting = false; trailOff = -1f; }
        }
    }
}

