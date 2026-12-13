using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Exposure Video > Apply Shot Plan To Open Scene
// Works on the open "Exposure Video" scene IN PLACE (keeps Sean's hand edits: temp cameras, lights, added infected).
//   Stage 1: drunk walks, same speed, to the camera; a child named "...Crawl..." crawls (Zombie_Crawl_Forward).
//   Stage 2: from Sean's temp camera; everyone drunk-idles, Screamer screams after ~2 s, shot ends when the scream ends.
//   Stage 2 + 3: everyone plays Z_Idle / Z_Idle02 (video copies); Stage 3 rigged Slug sways (SlugSway).
// Temp cameras are kept (camera + audio listener switched off) and used as the shot positions.
public static class ExposureShotPlan
{
    const string Dir = "Assets/-Infected/Animation/Drunk/";
    static readonly string[] Idle = { "Drunk Idle", "Drunk Idle 2", "Drunk Idle Variation" };
    const string Scream = "zombie scream";
    const string Giant = "Giant@Idle01";
    const string CrawlFbx = "Assets/-Infected/Animation/-Crawl/Zombie_Crawl_Forward.FBX";

    static AnimatorController Single(string name, AnimationClip clip)
    {
        var path = Dir + "Video/" + name + ".controller";
        AssetDatabase.DeleteAsset(path);
        var c = AnimatorController.CreateAnimatorControllerAtPath(path);
        c.layers[0].stateMachine.AddState(clip.name).motion = clip;
        return c;
    }
    // Rgirl = Sean's crawler; also anything named "...crawl..." that has a body (not an animation/controller object)
    // Sean (12/8): crawl moved from Rgirl (it clipped her arms) to the biker; Rgirl walks now
    static bool IsCrawler(Transform t) =>
        (t.name.ToLower().Contains("biker") || t.name.ToLower().Contains("crawl")) && t.GetComponentInChildren<SkinnedMeshRenderer>(true);
    // Copy of Zombie_Crawl_Forward for the video only (the game's FBX is untouched). The FBX bakes XZ into the pose,
    // so she'd crawl on the spot; the copy keeps forward travel as root motion (moves, no snap back at the loop),
    // with rotation and height baked (straight line, stays on the floor).
    static AnimationClip VideoCrawlClip()
    {
        var path = Dir + "Video/Crawl_Forward_Video.anim";
        var src = AssetDatabase.LoadAllAssetsAtPath(CrawlFbx).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
        AssetDatabase.DeleteAsset(path);
        var clip = Object.Instantiate(src);
        clip.name = "Crawl_Forward_Video";
        AssetDatabase.CreateAsset(clip, path);
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = true;
        st.loopBlendOrientation = true; st.keepOriginalOrientation = true;
        st.loopBlendPositionY = true;   st.keepOriginalPositionY = true;
        st.loopBlendPositionXZ = false;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssets();
        return clip;
    }

    static AnimationClip VideoCopy(string name, bool loop = true, bool feet = false)
    {
        var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + name + ".anim");
        var path = Dir + "Video/" + name + "_Video.anim";
        AssetDatabase.DeleteAsset(path);
        var clip = Object.Instantiate(src); clip.name = name + "_Video";
        AssetDatabase.CreateAsset(clip, path);
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = loop;
        st.loopBlendOrientation = true; st.keepOriginalOrientation = false;
        st.loopBlendPositionY = true;   st.keepOriginalPositionY = !feet; st.heightFromFeet = feet;
        st.loopBlendPositionXZ = true;  st.keepOriginalPositionXZ = false;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static AnimatorController Multi(string name, AnimationClip[] clips)
    {
        var path = Dir + "Video/" + name + ".controller";
        AssetDatabase.DeleteAsset(path);
        var c = AnimatorController.CreateAnimatorControllerAtPath(path);
        foreach (var clip in clips) if (clip) c.layers[0].stateMachine.AddState(clip.name).motion = clip;
        return c;
    }

