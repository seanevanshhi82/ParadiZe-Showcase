// Runtime Turn (Claude 2026-11-19, approved by Sean). When a non-Essential survivor body turns
// (InfectedBehavior.StartTurning), this switches it over to a Basic Infected at runtime, the same way
// Character Setup's Basic Infected type does in the editor:
//   1. survivor-only parts OFF (not deleted): player input, squad AI / NavMesh agents on children, weapons, Malbers
//      MAnimal, Corpse On Death... - everything not in Turn Settings > Keep Enabled. It also leaves its squads.
//   2. the infected set is copied from the template (Infected Nurse): components on the root and on matching humanoid
//      bones that the body lacks (ragdoll rigidbodies / joints / bone MDamageables, RagdollDeathSwitch...), and the
//      objects hung on the template's body (HB_ hitboxes, AttackHitbox_ spheres). Never overwrites a component the
//      body already has, except InfectedBehavior itself (the corpse-mode one takes the template's infected settings).
//      References that point into the template are re-pointed to the body (bones, root, components).
//   3. shared parts stay: Stats, MDamageable, Hit Feedback, Durability, Vision Cone, Target Points, Momentum (switched
//      to the infected side: Threat Level / stage / traits from the template, Combat Prowess and meter dropped).
//   4. it gets an InfectedGroupMember so it can join packs / hordes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using MalbersAnimations;
using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.AI;

namespace ParadiZe.Infected
{
    public static class TurnConversion
    {
        /// <summary> Converts the body. True when the template was applied (animator controller included). </summary>
        public static bool Apply(InfectedBehavior ib)
        {
            if (ib == null) return false;
            var s = TurnSettings.Get();
            var go = ib.gameObject;
            var log = new StringBuilder($"[Turn] {go.name} turned into an infected:\n");
            var keep = new HashSet<string>(s.keepEnabled ?? Array.Empty<string>());
            bool wasActive = go.activeSelf;
            bool applied = false;
            GameObject holder = null;
            try
            {
                // 1. survivor-only parts off
                int off = 0;
                foreach (var b in go.GetComponentsInChildren<Behaviour>(true))
                {
                    if (b == null || b == ib || !b.enabled) continue;
                    if (b is Animator || b is AudioSource || b is Light) continue;
                    if (b is NavMeshAgent && b.transform == go.transform) continue;
                    if (!(b is MonoBehaviour) && !(b is NavMeshAgent)) continue;
                    if (keep.Contains(b.GetType().Name)) continue;
                    b.enabled = false; off++;
                }
                log.AppendLine($"- {off} survivor-only components switched off (kept: {string.Join(", ", keep)})");

                var animal = go.GetComponent<MAnimal>();
                if (animal != null)
                    foreach (var sq in Squad.SquadManager.All)
                        if (sq != null && sq.members.Remove(animal)) log.AppendLine($"- left squad {sq.name}");

                var stats = go.GetComponent<Stats>();
                if (stats != null && Application.isPlaying)
                    foreach (var st in stats.stats)
                        if (st != null && st.ID != null && st.ID.name == "Health" && !st.Active)
                            try { st.Active = true; } catch (Exception e) { log.AppendLine("! Health stat: " + e.Message); }

                // 2. infected set from the template (object inactive meanwhile so new components wake up with their copied values)
                var tplAsset = s.infectedTemplate;
                if (tplAsset != null)
                {
                    go.SetActive(false);
                    holder = new GameObject("Turn Template (temp)");
                    holder.SetActive(false);
                    var tpl = UnityEngine.Object.Instantiate(tplAsset, holder.transform);
                    applied = CopyFrom(go, ib, tpl, s, log);
                }
                else log.AppendLine("! Turn Settings has no Infected Template: only switched survivor parts off");

                // 3. shared parts
                var mo = go.GetComponent<Combat.Advantage.Momentum>();
                var tplMo = holder != null ? holder.GetComponentInChildren<Combat.Advantage.Momentum>(true) : null;
                if (mo != null)
                {
                    mo.enabled = true;
                    bool reenable = go.activeSelf;
                    if (reenable) mo.enabled = false;        // OnEnable must run after the switch to resolve the Infected team
                    mo.BecomeInfected(tplMo);
                    if (reenable) mo.enabled = true;
                    log.AppendLine($"~ Momentum now infected side (stage {mo.infectedStage}, Threat Level {mo.threatLevel})");
                }
                AI.Vision.TargetPoints.Ensure(go.transform);
                var vc = go.GetComponent<AI.Vision.VisionCone>();
                if (vc != null) { vc.WireLayers(); vc.enabled = true; }

                // 4. hordes
                if (go.GetComponent<Horde.InfectedGroupMember>() == null) { go.AddComponent<Horde.InfectedGroupMember>(); log.AppendLine("+ InfectedGroupMember"); }
            }
            catch (Exception e) { Debug.LogException(e, go); }
            finally
            {
                if (holder != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(holder); else UnityEngine.Object.DestroyImmediate(holder); }
                if (wasActive && !go.activeSelf) go.SetActive(true);
            }
            if (s.debugLog) Debug.Log(log.ToString(), go);
            return applied;
        }

