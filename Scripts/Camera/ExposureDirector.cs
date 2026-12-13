using System.Collections.Generic;
using System.Linq;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

// Exposure video: plays Stage 1 -> 2 -> 3 shots in the "Exposure Video" scene and (optionally) writes
// every frame as PNG (1080x1920 @ 30 fps) for the edit. Built by Tools > Exposure Video > Build Scene.
// Stage 1: walkers stagger toward the camera until the nearest one reaches it.
// Stage 2 / 3: idle groups framed automatically, with a slow push-in.
public class ExposureDirector : MonoBehaviour
{
    [System.Serializable]
    public class Shot
    {
        public string name;
        public GameObject group;
        public GameObject set;            // that stage's floor + lights (only on during its shot)
        public bool walkers;              // Stage 1: camera stays put, ends when someone reaches it
        public float maxSeconds = 8f;
        public float minSeconds = 3f;
        public Transform cameraPoint;     // Stage 2/3: camera sits here (Sean's temp cameras); empty = auto framing + push-in
        public float drift = 0.25f;       // metres the camera creeps forward during a cameraPoint shot
        public Transform closeUp;         // optional: at the end, push in to a close-up of this (Stage 3: the Slug)
        public float closeUpSeconds = 0.9f;   // push-in time (added after maxSeconds)
        public float closeUpHold = 1.4f;      // hold on the close-up before the shot ends
        public float closeUpFill = 0.9f;      // how much of the frame height the close-up area fills
        public Animator screamer;         // optional: idles, then plays screamState once; the shot ends when it finishes
        public string screamState = "zombie scream_Video";
        public float screamAfter = 2f;
        public float tail = 0.4f;         // seconds held after the scream
    }

    public Shot[] shots;
    public Camera cam;
    public bool capture = true;
    public string outputDir = "Recordings/walkin_frames";
    public int width = 1080, height = 1920, fps = 30;
    public float reachDistance = 1.4f;    // Stage 1 ends when a walker is this close to the camera (metres, flat)
    public float pushIn = 0.6f;           // Stage 2/3: fraction of the distance the camera moves in (close-up on faces)
    public float faceHeight = 0.8f;       // Stage 2/3: where the push-in ends up looking (0 = feet, 1 = top of tallest)
    public int seed = 7;
    public float stage1Speed = 1.35f;     // m/s for every Stage 1 walker AND the crawler (one speed for all)
    public float stage1ArriveSeconds = 6f;
    public float minWalkRate = 0.8f, maxWalkRate = 1.35f;   // Stage 1 playback-rate range (outside it walks look wrong)       // Stage 1 walkers reach the camera together after at most this long
    public bool stage1FromSceneCamera = true;   // Stage 1 starts where the camera sits in the scene (relative to Stage 1)

    Vector3 camStartPos; Quaternion camStartRot;

    RenderTexture rt;
    int frame;
    readonly StringBuilder timing = new StringBuilder();

