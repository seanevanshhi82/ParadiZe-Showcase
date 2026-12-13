using System.Collections.Generic;
using UnityEngine;

namespace ParadiZe.AI.Vision
{
    /// <summary>
    /// Shared line-of-sight helpers for NPC / infected vision.
    ///
    /// The important part is WHERE on the target the rays are aimed. Points come from the target's animated bones
    /// (chest + feet, head optional), so a crouching or crawling character really is lower: if a car or a low wall
    /// covers their chest and ankles, every ray hits the cover and they are not seen. Aiming at a fixed height
    /// above the target's pivot (the old way) would "see" a crouched target over the top of the cover.
    ///
    /// Fallbacks when there is no humanoid rig: bones found by name, then the bounds of the target's solid
    /// colliders, then fixed offsets from its pivot.
    /// </summary>
    public static class LineOfSight
    {
        public struct BodyPoints
        {
            public Vector3 Head, Chest, Ankle;
            /// <summary> 0 = bones, 1 = collider bounds, 2 = fixed offsets. </summary>
            public int Source;
        }

        /// <summary> Ankle points are raised this much so the ray does not graze the floor under the target. </summary>
        public const float AnkleLift = 0.12f;

        class BoneCache
        {
            public Transform Root, Head, Chest, LeftFoot, RightFoot;
            public Collider[] Solids;
            public float NextRefresh;
        }

        static readonly Dictionary<Transform, BoneCache> s_Cache = new();
        static readonly RaycastHit[] s_Hits = new RaycastHit[24];

        /// <summary> The character root for a collider: Malbers animal, else Animator, else rigidbody, else root. </summary>
        public static Transform ResolveRoot(Collider c)
        {
            if (c == null) return null;
            var animal = c.GetComponentInParent<MalbersAnimations.Controller.MAnimal>();
            if (animal != null) return animal.transform;
            var rb = c.attachedRigidbody;
            Transform t = rb != null ? rb.transform : c.transform;
            var a = t.GetComponentInParent<Animator>();
            return a != null ? a.transform : ParadiZe.CharacterRoot.Of(t);   // 2026-11-21: skip empty group parents
        }

        /// <summary> Current head / chest / ankle positions of a character (follows crouch / crawl animation). </summary>
        public static BodyPoints GetBodyPoints(Transform root)
        {
            var bp = new BodyPoints();
            if (root == null) return bp;
            var c = GetCache(root);

            if (c.Chest != null || c.Head != null)
            {
                Vector3 chest = c.Chest != null ? c.Chest.position : Vector3.Lerp(root.position, c.Head.position, 0.75f);
                Vector3 head = c.Head != null ? c.Head.position : chest + root.up * 0.35f;
                Vector3 ankle;
                if (c.LeftFoot != null && c.RightFoot != null) ankle = (c.LeftFoot.position + c.RightFoot.position) * 0.5f;
                else if (c.LeftFoot != null) ankle = c.LeftFoot.position;
                else if (c.RightFoot != null) ankle = c.RightFoot.position;
                else ankle = root.position;
                // never below the pivot (feet bones can dip under the ground in some clips)
                float minY = root.position.y + AnkleLift;
                if (ankle.y < minY) ankle.y = minY;
                bp.Head = head; bp.Chest = chest; bp.Ankle = ankle; bp.Source = 0;
                return bp;
            }

            if (TryBounds(c, out var b))
            {
                bp.Head = new Vector3(b.center.x, b.max.y - Mathf.Min(0.12f, b.extents.y * 0.2f), b.center.z);
                bp.Chest = new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.72f), b.center.z);
                bp.Ankle = new Vector3(b.center.x, b.min.y + AnkleLift, b.center.z);
                bp.Source = 1;
                return bp;
            }

