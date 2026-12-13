using System.Collections.Generic;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-27, Sean: "no visible sign of fire".) The Ignis VFX Graph flames simulate but draw nothing in this
    /// project's game camera, so this adds plain Particle System flames (URP Particles/Unlit, additive) instead:
    ///  - every burning Ignis FlammableObject (crates, burning infected) gets flames over its renderers' bounds,
    ///  - FireDamage uses Make() to show flames on a character standing in fire.
    /// Runs by itself (no component to add). Turn off with FireVisuals.Enabled = false.
    /// </summary>
    public static class FireVisuals
    {
        public static bool Enabled = true;
        static Material s_Mat;
        static readonly Dictionary<Ignis.FlammableObject, GameObject> s_On = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            s_On.Clear();
            var go = new GameObject("[Fire Visuals]") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }

        class Runner : MonoBehaviour
        {
            float next;
            void Update()
            {
                if (!Enabled || Time.time < next) return;
                next = Time.time + 0.25f;
                foreach (var f in Object.FindObjectsByType<Ignis.FlammableObject>())
                {
                    bool burning = f.onFire && !f.hasBurnedOut();
                    s_On.TryGetValue(f, out var fx);
                    if (burning && fx == null) s_On[f] = Make(f.transform, BoundsOf(f.gameObject), false);
                    else if (!burning && fx != null) { Stop(fx); s_On.Remove(f); }
                }
            }
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            bool any = false; Bounds b = new Bounds(go.transform.position, Vector3.one);
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary> Flames filling 'area' (world bounds), parented to 'parent'. </summary>
        public static GameObject Make(Transform parent, Bounds area, bool fromBottom)
        {
            var go = new GameObject("Fire Flames");
            go.transform.SetParent(parent, false);
            Vector3 size = area.size;
            size.x = Mathf.Max(0.2f, size.x); size.z = Mathf.Max(0.2f, size.z); size.y = Mathf.Max(0.3f, size.y);
            go.transform.position = new Vector3(area.center.x, fromBottom ? area.min.y + size.y * 0.35f : area.center.y + size.y * 0.1f, area.center.z);   // fromBottom: characters; else objects (whose lower part may be in the ground)
            go.transform.rotation = Quaternion.identity;
            Vector3 ls = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.001f, ls.x), 1f / Mathf.Max(0.001f, ls.y), 1f / Mathf.Max(0.001f, ls.z));

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float footprint = size.x * size.z;
            var main = ps.main;
            main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            float s0 = Mathf.Clamp(Mathf.Sqrt(footprint) * 0.45f, 0.25f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(s0 * 0.6f, s0);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.85f, 0.3f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.gravityModifier = -0.15f;

            var em = ps.emission; em.rateOverTime = Mathf.Clamp(footprint * 40f, 20f, 160f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(size.x * 0.8f, size.y * 0.6f, size.z * 0.8f);

            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.05f), 0.45f), new GradientColorKey(new Color(0.4f, 0.08f, 0.02f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.12f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 0.1f));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 1.2f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat();
            r.renderMode = ParticleSystemRenderMode.Billboard;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.55f, 0.2f);
            light.range = Mathf.Clamp(Mathf.Sqrt(footprint) * 3f, 2f, 8f); light.intensity = 2f; light.shadows = LightShadows.None;

            ps.Play();
            return go;
        }

        /// <summary> Stop emitting, let the last flames fade, then remove. </summary>
        public static void Stop(GameObject fx)
        {
            if (fx == null) return;
            var ps = fx.GetComponent<ParticleSystem>();
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            var l = fx.GetComponent<Light>(); if (l != null) l.enabled = false;
            Object.Destroy(fx, 1.2f);
        }

        static Material Mat()
        {
            if (s_Mat != null) return s_Mat;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            s_Mat = new Material(sh) { name = "Fire Flames (runtime)" };
            // additive, soft round sprite
            s_Mat.SetFloat("_Surface", 1f);          // transparent
            s_Mat.SetFloat("_Blend", 2f);            // additive
            s_Mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            s_Mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            s_Mat.SetFloat("_ZWrite", 0f);
            s_Mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            s_Mat.EnableKeyword("_BLENDMODE_ADD");
            s_Mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            s_Mat.mainTexture = SoftDot();
            s_Mat.SetColor("_BaseColor", Color.white);
            return s_Mat;
        }

        static Texture2D SoftDot()
        {
            const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Fire Dot" };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); a *= a;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply();
            return t;
        }
    }
}
