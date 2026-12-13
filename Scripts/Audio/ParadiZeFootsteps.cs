// Footstep sounds per surface + footstep NOISE the infected can hear (Claude 2026-12-01, Sean).
// A step = a foot bone coming down to the ground while the character moves. Walk / run / sprint by speed, crouch by head height.
// Noise goes through ParadiZe.Animals.Noise (the shared noise system): infected (and animals) within the radius hear it.
using UnityEngine;

namespace ParadiZe.Audio
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Audio/Footsteps")]
    public class ParadiZeFootsteps : MonoBehaviour
    {
        public FootstepLibrary library;

        [Header("Loudness (per character)")]
        [Tooltip("Scales how far this character's steps are HEARD. 1 = normal, 0.5 = light-footed, 1.5 = heavy / clumsy.")]
        [Range(0f, 3f)] public float loudness = 1f;
        [Tooltip("Scales how loud the step SOUNDS are (does not change what the infected hear).")]
        [Range(0f, 2f)] public float soundVolume = 0.6f;
        [Tooltip("Send footstep noise to listeners. Off for infected (they ignore each other anyway).")]
        public bool emitNoise = true;

        [Header("Noise radius (m) before Loudness")]
        public float walkRadius = 4f;
        public float runRadius = 9f;
        public float sprintRadius = 14f;
        [Tooltip("Crouched / sneaking steps: radius multiplier (0 = silent to the infected).")]
        [Range(0f, 1f)] public float crouchMultiplier = 0.25f;
        public float landRadius = 10f;

        [Header("Speeds (m/s)")]
        public float minMoveSpeed = 0.3f;
        public float runSpeed = 2.6f;
        public float sprintSpeed = 5f;

        [Header("Step detection")]
        [Tooltip("Foot within this of its lowest (planted) height counts as down.")]
        public float footDownHeight = 0.025f;
        [Tooltip("Foot must rise this far above its planted height before the next down counts as a new step.")]
        public float footLiftHeight = 0.05f;
        [Tooltip("Backup for slow / shuffling gaits: a step every this many metres moved if the feet were not detected.")]
        public float strideFallback = 0.8f;
        public float minStepInterval = 0.18f;
        public LayerMask groundLayers = ~0;

        public SurfaceKind LastSurface { get; private set; }

        Animator anim; Transform lFoot, rFoot, head; AudioSource src;
        bool lUp, rUp, airborne; float lRest = 99f, rRest = 99f; float lastStep, airSince, standHead = -1f, speed; Vector3 lastPos; float moved, enabledAt;
        void OnEnable() { enabledAt = Time.time; airborne = false; }

        void Awake()
        {
            anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                head = anim.GetBoneTransform(HumanBodyBones.Head);
            }
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f; src.maxDistance = 25f; src.dopplerLevel = 0f;
            lastPos = transform.position;
            if (groundLayers.value == ~0) groundLayers = ~LayerMaskFor("Player", "Ally", "Neutral", "Hostile", "SquadMember", "Infected", "Animal", "BodyPart", "Item", "Ignore Raycast", "Transparent");
        }

        [Tooltip("Mute the Malbers Steps Manager's own step sound (its dust / tracks stay) so steps don't play twice.")]
        public bool muteMalbersStepSounds = true;

        void Start()
        {
            if (!muteMalbersStepSounds) return;
            foreach (var t in GetComponentsInChildren<MalbersAnimations.StepTrigger>(true)) if (t.StepAudio != null) t.StepAudio.mute = true;
        }

        static int LayerMaskFor(params string[] names) { int m = 0; foreach (var n in names) { int l = LayerMask.NameToLayer(n); if (l >= 0) m |= 1 << l; } return m; }

        void LateUpdate()
        {
            if (lFoot == null || rFoot == null || Time.deltaTime <= 0f) return;
            Vector3 p = transform.position, d = p - lastPos; d.y = 0f; lastPos = p;
            speed = Mathf.Lerp(speed, d.magnitude / Time.deltaTime, 10f * Time.deltaTime);
            moved += d.magnitude;

            // airborne / landing
            bool grounded = Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 0.6f, groundLayers, QueryTriggerInteraction.Ignore);
            if (!grounded && !airborne) { airborne = true; airSince = Time.time; }
            else if (grounded && airborne)
            {
                airborne = false;
                if (Time.time - airSince > 0.35f && Time.time - enabledAt > 1.5f) Step(p, true);   // no "landing" when spawned / teleported
            }
            if (airborne) return;

            if (head != null && speed < 0.2f) standHead = Mathf.Max(standHead, head.position.y - p.y);
            CheckFoot(lFoot, ref lUp, ref lRest, p);
            CheckFoot(rFoot, ref rUp, ref rRest, p);
            if (moved > strideFallback && speed >= minMoveSpeed * 0.5f) Step((lFoot.position.y < rFoot.position.y ? lFoot : rFoot).position, false);
        }

        void CheckFoot(Transform foot, ref bool up, ref float rest, Vector3 root)
        {
            float h = foot.position.y - root.y;
            rest = h < rest ? h : Mathf.MoveTowards(rest, h, 0.02f * Time.deltaTime);   // planted ankle height (adapts to rig / slopes)
            if (h > rest + footLiftHeight) { up = true; return; }
            if (!up || h > rest + footDownHeight) return;
            up = false;
            if (speed < minMoveSpeed || Time.time - lastStep < minStepInterval) return;
            Step(foot.position, false);
        }

        void Step(Vector3 at, bool land)
        {
            lastStep = Time.time; moved = 0f;
            Collider ground = null;
            if (Physics.Raycast(at + Vector3.up * 0.4f, Vector3.down, out var hit, 1f, groundLayers, QueryTriggerInteraction.Ignore)) ground = hit.collider;
            LastSurface = FootstepLibrary.SurfaceOf(ground);
            var bank = library != null ? library.Bank(LastSurface) : null;

            bool crouched = head != null && standHead > 0.5f && head.position.y - transform.position.y < standHead * 0.75f;
            float pace = speed >= sprintSpeed ? 1f : speed >= runSpeed ? 0.8f : 0.55f;
            if (bank != null)
            {
                var clip = FootstepLibrary.Pick(land ? (bank.land.Length > 0 ? bank.land : bank.walk) : bank.walk);
                if (clip != null) { src.pitch = Random.Range(0.92f, 1.08f); src.PlayOneShot(clip, soundVolume * (land ? 1f : pace) * (crouched ? 0.4f : 1f)); }
            }

            if (!emitNoise || loudness <= 0f) return;
            float r = land ? landRadius : speed >= sprintSpeed ? sprintRadius : speed >= runSpeed ? runRadius : walkRadius;
            if (crouched && !land) r *= crouchMultiplier;
            r *= loudness * (bank != null ? bank.noiseMultiplier : 1f);
            if (r > 0.05f) ParadiZe.Animals.Noise.Emit(at, land ? ParadiZe.Animals.NoiseKind.Impact : ParadiZe.Animals.NoiseKind.Footstep, r, gameObject);
        }
    }
}