    // swap the static Slug for Sean's rigged one: same spot/size, rotation picked so its bounds match the old one
    static Transform SwapInRiggedSlug(Transform stage, List<string> report)
    {
        // already swapped: keep the first Slug Rigged (Sean may have moved it), delete duplicates from earlier runs
        var rigged = stage.Cast<Transform>().Where(t => t.name == "Slug Rigged").OrderByDescending(t => t.GetComponentsInChildren<Renderer>(true).Length).ToList();
        if (rigged.Count > 0)
        {
            for (int i = rigged.Count - 1; i >= 1; i--) { Object.DestroyImmediate(rigged[i].gameObject); report.Add("Stage 3: removed duplicate Slug Rigged"); }
            TextureSlug(stage, rigged[0], report);
            return rigged[0];
        }
        var old = stage.Cast<Transform>().FirstOrDefault(t => (t.name.ToLower().Contains("horde_monster") || t.name.ToLower().Contains("slug"))
                                                             && !t.GetComponentInChildren<SkinnedMeshRenderer>(true));
        if (!old) return null;
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/-Infected/-Stage 3/Slug/Slug Rigged.fbx");
        if (!pf) { report.Add("Stage 3: Slug Rigged.fbx not found"); return null; }
        var ob = BoundsOf(old);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, stage.gameObject.scene);
        go.name = "Slug Rigged"; go.transform.SetParent(stage, false);
        var r0 = old.rotation;
        var cands = new[] { r0, Quaternion.identity, Quaternion.Euler(0, 180, 0), r0 * Quaternion.Euler(-90, 0, 0), r0 * Quaternion.Euler(90, 0, 0),
                            Quaternion.Euler(0, 90, 0), Quaternion.Euler(0, -90, 0) };
        Quaternion best = r0; float bestErr = float.MaxValue;
        foreach (var q in cands)
        {
            go.transform.rotation = q; go.transform.localScale = Vector3.one;
            var b = BoundsOf(go.transform);
            float k = ob.size.y / Mathf.Max(1e-4f, b.size.y);
            var sz = b.size * k;
            float err = Mathf.Abs(sz.x - ob.size.x) + Mathf.Abs(sz.z - ob.size.z);
            if (err < bestErr) { bestErr = err; best = q; }
        }
        go.transform.rotation = best; go.transform.localScale = Vector3.one;
        var nb = BoundsOf(go.transform);
        go.transform.localScale = Vector3.one * (ob.size.y / Mathf.Max(1e-4f, nb.size.y));
        nb = BoundsOf(go.transform);
        go.transform.position += new Vector3(ob.center.x - nb.center.x, ob.min.y - nb.min.y, ob.center.z - nb.center.z);
        TextureSlug(stage, go.transform, report);
        old.gameObject.SetActive(false);
        report.Add($"Stage 3: swapped in Slug Rigged (old static Slug hidden, not deleted); scale {go.transform.localScale.x:0.##}");
        return go.transform;
    }

    // Slug Rigged.fbx came out of Blender without the Meshy material: give it the old Slug's textured material(s)
    static void TextureSlug(Transform stage, Transform rigged, List<string> report)
    {
        var old = stage.Cast<Transform>().FirstOrDefault(t => t != rigged && (t.name.ToLower().Contains("horde_monster") || t.name.ToLower().Contains("slug"))
                                                             && !t.GetComponentInChildren<SkinnedMeshRenderer>(true));
        Material[] mats = null;
        if (old) { var m0 = old.GetComponentsInChildren<Renderer>(true).Select(r => r.sharedMaterial).FirstOrDefault(m => m); if (m0) mats = new[] { m0 }; }
        if (mats == null)
        {   // fall back to any material next to the Slug model
            var guid = AssetDatabase.FindAssets("t:Material", new[] { "Assets/-Infected/-Stage 3/Slug" }).FirstOrDefault();
            if (guid != null) mats = new[] { AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)) };
        }
        if (mats == null || !mats[0]) { report.Add("Stage 3: no Slug material found to put on Slug Rigged"); return; }
        foreach (var r in rigged.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterials = Enumerable.Repeat(mats[0], Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
        report.Add($"Stage 3: Slug Rigged textured with '{mats[0].name}'");
    }

    static Bounds BoundsOf(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    static string[] WalkStatesOf(AnimatorController c) => c.layers[0].stateMachine.states.Select(s => s.state.name).ToArray();
    static AnimationClip[] WalkClipsOf(AnimatorController c) => c.layers[0].stateMachine.states.Select(s => s.state.motion as AnimationClip).ToArray();

    [MenuItem("Tools/Exposure Video/Apply Shot Plan To Open Scene")]
    static void Apply()
    {
        var dir = Object.FindAnyObjectByType<ExposureDirector>();
        if (!dir || dir.shots == null || dir.shots.Length < 3) { EditorUtility.DisplayDialog("Exposure Video", "Open the Exposure Video scene first (no Exposure Director found).", "OK"); return; }
        var report = new List<string>();

        // Sean's two idles (Z_Idle, Z_Idle02) for everyone in Stage 2 + 3: video-only copies (the game's Zombie.controller
        // uses the originals) with root rotation based on body orientation, so nobody slowly turns away.
        var zIdles = new[] { VideoCopy("Z_Idle"), VideoCopy("Z_Idle02") };
        var idleNames = zIdles.Select(c => c.name).ToArray();
        var idleCtrl = Multi("ZIdle", zIdles);
        // scream: video copy with height baked and based on the FEET, so Screamer stays on the ground while screaming
        var screamClip = VideoCopy(Scream, loop: false, feet: true);
        var screamCtrl = Multi("ZIdleScream", zIdles.Concat(new[] { screamClip }).ToArray());
        var giantCtrl = Multi("GiantIdleVideo", new[] { VideoCopy(Giant) });   // Bigguy + Blister: Giant@Idle01 (in place, body-facing)

        // ---- temp cameras -> shot positions ----
        var main = dir.cam;
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
        {
            if (c == main) continue;
            int stage = StageOf(c.transform, dir);
            if (stage < 1) { report.Add($"camera '{Path(c.transform)}' not near Stage 2/3, ignored"); continue; }
            dir.shots[stage].cameraPoint = c.transform;
            c.enabled = false;
            var al = c.GetComponent<AudioListener>(); if (al) al.enabled = false;
            report.Add($"Stage {stage + 1} camera = '{Path(c.transform)}' (fov {c.fieldOfView:0})");
        }

        // ---- Stage 1: walkers stay; a crawler (name contains "crawl") crawls; any other newly added one gets a drunk walk ----
        var s1 = dir.shots[0];
        s1.maxSeconds = 5.5f; s1.minSeconds = 3f;   // hook: get to Stage 2 fast (cut at 5.5 s even if nobody has reached the camera)
        var crawlClip = VideoCrawlClip();
        var crawlCtrl = Single("Crawl", crawlClip);
        // rebuild the walk controller with all 6 walks (the scene's copy may predate the new clips)
        var walkCtrl = ExposureVideoBuilder.MakeController("DrunkWalk", ExposureVideoBuilder.WalkStates);
        // the crawler may sit elsewhere (e.g. under Set 1): move it into Stage 1
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (IsCrawler(t) && t.parent != s1.group.transform && !t.IsChildOf(s1.group.transform))
            { t.SetParent(s1.group.transform, true); report.Add($"Stage 1: moved {t.name} into Stage 1"); }
        // one-time swap: the biker takes Rgirl's crawl spot, Rgirl takes the biker's spot in the crowd
        {
            var girl = s1.group.transform.Cast<Transform>().FirstOrDefault(t => t.name.Trim().ToLower() == "rgirl");
            var biker = s1.group.transform.Cast<Transform>().FirstOrDefault(t => t.name.ToLower().Contains("biker"));
            var gAnim = girl ? girl.GetComponent<Animator>() : null;
            if (girl && biker && gAnim && gAnim.runtimeAnimatorController && gAnim.runtimeAnimatorController.name == "Crawl")
            {
                var gp = girl.localPosition; var gr = girl.localRotation;
                girl.localPosition = biker.localPosition; girl.localRotation = biker.localRotation;
                biker.localPosition = gp; biker.localRotation = gr;
                report.Add($"Stage 1: swapped {biker.name.Trim()} (now crawls, in Rgirl's spot) and Rgirl (now walks)");
            }
        }
        foreach (Transform ch in s1.group.transform)
        {
            if (ch.GetComponentInChildren<Camera>(true) || ch.GetComponentInChildren<Light>(true)) continue;
            if (IsCrawler(ch))
            {
                // stays where Sean put her; crawls at the clip's own speed (its own root motion)
                var a = Prepare(ch, crawlCtrl, new[] { crawlClip.name }, report, "Stage 1");
                if (a) { var p = a.GetComponent<ExposurePose>(); p.walker = false; p.ownRootMotion = true; a.applyRootMotion = true; }
            }
            else
            {
                // every walker (old or new): uniform-speed drunk walk toward the camera
                var a = ch.GetComponentInChildren<ExposurePose>(true) ? ch.GetComponentInChildren<ExposurePose>(true).GetComponent<Animator>() : null;
                if (!a) a = Prepare(ch, walkCtrl, WalkStatesOf(walkCtrl), report, "Stage 1 (new)");
                if (!a) continue;
                a.enabled = true; a.runtimeAnimatorController = walkCtrl; a.applyRootMotion = true;
                var p = a.GetComponent<ExposurePose>();
                p.walker = true; p.ownRootMotion = false; p.states = WalkStatesOf(walkCtrl); p.clips = WalkClipsOf(walkCtrl);
                report.Add($"Stage 1: {ch.name} -> walks toward camera");
            }
        }

        // ---- Stage 2: idles + Screamer scream ----
        var s2 = dir.shots[1];
        // Mutant Big Arm was deleted by mistake: put the (re-weighted) prefab back where it stood
        var bigArm = s2.group.transform.Find("Mutant Big Arm");
        if (bigArm && bigArm.localScale.x > 20f) { bigArm.localScale = Vector3.one; report.Add("Stage 2: Mutant Big Arm scale reset to 1 (model units fixed)"); }
        if (!bigArm)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/-Infected/-Stage 2/Mutant Big Arm.prefab");
            if (pf)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, s2.group.scene);
                go.name = "Mutant Big Arm";
                go.transform.SetParent(s2.group.transform, false);
                go.transform.localPosition = new Vector3(-0.398f, 0, 6f);
                go.transform.localRotation = new Quaternion(0, 0.9945219f, 0, -0.10452851f);
                report.Add("Stage 2: re-added Mutant Big Arm at its old spot");
            }
        }
        s2.screamer = null;
        foreach (Transform ch in s2.group.transform)
        {
            if (ch.GetComponentInChildren<Camera>(true) || ch.GetComponentInChildren<Light>(true)) continue;   // Sean's temp camera / light rigs
            bool isScreamer = ch.name.ToLower().Contains("scream");
            var a = Prepare(ch, isScreamer ? screamCtrl : idleCtrl, idleNames, report, "Stage 2");
            if (a) a.GetComponent<ExposurePose>().frozen = false;   // Sean: idles play again (new idle clips)
            if (a && isScreamer) { s2.screamer = a; s2.screamState = screamClip.name; s2.screamAfter = 2f; s2.maxSeconds = 6f; }
        }
        if (!s2.screamer) s2.maxSeconds = 2f;   // Sean removed the Screamer: cut to Stage 3 where the scream would have started
        report.Add(s2.screamer ? $"Stage 2: '{s2.screamer.name}' screams at 2 s, shot ends 0.4 s after the scream" : "Stage 2: no Screamer - shot is 2 s, then straight to Stage 3");

        // ---- Stage 3: giants, the added Infected Male, Slug static ----
        var s3 = dir.shots[2];
        var slugT = SwapInRiggedSlug(s3.group.transform, report);
        if (slugT) { s3.closeUp = slugT; s3.closeUpSeconds = 0.9f; s3.closeUpHold = 1.4f; report.Add("Stage 3: camera pushes in to a close-up of the Slug at the end"); }
        // Bigguy / Blister: their FBX was re-imported after the scene was built, so the old copies' skeletons no longer
        // match the avatar (idle threw them metres away). Replace each with a fresh instance of the current model.
        foreach (var old in s3.group.transform.Cast<Transform>().ToList())
        {
            string n = old.name.ToLower();
            if (!old.gameObject.activeSelf || !(n.Contains("bigguy") || n.Contains("blister"))) continue;
            if (PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject)) continue;          // already fresh
            var an = old.GetComponent<Animator>();
            string path = an && an.avatar ? AssetDatabase.GetAssetPath(an.avatar) : null;
            var src = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!src) { report.Add($"Stage 3: {old.name}: model file not found, left as is"); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, old.gameObject.scene);
            go.name = old.name; go.transform.SetParent(old.parent, false);
            go.transform.SetSiblingIndex(old.GetSiblingIndex());
            go.transform.localPosition = old.localPosition; go.transform.localRotation = old.localRotation; go.transform.localScale = old.localScale;
            old.name = "(old) " + old.name; old.gameObject.SetActive(false);
            report.Add($"Stage 3: {go.name} replaced with a fresh copy of {System.IO.Path.GetFileName(path)} (old one hidden)");
        }
        // Sean: the scale guy isn't needed, the giants read big enough on their own
        foreach (Transform ch in s3.group.transform)
            if (ch.name.StartsWith("Infected Male") && ch.gameObject.activeSelf) { ch.gameObject.SetActive(false); report.Add($"Stage 3: {ch.name} hidden (not needed for scale)"); }
        foreach (Transform ch in s3.group.transform)
        {
            if (!ch.gameObject.activeSelf) continue;
            if (ch.GetComponentInChildren<Camera>(true) || ch.GetComponentInChildren<Light>(true)) continue;   // Sean's temp camera / light rigs
            string n = ch.name.ToLower();
            if (n.Contains("bigguy") || n.Contains("blister")) Prepare(ch, giantCtrl, new[] { Giant + "_Video" }, report, "Stage 3");
            else if (n.Contains("horde_monster") || n.Contains("slug"))
            {
                if (ch.GetComponentInChildren<SkinnedMeshRenderer>(true))
                {   // Sean's rigged Slug: procedural tentacle/arm sway
                    ExposureVideoBuilder.Strip(ch.gameObject);
                    foreach (var an in ch.GetComponentsInChildren<Animator>(true)) an.enabled = false;
                    if (!ch.GetComponent<SlugSway>()) ch.gameObject.AddComponent<SlugSway>();
                    report.Add($"Stage 3: {ch.name} -> SlugSway (tentacles + arms)");
                }
                else report.Add($"Stage 3: {ch.name} -> static (swap in 'Slug Rigged' for tentacle motion)");
            }
            else Prepare(ch, idleCtrl, idleNames, report, "Stage 3");
        }
        if (s3.maxSeconds < 5f) s3.maxSeconds = 5f;
        // Bigguy / Blister: their FBX files were re-saved after the scene was built, which can leave the skinned mesh
        // pointing at a mesh that no longer exists (invisible everywhere). Re-link it from the same model file.
        foreach (var smr in s2.group.GetComponentsInChildren<SkinnedMeshRenderer>(true).Concat(s3.group.GetComponentsInChildren<SkinnedMeshRenderer>(true)))
        {
            if (smr.sharedMesh) continue;
            var an = smr.GetComponentInParent<Animator>(true);
            string path = an && an.avatar ? AssetDatabase.GetAssetPath(an.avatar) : null;
            if (string.IsNullOrEmpty(path)) { report.Add($"{smr.transform.root.name}/{smr.name}: mesh missing and no model file found"); continue; }
            var meshes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToList();
            var m = meshes.FirstOrDefault(x => x.name == smr.name) ?? meshes.OrderByDescending(x => x.vertexCount).FirstOrDefault();
            if (!m) { report.Add($"{an.name}: mesh missing, none in {path}"); continue; }
            smr.sharedMesh = m;
            if (smr.bones.Length != m.bindposes.Length) report.Add($"{an.name}: WARNING bone count {smr.bones.Length} vs mesh {m.bindposes.Length}");
            if (smr.sharedMaterials.All(x => !x))
                smr.sharedMaterials = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Take(Mathf.Max(1, m.subMeshCount)).ToArray();
            report.Add($"{an.name}: re-linked missing mesh '{m.name}' from {System.IO.Path.GetFileName(path)}");
        }
        // Bigguy / Blister vanished in Play: skinned-mesh bounds culling. Recompute bounds every frame for Stage 2 + 3.
        foreach (var smr in s2.group.GetComponentsInChildren<SkinnedMeshRenderer>(true).Concat(s3.group.GetComponentsInChildren<SkinnedMeshRenderer>(true)))
            smr.updateWhenOffscreen = true;

        // anyone in Stage 2/3 outside their portrait camera frame gets slid sideways (same depth) back into view
        for (int k = 1; k <= 2; k++)
        {
            var shot = dir.shots[k];
            var pc = shot.cameraPoint ? shot.cameraPoint.GetComponent<Camera>() : null;
            if (!pc) continue;
            pc.aspect = 1080f / 1920f;
            foreach (Transform ch in shot.group.transform)
            {
                var rs = ch.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0 || ch.GetComponentInChildren<Camera>(true)) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var vp = pc.WorldToViewportPoint(b.center);
                if (vp.z <= 0 || (vp.x > 0.12f && vp.x < 0.88f)) continue;
                var target = pc.ViewportToWorldPoint(new Vector3(vp.x < 0.5f ? 0.22f : 0.78f, vp.y, vp.z));
                var shift = target - b.center; shift.y = 0;
                ch.position += shift;
                report.Add($"Stage {k + 1}: {ch.name} was outside the camera frame, moved {shift.magnitude:0.0} m into view");
            }
        }

        // background horde from the earlier build, if present: off
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name == "Stage 1 Background Horde"))
        { t.gameObject.SetActive(false); report.Add("background horde under " + t.parent.name + " switched off"); }

        EditorUtility.SetDirty(dir);
        EditorSceneManager.MarkSceneDirty(dir.gameObject.scene);
        EditorSceneManager.SaveScene(dir.gameObject.scene);
        Debug.Log("[Exposure Video] shot plan applied\n" + string.Join("\n", report));
        EditorUtility.DisplayDialog("Exposure Video", "Shot plan applied and scene saved.\n\n" + string.Join("\n", report), "OK");
    }

    // strip gameplay bits, give it a humanoid animator with ctrl, idle (no walking)
    static Animator Prepare(Transform ch, AnimatorController ctrl, string[] states, List<string> report, string tag)
    {
        ExposureVideoBuilder.Strip(ch.gameObject);
        var a = ExposureVideoBuilder.HumanoidAnimator(ch);
        if (!a) { report.Add($"{tag}: {ch.name} -> NOT humanoid, left as is"); return null; }
        a.enabled = true;
        a.runtimeAnimatorController = ctrl;
        a.applyRootMotion = false;
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var old in ch.GetComponentsInChildren<ExposurePose>(true)) if (old.gameObject != a.gameObject) Object.DestroyImmediate(old);
        var p = a.GetComponent<ExposurePose>() ? a.GetComponent<ExposurePose>() : a.gameObject.AddComponent<ExposurePose>();
        p.walker = false;
        p.states = states;
        p.clips = null;
        report.Add($"{tag}: {ch.name} -> {ctrl.name}");
        return a;
    }

    // which shot a temp camera belongs to: nearest Stage group (by x, the stages sit 200 m apart)
    static int StageOf(Transform t, ExposureDirector d)
    {
        int best = -1; float bd = 60f;
        for (int i = 1; i < d.shots.Length; i++)
        {
            float dist = Mathf.Abs(t.position.x - d.shots[i].group.transform.position.x);
            if (dist < bd) { bd = dist; best = i; }
        }
        return best;
    }

    static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;
}
