// ParadiZe combat feel shared helpers (Claude 2026-11-18): one-shot audio pool with pitch, local hit stop
// (freezes the attacker's + victim's Animators only, not Time.timeScale, so the camera, UI and everyone else keep going),
// player checks and the camera impulse calls (GameCamera.Shake / GameCamera.Recoil) used by both guns and melee.
using System.Collections;
using System.Collections.Generic;
using MalbersAnimations.Controller;
using ParadiZe.CameraSystem;
using UnityEngine;

namespace ParadiZe.Combat.Feel
{
    public enum HitTier { Light = 0, Medium = 1, Heavy = 2, Ranged = 3 }

    /// <summary> A list of clips played one at a time, picked at random, with random pitch and volume. </summary>
    [System.Serializable]
    public class SoundLayer
    {
        [Tooltip("One is picked at random each time. Empty = this layer is silent.")]
        public AudioClip[] clips;
        [Range(0f, 2f)] public float volume = 1f;
        [Tooltip("Random pitch between these (1 = normal).")]
        public Vector2 pitch = new Vector2(0.92f, 1.08f);

        public bool HasClips { get { if (clips == null) return false; foreach (var c in clips) if (c != null) return true; return false; } }

        public AudioClip Pick()
        {
            if (clips == null || clips.Length == 0) return null;
            for (int tries = 0; tries < 4; tries++) { var c = clips[Random.Range(0, clips.Length)]; if (c != null) return c; }
            foreach (var c in clips) if (c != null) return c;
            return null;
        }

        /// <summary> Plays one clip at this point. volumeScale multiplies the layer volume. </summary>
        public void Play(Vector3 at, float volumeScale = 1f, float spatial = 1f)
        {
            var c = Pick(); if (c == null) return;
            CombatFeel.PlayClip(c, at, volume * volumeScale, Random.Range(Mathf.Min(pitch.x, pitch.y), Mathf.Max(pitch.x, pitch.y)), spatial);
        }
    }

    public static class CombatFeel
    {
        // ------------------------------------------------------------ audio pool
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static Transform poolRoot;
        const int MaxVoices = 24;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { pool.Clear(); poolRoot = null; frozen.Clear(); runner = null; }   // domain reload is off

        /// <summary> Play a clip at a point with its own pitch (AudioSource.PlayClipAtPoint can't change pitch). </summary>
        public static void PlayClip(AudioClip clip, Vector3 at, float volume = 1f, float pitch = 1f, float spatial = 1f)
        {
            if (clip == null || volume <= 0f) return;
            AudioSource src = null;
            pool.RemoveAll(s => s == null);
            foreach (var s in pool) if (!s.isPlaying) { src = s; break; }
            if (src == null)
            {
                if (pool.Count >= MaxVoices) { src = pool[0]; pool.RemoveAt(0); pool.Add(src); }   // steal the oldest voice
                else
                {
                    if (poolRoot == null) { var r = new GameObject("[Combat Feel Audio]"); Object.DontDestroyOnLoad(r); poolRoot = r.transform; }
                    var go = new GameObject("Voice " + pool.Count); go.transform.SetParent(poolRoot, false);
                    src = go.AddComponent<AudioSource>(); src.playOnAwake = false;
                    src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 2f; src.maxDistance = 60f; src.dopplerLevel = 0f;
                    pool.Add(src);
                }
            }
            src.transform.position = at;
            src.spatialBlend = spatial;
            src.pitch = pitch; src.volume = Mathf.Clamp01(volume);
            src.clip = clip; src.Play();
        }

        // ------------------------------------------------------------ hit stop
        class Freeze { public float until; public float speed; }
        static readonly Dictionary<Animator, Freeze> frozen = new Dictionary<Animator, Freeze>();
        static FeelRunner runner;
        class FeelRunner : MonoBehaviour
        {
            readonly List<Animator> done = new List<Animator>();
            void Update()
            {
                if (frozen.Count == 0) return;
                float now = Time.unscaledTime;
                done.Clear();
                foreach (var kv in frozen) if (kv.Key == null || now >= kv.Value.until) done.Add(kv.Key);
                foreach (var a in done)
                {
                    var f = frozen[a]; frozen.Remove(a);
                    if (a != null && Mathf.Approximately(a.speed, 0f)) a.speed = f.speed;   // something else changed it meanwhile: leave theirs
                }
            }
        }

        /// <summary> Freeze this Animator for `frames` frames (counted at 60 fps, real time). A longer stop on an
        /// already frozen Animator extends it; a shorter one does nothing. </summary>
        public static void HitStop(Animator anim, float frames)
        {
            if (anim == null || frames <= 0f || !anim.isActiveAndEnabled) return;
            float until = Time.unscaledTime + frames / 60f;
            if (frozen.TryGetValue(anim, out var f)) { if (until > f.until) f.until = until; return; }
            if (anim.speed <= 0f) return;   // already stopped by something else (feeding freeze etc.)
            frozen[anim] = new Freeze { until = until, speed = anim.speed };
            anim.speed = 0f;
            if (runner == null) { var go = new GameObject("[Combat Feel]"); Object.DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideInHierarchy; runner = go.AddComponent<FeelRunner>(); }
        }

        public static bool IsFrozen(Animator anim) => anim != null && frozen.ContainsKey(anim);

        // ------------------------------------------------------------ player / camera
        /// <summary> This object belongs to the Malbers main player (MAnimal with Is Player ticked). </summary>
        public static bool IsPlayer(GameObject go)
        {
            if (go == null) return false;
            var main = MAnimal.MainAnimal;
            if (main == null) return false;
            var a = go.GetComponentInParent<MAnimal>();
            return a != null && a == main;
        }

        /// <summary> Camera shake + a quick kick. kickDir = the way the camera is pushed (it snaps out, then glides back
        /// over returnSeconds). Uses the Game Camera on the main camera; does nothing without one. </summary>
        public static void CameraImpulse(Vector3 at, float shake, Vector3 kickDir, float kick, float returnSeconds)
        {
            if (shake > 0f) GameCamera.Shake(shake, at);
            if (kick > 0f && kickDir.sqrMagnitude > 0.0001f) GameCamera.Recoil(-kickDir, kick, returnSeconds);   // Recoil pushes opposite the dir it's given
        }

        // ------------------------------------------------------------ misc
        /// <summary> Spawn an effect prefab and destroy it after `life` seconds (0 = leave it, it cleans itself up). </summary>
        public static GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot, float life, float scale = 1f)
        {
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, pos, rot);
            if (!Mathf.Approximately(scale, 1f)) go.transform.localScale *= scale;
            if (life > 0f) Object.Destroy(go, life);
            return go;
        }

        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
