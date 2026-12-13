// Footstep clip banks per surface. Ported from ZTopia's FootstepLibrary (Claude 2026-12-01, Sean).
// Built from Assets/-SFX/Essential_Footsteps_SFX_SK by ParadiZe > Audio > Build Footstep Library.
using System;
using UnityEngine;

namespace ParadiZe.Audio
{
    public enum SurfaceKind { Default = 0, Concrete, Dirt, Glass, Gravel, Leaves, Metal, Sand, Slush, Snow, Wood }

    [CreateAssetMenu(fileName = "Footstep Library", menuName = "ParadiZe/Audio/Footstep Library")]
    public class FootstepLibrary : ScriptableObject
    {
        [Serializable]
        public class SurfaceBank
        {
            public SurfaceKind surface = SurfaceKind.Dirt;
            [Tooltip("How loud this surface is for the infected (glass / metal carry further, sand / snow less).")]
            public float noiseMultiplier = 1f;
            public AudioClip[] walk = Array.Empty<AudioClip>();
            public AudioClip[] stop = Array.Empty<AudioClip>();
            public AudioClip[] jump = Array.Empty<AudioClip>();
            public AudioClip[] land = Array.Empty<AudioClip>();
        }

        public SurfaceBank[] banks = Array.Empty<SurfaceBank>();
        public SurfaceKind fallbackSurface = SurfaceKind.Dirt;

        public SurfaceBank Bank(SurfaceKind kind)
        {
            if (banks == null || banks.Length == 0) return null;
            foreach (var b in banks) if (b != null && b.surface == kind) return b;
            foreach (var b in banks) if (b != null && b.surface == fallbackSurface) return b;
            return banks[0];
        }

        public static AudioClip Pick(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            int start = UnityEngine.Random.Range(0, clips.Length);
            for (int i = 0; i < clips.Length; i++) { var c = clips[(start + i) % clips.Length]; if (c != null) return c; }
            return null;
        }

        /// <summary> Surface under a ground hit: physics material name, then tag, then object name, then layer name, then terrain = Dirt. </summary>
        public static SurfaceKind SurfaceOf(Collider col)
        {
            if (col == null) return SurfaceKind.Dirt;
            if (col.sharedMaterial != null && TryMap(col.sharedMaterial.name, out var a)) return a;
            if (!col.CompareTag("Untagged") && TryMap(col.tag, out var b)) return b;
            var r = col.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null && TryMap(r.sharedMaterial.name, out var m)) return m;
            if (TryMap(col.name, out var n)) return n;
            return TryMap(LayerMask.LayerToName(col.gameObject.layer), out var c) ? c : SurfaceKind.Dirt;
        }

        public static bool TryMap(string raw, out SurfaceKind kind)
        {
            kind = SurfaceKind.Dirt;
            if (string.IsNullOrEmpty(raw)) return false;
            string n = raw.ToLowerInvariant();
            if (n.Contains("concrete") || n.Contains("asphalt") || n.Contains("road") || n.Contains("stone") || n.Contains("pavement") || n.Contains("tile") || n.Contains("brick")) kind = SurfaceKind.Concrete;
            else if (n.Contains("glass")) kind = SurfaceKind.Glass;
            else if (n.Contains("gravel") || n.Contains("rubble")) kind = SurfaceKind.Gravel;
            else if (n.Contains("leaf") || n.Contains("leaves") || n.Contains("grass") || n.Contains("foliage")) kind = SurfaceKind.Leaves;
            else if (n.Contains("metal") || n.Contains("steel") || n.Contains("grate")) kind = SurfaceKind.Metal;
            else if (n.Contains("sand") || n.Contains("beach")) kind = SurfaceKind.Sand;
            else if (n.Contains("slush") || n.Contains("wet") || n.Contains("mud")) kind = SurfaceKind.Slush;
            else if (n.Contains("snow") || n.Contains("ice")) kind = SurfaceKind.Snow;
            else if (n.Contains("wood") || n.Contains("plank") || n.Contains("floor")) kind = SurfaceKind.Wood;
            else if (n.Contains("dirt") || n.Contains("earth") || n.Contains("soil") || n.Contains("ground") || n.Contains("terrain")) kind = SurfaceKind.Dirt;
            else return false;
            return true;
        }
    }
}