    IEnumerator Start()
    {
        Random.InitState(seed);
        camStartPos = cam.transform.position - shots[0].group.transform.position; camStartRot = cam.transform.rotation;
        Time.captureFramerate = fps;
        rt = new RenderTexture(width, height, 24) { antiAliasing = 8 };
        if (capture) { Directory.CreateDirectory(outputDir); foreach (var f in Directory.GetFiles(outputDir, "*.png")) File.Delete(f); }

        foreach (var s in shots) { s.group.SetActive(false); if (s.set) s.set.SetActive(false); }
        foreach (var s in shots)
        {
            s.group.SetActive(true); if (s.set) s.set.SetActive(true);
            foreach (var p in s.group.GetComponentsInChildren<ExposurePose>()) p.Begin();
            if (s.walkers) SpaceWalkers(s);
            if (s.set) foreach (var p in s.set.GetComponentsInChildren<ExposurePose>()) p.Begin();   // background horde
            timing.AppendLine($"{s.name} start_frame {frame} start_sec {frame / (float)fps:F3}");
            if (!s.walkers) StartCoroutine(ReportActors(s));
            yield return s.walkers ? WalkShot(s) : IdleShot(s);
            s.group.SetActive(false); if (s.set) s.set.SetActive(false);
        }
        timing.AppendLine($"end frame {frame} sec {frame / (float)fps:F3}");
        if (capture) File.WriteAllText(Path.Combine(outputDir, "timing.txt"), timing.ToString());
        Debug.Log($"[ExposureDirector] done, {frame} frames -> {outputDir}\n{timing}");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // Stage 1: everyone walks straight at the camera at their clip's normal speed. Each walker is slid along its own
    // line to the camera so that distance / speed is the same for all: they reach the camera at about the same time.
    // Stage 1 (Sean's final setup): everyone stays exactly where Sean placed them and walks straight ahead, all in
    // the same direction (toward the camera, parallel lanes). To arrive together each walker gets the walk clip whose
    // natural speed best fits its distance, then a small playback-rate tweak (root motion scales with it: no sliding).
    void SpaceWalkers(Shot s)
    {
        var o = s.group.transform.position;
        Vector3 camPos = stage1FromSceneCamera ? o + camStartPos : o + new Vector3(0, 1.45f, 0);
        Quaternion camRot = stage1FromSceneCamera ? camStartRot : Quaternion.Euler(4f, 0, 0);
        var ws = s.group.GetComponentsInChildren<ExposurePose>().Where(p => p.walker && !p.ownRootMotion).ToList();
        if (ws.Count == 0) return;

        var dir = -(camRot * Vector3.forward); dir.y = 0; dir.Normalize();     // straight at the camera, same for all
        var along = ws.ToDictionary(p => p, p => Mathf.Max(0.5f, -Vector3.Dot(p.transform.position - camPos, dir) - reachDistance));
        float T = stage1ArriveSeconds;
        var sb = new StringBuilder($"[Exposure Video] Stage 1 walkers (Sean's spacing kept) arrive together after {T:0.0} s:\n");
        foreach (var p in ws)
        {
            float need = along[p] / T;
            p.UseClipClosestTo(need);
            p.moveDir = dir; p.MeasureFacing(); p.FaceMoveDir();
            float v = p.NaturalSpeed();
            float rate = Mathf.Clamp(need / v, minWalkRate, maxWalkRate);
            p.GetComponent<Animator>().speed = rate;
            sb.AppendLine($"  {p.name.Trim()}: {along[p]:0.0} m to go, clip {v:0.00} m/s x {rate:0.00} = {v * rate:0.00} m/s" +
                          (Mathf.Abs(need / v - rate) > 0.01f ? $"  (would need x{need / v:0.00}: arrives {along[p] / (v * rate) - T:+0.0;-0.0} s off)" : ""));
        }
        Debug.Log(sb.ToString());
        if (s.maxSeconds < T + 1f) s.maxSeconds = T + 1f;
    }

    IEnumerator WalkShot(Shot s)
    {
        var o = s.group.transform.position;
        if (stage1FromSceneCamera) cam.transform.SetPositionAndRotation(o + camStartPos, camStartRot);
        else cam.transform.SetPositionAndRotation(o + new Vector3(0, 1.45f, 0), Quaternion.Euler(4f, 0, 0));
        float t = 0;
        while (t < s.maxSeconds)
        {
            yield return CaptureFrame();
            t += 1f / fps;
            if (t < s.minSeconds) continue;
            float nearest = float.MaxValue;
            foreach (var a in s.group.GetComponentsInChildren<Animator>())
            {
                var d = a.transform.position - cam.transform.position; d.y = 0;
                nearest = Mathf.Min(nearest, d.magnitude);
            }
            if (nearest < reachDistance) break;
        }
    }

    IEnumerator IdleShot(Shot s)
    {
        if (s.cameraPoint) { yield return PointShot(s); yield break; }
        var b = GroupBounds(s.group);
        float vfov = cam.fieldOfView * Mathf.Deg2Rad;
        float hfov = 2f * Mathf.Atan(Mathf.Tan(vfov / 2f) * width / height);
        float distW = (b.size.x * 1.15f / 2f) / Mathf.Tan(hfov / 2f) + b.extents.z;
        float distH = (b.size.y * 1.2f / 2f) / Mathf.Tan(vfov / 2f) + b.extents.z;
        float dist = Mathf.Max(distW, distH);
        // start on the whole group, then push in toward head height to show the detail
        var lookWide = b.center;
        var lookClose = new Vector3(b.center.x, b.min.y + b.size.y * faceHeight, b.center.z);
        Vector3 from = lookWide + new Vector3(0, b.size.y * 0.05f, -dist);
        Vector3 to = Vector3.Lerp(from, lookClose, pushIn);
        to.y = lookClose.y;
        float t = 0;
        while (t < s.maxSeconds)
        {
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.6f) / (s.maxSeconds - 0.6f)));   // hold wide briefly
            cam.transform.position = Vector3.Lerp(from, to, k);
            cam.transform.LookAt(Vector3.Lerp(lookWide, lookClose, k));
            yield return CaptureFrame();
            t += 1f / fps;
        }
    }

    // diagnostic: one log line per actor, a few frames into the shot
    IEnumerator ReportActors(Shot s)
    {
        for (int i = 0; i < 5; i++) yield return null;
        var sb = new System.Text.StringBuilder("[Exposure Video] " + s.name + " actors:\n");
        foreach (Transform ch in s.group.transform)
        {
            var rs = ch.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { sb.AppendLine($"  {ch.name}: no renderer, active={ch.gameObject.activeInHierarchy}"); continue; }
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var vp = cam.WorldToViewportPoint(b.center);
            sb.AppendLine($"  {ch.name}: active={ch.gameObject.activeInHierarchy} pos={ch.position} boundsCenter={b.center} size={b.size} visible={rs.Any(r => r.isVisible)} viewport={vp}");
        }
        Debug.Log(sb.ToString());
    }

    IEnumerator PointShot(Shot s)
    {
        var pc = s.cameraPoint.GetComponent<Camera>();
        float fov0 = cam.fieldOfView;
        if (pc) cam.fieldOfView = pc.fieldOfView;
        var from = s.cameraPoint.position; var rot = s.cameraPoint.rotation;
        var to = from + s.cameraPoint.forward * s.drift;
        float t = 0, endAt = s.maxSeconds;
        bool screamed = false, screamStarted = false;

        // close-up: aim at the upper part of the target (face/tentacles), close enough that it fills the portrait frame
        Vector3 cuPos = to; Quaternion cuRot = rot;
        if (s.closeUp)
        {
            var rs = s.closeUp.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var focus = new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z);
                float h = b.size.y * 0.6f;                                    // show the top ~60% of it
                float dist = (h / s.closeUpFill) * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + b.extents.z;
                var dir = focus - to; dir.y *= 0.3f; dir.Normalize();
                cuPos = focus - dir * dist;
                cuRot = Quaternion.LookRotation(focus - cuPos, Vector3.up);
            }
            endAt = s.maxSeconds + s.closeUpSeconds + s.closeUpHold;
        }
        while (t < endAt)
        {
            var pos = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, Mathf.Min(1, t / s.maxSeconds))); var r0 = rot;
            if (s.closeUp && t > s.maxSeconds)
            {
                float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - s.maxSeconds) / s.closeUpSeconds));
                pos = Vector3.Lerp(to, cuPos, k); r0 = Quaternion.Slerp(rot, cuRot, k);
            }
            cam.transform.SetPositionAndRotation(pos, r0);
            if (s.screamer)
            {
                if (!screamed && t >= s.screamAfter) { s.screamer.speed = 1f; s.screamer.CrossFadeInFixedTime(s.screamState, 0.25f, 0); screamed = true; endAt = s.maxSeconds + 10f; }
                else if (screamed)
                {
                    var st = s.screamer.GetCurrentAnimatorStateInfo(0);
                    if (st.IsName(s.screamState)) screamStarted = true;
                    if (screamStarted && st.IsName(s.screamState) && st.normalizedTime >= 0.98f && endAt > t + s.tail) endAt = t + s.tail;
                }
            }
            yield return CaptureFrame();
            t += 1f / fps;
        }
        cam.fieldOfView = fov0;
    }

    static Bounds GroupBounds(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(g.transform.position, Vector3.one);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    IEnumerator CaptureFrame()
    {
        yield return new WaitForEndOfFrame();
        if (capture)
        {
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;   // extra render at 1080x1920; Game view keeps its own
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(outputDir, $"f_{frame:D5}.png"), tex.EncodeToPNG());
            Destroy(tex);
        }
        frame++;
    }

    void OnDestroy()
    {
        Time.captureFramerate = 0;
        if (rt) rt.Release();
    }
}
