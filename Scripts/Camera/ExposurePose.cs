using UnityEngine;

// Picks a random state of the character's video controller and a random start point, so they don't move in sync.
// Walkers (root-motion walk clips) play at normal speed; each frame they move exactly the clip's own root-motion
// distance (feet stay planted, no sliding), straight along moveDir (at the camera), always facing it.
// The director spaces them by their clip speed so they all reach the camera at about the same time.
public class ExposurePose : MonoBehaviour
{
    public string[] states;
    public AnimationClip[] clips;        // same order as states (no longer needed for speed matching)
    public bool walker;
    public float walkSpeed = 0.9f;       // target metres per second, same for every walker
    public bool ownRootMotion;           // e.g. the crawler: moves by its own animation at its natural speed
    public float minRate = 0.6f, maxRate = 2.2f;
    public Vector3 moveDir;              // world direction to walk (set by the director: straight at the camera)
    public bool frozen;                  // hold the first pose of the idle (no T-pose, no movement)
    public float frozenAt = 0.15f;       // where in the idle to hold (0-1)

    Animator a;
    float natural = -1;                  // measured clip speed at playback rate 1 (m/s)

    public void Begin()
    {
        a = GetComponent<Animator>();
        if (!a || states == null || states.Length == 0) return;
        if (frozen) { a.Play(states[0], 0, frozenAt); a.Update(0); a.speed = 0; natural = -1; return; }
        chosen = Random.Range(0, states.Length);
        a.Play(states[chosen], 0, Random.value);
        a.speed = walker ? 1f : Random.Range(0.92f, 1.08f);   // walkers: always the clip's normal speed
        natural = -1;
    }

    int chosen;

    // the walk clip's real ground speed at normal playback (m/s), so the director can space walkers to arrive together
    public float NaturalSpeed()
    {
        if (!a) a = GetComponent<Animator>();
        AnimationClip c = clips != null && chosen < clips.Length ? clips[chosen] : null;
        if (!c && a) { a.Update(0); var info = a.GetCurrentAnimatorClipInfo(0); if (info.Length > 0) c = info[0].clip; }
        if (!c) return walkSpeed;
        var v = c.averageSpeed; v.y = 0;
        float k = a && a.isHuman ? a.humanScale : 1f;
        return Mathf.Max(0.1f, v.magnitude * k);
    }

    // pick the walk clip whose natural ground speed is closest to 'need' (m/s), so the rate tweak stays small
    public void UseClipClosestTo(float need)
    {
        if (!a) a = GetComponent<Animator>();
        if (!a || clips == null || clips.Length == 0) return;
        float k = a.isHuman ? a.humanScale : 1f;
        int best = chosen; float err = float.MaxValue;
        for (int i = 0; i < clips.Length && i < states.Length; i++)
        {
            if (!clips[i]) continue;
            var v = clips[i].averageSpeed; v.y = 0;
            float e = Mathf.Abs(v.magnitude * k - need);
            if (e < err) { err = e; best = i; }
        }
        chosen = best;
        a.Play(states[chosen], 0, Random.value);
        a.Update(0);
    }

    // play the same walk clip as another walker (different start point so they don't move in sync)
    public void UseSameClipAs(ExposurePose other)
    {
        if (!a) a = GetComponent<Animator>();
        if (!a || !other || other.states == null || other.chosen >= other.states.Length) return;
        int i = System.Array.IndexOf(states, other.states[other.chosen]);
        if (i < 0) return;
        chosen = i;
        a.Play(states[chosen], 0, Random.value);
        a.Update(0);
    }

    // switch to the walk clip that covers the most ground (used for the biker, so he can start at the back)
    public void UseFastestClip()
    {
        if (!a) a = GetComponent<Animator>();
        if (!a || clips == null || clips.Length == 0) return;
        int best = 0; float bv = -1;
        for (int i = 0; i < clips.Length && i < states.Length; i++)
        {
            if (!clips[i]) continue;
            var v = clips[i].averageSpeed; v.y = 0;
            if (v.magnitude > bv) { bv = v.magnitude; best = i; }
        }
        chosen = best;
        a.Play(states[chosen], 0, Random.value);
        a.Update(0);
    }

    public float yawOffset;      // how far the walking BODY is turned from this object's forward (degrees), measured from the clip
    bool sampling;

    // play through the walk cycle once (without moving) and average which way the body actually faces
    public void MeasureFacing()
    {
        if (!a) a = GetComponent<Animator>();
        if (!a || !a.isHuman) { yawOffset = 0; return; }
        var st = a.GetCurrentAnimatorStateInfo(0);
        float t0 = st.normalizedTime, len = Mathf.Max(0.1f, st.length);
        Vector3 sum = Vector3.zero;
        sampling = true;
        for (int i = 0; i < 12; i++)
        {
            a.Update(len / 12f);
            var f = Quaternion.Inverse(transform.rotation) * (a.bodyRotation * Vector3.forward); f.y = 0;
            if (f.sqrMagnitude > 1e-4f) sum += f.normalized;
        }
        sampling = false;
        yawOffset = sum.sqrMagnitude > 1e-4f ? Mathf.Atan2(sum.x, sum.z) * Mathf.Rad2Deg : 0;
        a.Play(states[chosen], 0, t0 % 1f); a.Update(0);
    }

    Quaternion Facing(Vector3 f) => Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(0, -yawOffset, 0);

    // turn so the BODY faces straight down the walking line
    public void FaceMoveDir()
    {
        var f = moveDir; f.y = 0;
        if (f.sqrMagnitude > 1e-4f) transform.rotation = Facing(f.normalized);
    }

    void OnAnimatorMove()
    {
        if (!a) a = GetComponent<Animator>();
        if (!a) return;
        if (sampling) return;
        if (ownRootMotion) { a.ApplyBuiltinRootMotion(); return; }
        if (!walker) return;                                   // idles: stay exactly where placed

        float dt = Time.deltaTime;
        if (dt <= 0) return;
        var d = a.deltaPosition; d.y = 0;
        var fwd = moveDir.sqrMagnitude > 0.01f ? moveDir : transform.forward; fwd.y = 0; fwd.Normalize();
        float step = d.magnitude;                              // the clip's own travel this frame (whatever axis the model uses)

        // normal animation speed (no rate tweaking); the body moves exactly as far as the feet do, straight at the camera
        transform.position += fwd * step;
        transform.rotation = Facing(fwd);                                  // body keeps facing straight ahead
    }
}