        static readonly HashSet<Type> SkipTypes = new() { typeof(Transform), typeof(Animator), typeof(SkinnedMeshRenderer), typeof(MeshRenderer), typeof(MeshFilter), typeof(LODGroup) };

        static bool CopyFrom(GameObject go, InfectedBehavior ib, GameObject tpl, TurnSettings s, StringBuilder log)
        {
            var anim = go.GetComponentInChildren<Animator>(true);
            var tplAnim = tpl.GetComponentInChildren<Animator>(true);
            if (anim == null || tplAnim == null) { log.AppendLine("! no Animator on body or template"); return false; }

            var map = new Dictionary<Transform, Transform> { [tpl.transform] = go.transform };
            if (tplAnim.transform != tpl.transform) map[tplAnim.transform] = anim.transform;
            if (anim.isHuman && tplAnim.isHuman)
                foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones)))
                {
                    if (b == HumanBodyBones.LastBone) continue;
                    var tb = tplAnim.GetBoneTransform(b); var cb = anim.GetBoneTransform(b);
                    if (tb != null && cb != null && !map.ContainsKey(tb)) map[tb] = cb;
                }

            if (s.copyTag && !string.IsNullOrEmpty(tpl.tag) && tpl.tag != "Untagged") go.tag = tpl.tag;
            if (s.copyAnimatorSettings && tplAnim.runtimeAnimatorController != null)
            {
                anim.runtimeAnimatorController = tplAnim.runtimeAnimatorController;
                anim.applyRootMotion = tplAnim.applyRootMotion; anim.cullingMode = tplAnim.cullingMode; anim.updateMode = tplAnim.updateMode;
                log.AppendLine($"~ Animator controller -> {tplAnim.runtimeAnimatorController.name}");
            }

            // objects hung on the template's body (no renderers, not bones) -> copy under the matching parent
            var copied = new List<(Transform tplObj, Transform newObj)>();
            foreach (var t in tpl.GetComponentsInChildren<Transform>(true))
            {
                if (map.ContainsKey(t) || t == tpl.transform || UnderCopied(t, copied)) continue;
                if (t.parent == null || !map.TryGetValue(t.parent, out var newParent)) continue;
                if (t.GetComponentsInChildren<Renderer>(true).Length > 0) continue;
                if (IsUnmappedBone(t, tplAnim)) continue;
                if (HoldsMappedBone(t, map)) continue;                                  // skeleton parents (Armature): never duplicate the rig
                var sameName = FindDeep(go.transform, t.name);
                if (sameName != null) { map[t] = sameName; continue; }
                var existing = newParent.Find(t.name);
                if (existing != null) { MapByPath(t, existing, map); continue; }
                var copy = UnityEngine.Object.Instantiate(t.gameObject, newParent, false);
                copy.name = t.name;
                MapByPath(t, copy.transform, map);
                copied.Add((t, copy.transform));
                log.AppendLine($"+ {t.name} under {newParent.name}");
            }

            // components on the root and on mapped bones
            var added = new List<Component>();
            var tplIb = tpl.GetComponent<InfectedBehavior>();
            foreach (var kv in new List<KeyValuePair<Transform, Transform>>(map))
            {
                if (UnderCopied(kv.Key, copied)) continue;
                foreach (var src in kv.Key.GetComponents<Component>())
                {
                    if (src == null || SkipTypes.Contains(src.GetType()) || src is Renderer) continue;
                    if (src == tplIb) continue;
                    var type = src.GetType();
                    var have = kv.Value.GetComponents(type);
                    if (have.Length >= kv.Key.GetComponents(type).Length)
                    {
                        if (src is Behaviour sb && sb.enabled && have.Length > 0 && have[0] is Behaviour hb && !hb.enabled && kv.Value != go.transform) hb.enabled = true;
                        continue;                                           // already there: never overwrite
                    }
                    var dst = kv.Value.gameObject.AddComponent(type);
                    if (dst == null) { log.AppendLine($"! could not add {type.Name} to {kv.Value.name}"); continue; }
                    if (!CopyValues(src, dst)) { log.AppendLine($"? {type.Name} on {kv.Value.name} added with default values"); }
                    added.Add(dst);
                    log.AppendLine($"+ {type.Name} on {(kv.Value == go.transform ? "root" : kv.Value.name)}");
                }
            }

            // the corpse-mode InfectedBehavior takes the template's infected settings
            if (tplIb != null)
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(tplIb), ib);
                added.Add(ib);
                log.AppendLine("~ InfectedBehavior settings from template");
            }

            int refs = 0;
            foreach (var c in added) refs += Remap(c, map, tpl.transform);
            foreach (var (_, copy) in copied)
                foreach (var c in copy.GetComponentsInChildren<Component>(true)) if (c != null && !(c is Transform)) refs += Remap(c, map, tpl.transform);
            log.AppendLine($"~ {refs} references re-pointed to {go.name}");
            return true;
        }

        // ------------------------------------------------------------------ value copy (runtime stand-in for EditorUtility.CopySerialized)
        static bool CopyValues(Component src, Component dst)
        {
            switch (src)
            {
                case MonoBehaviour m: JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(src), dst); ((MonoBehaviour)dst).enabled = m.enabled; return true;
                case Rigidbody a when dst is Rigidbody b:
                    b.mass = a.mass; b.linearDamping = a.linearDamping; b.angularDamping = a.angularDamping; b.useGravity = a.useGravity;
                    b.isKinematic = a.isKinematic; b.interpolation = a.interpolation; b.collisionDetectionMode = a.collisionDetectionMode; b.constraints = a.constraints;
                    return true;
                case BoxCollider a when dst is BoxCollider b: CopyCol(a, b); b.center = a.center; b.size = a.size; return true;
                case SphereCollider a when dst is SphereCollider b: CopyCol(a, b); b.center = a.center; b.radius = a.radius; return true;
                case CapsuleCollider a when dst is CapsuleCollider b: CopyCol(a, b); b.center = a.center; b.radius = a.radius; b.height = a.height; b.direction = a.direction; return true;
                case CharacterJoint a when dst is CharacterJoint b:
                    b.anchor = a.anchor; b.axis = a.axis; b.swingAxis = a.swingAxis; b.autoConfigureConnectedAnchor = a.autoConfigureConnectedAnchor;
                    if (!a.autoConfigureConnectedAnchor) b.connectedAnchor = a.connectedAnchor;
                    b.lowTwistLimit = a.lowTwistLimit; b.highTwistLimit = a.highTwistLimit; b.swing1Limit = a.swing1Limit; b.swing2Limit = a.swing2Limit;
                    b.twistLimitSpring = a.twistLimitSpring; b.swingLimitSpring = a.swingLimitSpring;
                    b.enableProjection = a.enableProjection; b.projectionDistance = a.projectionDistance; b.projectionAngle = a.projectionAngle;
                    b.enableCollision = a.enableCollision; b.enablePreprocessing = a.enablePreprocessing; b.breakForce = a.breakForce; b.breakTorque = a.breakTorque;
                    b.connectedBody = a.connectedBody;   // re-pointed by Remap below
                    return true;
                case NavMeshAgent a when dst is NavMeshAgent b:
                    b.radius = a.radius; b.height = a.height; b.speed = a.speed; b.angularSpeed = a.angularSpeed; b.acceleration = a.acceleration;
                    b.stoppingDistance = a.stoppingDistance; b.baseOffset = a.baseOffset; b.agentTypeID = a.agentTypeID; return true;
            }
            return false;
        }

        static void CopyCol(Collider a, Collider b) { b.isTrigger = a.isTrigger; b.sharedMaterial = a.sharedMaterial; b.enabled = a.enabled; }

        // ------------------------------------------------------------------ reference re-pointing (reflection over serialized fields)
        static int Remap(Component c, Dictionary<Transform, Transform> map, Transform tplRoot)
        {
            if (c is CharacterJoint j)
            {
                if (j.connectedBody != null && map.TryGetValue(j.connectedBody.transform, out var nt)) { j.connectedBody = nt.GetComponent<Rigidbody>(); return 1; }
                return 0;
            }
            if (!(c is MonoBehaviour)) return 0;
            int n = 0;
            object boxed = c;
            RemapObject(ref boxed, c.GetType(), map, tplRoot, 0, ref n);
            return n;
        }

        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static void RemapObject(ref object obj, Type type, Dictionary<Transform, Transform> map, Transform tplRoot, int depth, ref int n)
        {
            if (obj == null || depth > 5) return;
            for (var t = type; t != null && t != typeof(MonoBehaviour) && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(F | BindingFlags.DeclaredOnly))
                {
                    if (f.IsNotSerialized || f.IsInitOnly) continue;
                    if (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null && f.GetCustomAttribute<SerializeReference>() == null) continue;
                    var ft = f.FieldType;
                    object v = f.GetValue(obj);
                    if (v == null) continue;
                    if (typeof(UnityEngine.Object).IsAssignableFrom(ft))
                    {
                        var r = MapRef((UnityEngine.Object)v, ft, map, tplRoot);
                        if (!ReferenceEquals(r, v)) { f.SetValue(obj, r); n++; }
                    }
                    else if (v is IList list && !(v is string))
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            var e = list[i];
                            if (e is UnityEngine.Object uo) { var r = MapRef(uo, uo.GetType(), map, tplRoot); if (!ReferenceEquals(r, e) && (r == null || ElementOk(list, r))) { list[i] = r; n++; } }
                            else if (e != null && IsDeep(e.GetType())) { object box = e; RemapObject(ref box, e.GetType(), map, tplRoot, depth + 1, ref n); list[i] = box; }
                        }
                    }
                    else if (IsDeep(ft) || (v != null && IsDeep(v.GetType())))
                    {
                        object box = v; RemapObject(ref box, v.GetType(), map, tplRoot, depth + 1, ref n);
                        if (v.GetType().IsValueType) f.SetValue(obj, box);
                    }
                }
        }

        static bool ElementOk(IList list, object r)
        {
            var et = list.GetType().IsArray ? list.GetType().GetElementType() : (list.GetType().IsGenericType ? list.GetType().GetGenericArguments()[0] : typeof(object));
            return et.IsInstanceOfType(r);
        }

        static bool IsDeep(Type t)
        {
            if (t.IsPrimitive || t.IsEnum || t == typeof(string) || typeof(UnityEngine.Object).IsAssignableFrom(t)) return false;
            if (t.Namespace != null && (t.Namespace.StartsWith("System") || t.Namespace == "UnityEngine" && t.IsValueType)) return false;
            return t.IsSerializable || t.Namespace == "UnityEngine.Events";
        }

        static UnityEngine.Object MapRef(UnityEngine.Object v, Type wanted, Dictionary<Transform, Transform> map, Transform tplRoot)
        {
            if (v == null) return v;
            Transform src = v is GameObject g ? g.transform : v is Component c ? c.transform : null;
            if (src == null || !src.IsChildOf(tplRoot)) return v;
            if (!map.TryGetValue(src, out var dst) || dst == null) return null;    // pointed at a template part that wasn't copied
            if (v is GameObject) return dst.gameObject;
            if (v is Transform) return dst;
            var comps = src.GetComponents(v.GetType());
            int idx = Array.IndexOf(comps, v);
            var mine = dst.GetComponents(v.GetType());
            return idx >= 0 && idx < mine.Length ? mine[idx] : (mine.Length > 0 ? mine[0] : null);
        }

        static bool UnderCopied(Transform t, List<(Transform tplObj, Transform newObj)> copied)
        {
            foreach (var (o, _) in copied) if (t != o && t.IsChildOf(o)) return true;
            return false;
        }

        static bool IsUnmappedBone(Transform t, Animator a)
        {
            if (!a.isHuman) return false;
            foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones)))
                if (b != HumanBodyBones.LastBone && a.GetBoneTransform(b) == t) return true;
            return false;
        }

        static bool HoldsMappedBone(Transform t, Dictionary<Transform, Transform> map)
        {
            foreach (var k in map.Keys) if (k != t && k.IsChildOf(t)) return true;
            return false;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static void MapByPath(Transform from, Transform to, Dictionary<Transform, Transform> map)
        {
            map[from] = to;
            foreach (Transform c in from) { var m = to.Find(c.name); if (m != null) MapByPath(c, m, map); }
        }
    }
}