            bp.Head = root.position + Vector3.up * 1.6f;
            bp.Chest = root.position + Vector3.up * 1.2f;
            bp.Ankle = root.position + Vector3.up * AnkleLift;
            bp.Source = 2;
            return bp;
        }

        /// <summary> Eye position of a character (head bone, slightly forward), or pivot + fallback height. </summary>
        public static Vector3 GetEyePosition(Transform root, float fallbackHeight = 1.6f)
        {
            if (root == null) return Vector3.zero;
            var c = GetCache(root);
            if (c.Head != null) return c.Head.position + root.forward * 0.08f;
            return root.position + root.up * fallbackHeight;
        }

        /// <summary> The head bone of a character, if one can be found. </summary>
        public static Transform FindHead(Transform root) => root != null ? GetCache(root).Head : null;

        /// <summary>
        /// True when nothing on <paramref name="blockers"/> sits between <paramref name="from"/> and <paramref name="to"/>.
        /// Colliders belonging to the viewer or to the target never block (their own limbs, weapons, hitboxes).
        /// </summary>
        public static bool RayClear(Vector3 from, Vector3 to, Transform viewer, Transform target, LayerMask blockers, out Vector3 blockPoint)
        {
            blockPoint = to;
            Vector3 dir = to - from;
            float len = dir.magnitude;
            if (len < 0.01f) return true;
            int n = Physics.RaycastNonAlloc(from, dir / len, s_Hits, len, blockers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool blocked = false;
            for (int i = 0; i < n; i++)
            {
                var h = s_Hits[i];
                var t = h.collider.transform;
                if (viewer != null && t.IsChildOf(viewer)) continue;
                if (target != null && t.IsChildOf(target)) continue;
                if (h.distance < best) { best = h.distance; blockPoint = h.point; }
                blocked = true;
            }
            return !blocked;
        }

        public static bool RayClear(Vector3 from, Vector3 to, Transform viewer, Transform target, LayerMask blockers)
            => RayClear(from, to, viewer, target, blockers, out _);

        /// <summary> 2026-11-21 (Sean): characters never block sight: Player, Infected (both layers), Ally, Neutral, Hostile, SquadMember. </summary>
        public static int CharacterLayers() => MaskAllNamed("Player", "Infected", "Ally", "Neutral", "Hostile", "SquadMember");
        /// <summary> Default sight blockers: every layer except the character layers. </summary>
        public static int SightBlockers() => ~CharacterLayers();

        /// <summary> Layer mask from layer names (missing names are skipped). </summary>
        public static int Mask(params string[] names)
        {
            int m = 0;
            foreach (var n in names)
            {
                int l = LayerMask.NameToLayer(n);
                if (l >= 0) m |= 1 << l;
            }
            return m;
        }

        /// <summary> All layers that share any of these names (the project has two layers called "Infected"). </summary>
        public static int MaskAllNamed(params string[] names)
        {
            int m = 0;
            for (int l = 0; l < 32; l++)
            {
                string ln = LayerMask.LayerToName(l);
                if (string.IsNullOrEmpty(ln)) continue;
                foreach (var n in names) if (ln == n) { m |= 1 << l; break; }
            }
            return m;
        }

        // ------------------------------------------------------------------ cache
        static BoneCache GetCache(Transform root)
        {
            var id = root;
            if (!s_Cache.TryGetValue(id, out var c) || c.Root == null)
            {
                if (s_Cache.Count > 512) Prune();
                c = Build(root);
                s_Cache[id] = c;
            }
            else if (c.Chest == null && c.Head == null && Time.time >= c.NextRefresh)
            {
                // no bones yet (model swapped in at runtime?) - look again now and then
                var fresh = Build(root);
                s_Cache[id] = c = fresh;
            }
            return c;
        }

        static void Prune()
        {
            var dead = new List<Transform>();
            foreach (var kv in s_Cache) if (kv.Value.Root == null) dead.Add(kv.Key);
            foreach (var k in dead) s_Cache.Remove(k);
        }

        static BoneCache Build(Transform root)
        {
            var c = new BoneCache { Root = root, NextRefresh = Time.time + 2f };
            var anim = root.GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                c.Head = anim.GetBoneTransform(HumanBodyBones.Head);
                c.Chest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
                if (c.Chest == null) c.Chest = anim.GetBoneTransform(HumanBodyBones.Chest);
                if (c.Chest == null) c.Chest = anim.GetBoneTransform(HumanBodyBones.Spine);
                c.LeftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                c.RightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            if (c.Head == null && c.Chest == null)
            {
                // Generic rigs: search by name
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (c.Head == null && (n.EndsWith("head") || n.EndsWith("_head") || n == "head")) c.Head = t;
                    else if (c.Chest == null && (n.EndsWith("spine2") || n.EndsWith("chest") || n.EndsWith("spine_02") || n.EndsWith("spine_03"))) c.Chest = t;
                    else if (c.LeftFoot == null && (n.EndsWith("leftfoot") || n.EndsWith("foot_l") || n.EndsWith("l foot") || n.EndsWith("l_foot"))) c.LeftFoot = t;
                    else if (c.RightFoot == null && (n.EndsWith("rightfoot") || n.EndsWith("foot_r") || n.EndsWith("r foot") || n.EndsWith("r_foot"))) c.RightFoot = t;
                }
            }
            var solids = new List<Collider>();
            foreach (var col in root.GetComponentsInChildren<Collider>())
                if (!col.isTrigger) solids.Add(col);
            c.Solids = solids.ToArray();
            return c;
        }

        static bool TryBounds(BoneCache c, out Bounds b)
        {
            b = default;
            bool any = false;
            if (c.Solids == null) return false;
            foreach (var col in c.Solids)
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                if (!any) { b = col.bounds; any = true; }
                else b.Encapsulate(col.bounds);
            }
            return any;
        }
    }
}
