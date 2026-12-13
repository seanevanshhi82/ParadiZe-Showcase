using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Tools > Exposure Video > Build Scene From Open Scene
// Copies the "Stage 1", "Stage 2", "Stage 3" groups from the open scene into a NEW scene
// (Assets/-Scenes 1/Tests/Exposure Video.unity) for recording. The copies are unpacked and stripped of
// gameplay (scripts, NavMesh, physics, audio). Source scene and prefabs are not changed.
//   Stage 1: drunk walks toward the camera (root motion).
//   Stage 2/3: random drunk idles for humanoid ones; others stay as they are (the Slug is static).
public static class ExposureVideoBuilder
{
    const string DrunkDir = "Assets/-Infected/Animation/Drunk/";
    const string OutDir = DrunkDir + "Video/";
    const string ScenePath = "Assets/-Scenes 1/Tests/Exposure Video.unity";
    const float BackgroundBehind = 3.5f;   // Stage 1 rows start ~12.5 m; this puts them ~16 m out, ~9 m behind the Stage 2/3 group
    const string SourceScene = "Assets/-Scenes 1/Tests/Fran vs Infected Test.unity";
    internal static readonly string[] WalkStates = { "zombie_offensive_walk01", "zombie_offensive_walk02", "Zombie_Walk_02_Forward", "Zombie_Walk_F_4_Full_Loop" };   // Sean's walks only
    static readonly string[] IdleStates = { "Drunk Idle", "Drunk Idle 2", "Drunk Idle Variation" };

    [MenuItem("Tools/Exposure Video/Build Scene From Open Scene")]
    static void Build()
    {
        // Always builds from the Fran scene (saved copy on disk), whatever scene is open now.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var src = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        var groups = new GameObject[3];
        for (int i = 0; i < 3; i++)
        {
            groups[i] = src.GetRootGameObjects().FirstOrDefault(g => g.name.Trim() == "Stage " + (i + 1));
            if (!groups[i]) { EditorUtility.DisplayDialog("Exposure Video", $"No root object named \"Stage {i + 1}\" in {src.name}.", "OK"); return; }
        }

        var walkCtrl = MakeController("DrunkWalk", WalkStates);
        var idleCtrl = MakeController("DrunkIdle", IdleStates);

        // new scene first (source is saved, so additive is allowed), then copy straight into it
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var copies = groups.Select(g => { var c = Object.Instantiate(g); c.name = g.name.Trim(); return c; }).ToArray();
        foreach (var c in copies) SceneManager.MoveGameObjectToScene(c, scene);
        SceneManager.SetActiveScene(scene);

        var report = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            var g = copies[i];
            g.transform.SetPositionAndRotation(new Vector3(i * 200f, 0, 0), Quaternion.identity);
            g.transform.localScale = Vector3.one;
            var chars = Enumerable.Range(0, g.transform.childCount).Select(k => g.transform.GetChild(k)).ToList();
            foreach (var ch in chars) Strip(ch.gameObject);
            Layout(i, chars);
            foreach (var ch in chars)
            {
                bool walker = i == 0;
                var anim = HumanoidAnimator(ch);
                if (anim == null)
                {
                    // not humanoid: keep its own animator (its idle) so a rigged one doesn't T-pose; no animator = static (the Slug)
                    var own = ch.GetComponentsInChildren<Animator>().FirstOrDefault(a => a.runtimeAnimatorController);
                    if (own) { own.applyRootMotion = false; own.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
                    foreach (var a in ch.GetComponentsInChildren<Animator>()) if (a != own) a.enabled = false;
                    report.Add($"Stage {i + 1}: {ch.name} -> " + (own ? $"own animation ({own.runtimeAnimatorController.name}), not humanoid" : "static (no skeleton/animator)"));
                    continue;
                }
                anim.enabled = true;
                anim.runtimeAnimatorController = walker ? walkCtrl : idleCtrl;
                anim.applyRootMotion = walker;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var p = anim.gameObject.AddComponent<ExposurePose>();
                p.states = walker ? WalkStates : IdleStates;
                p.walker = walker;
                var ctrl = (AnimatorController)anim.runtimeAnimatorController;
                p.clips = p.states.Select(n => ctrl.layers[0].stateMachine.states.Select(cs => cs.state)
                    .FirstOrDefault(st => st.name == n)?.motion as AnimationClip).ToArray();
                report.Add($"Stage {i + 1}: {ch.name} -> {(walker ? "drunk walk" : "drunk idle")}");
            }
        }

        BuildSet(scene, copies);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorSceneManager.CloseScene(src, true);   // source was saved above; this only unloads it
        AssetDatabase.Refresh();
        Debug.Log("[Exposure Video] built " + ScenePath + "\n" + string.Join("\n", report));
        EditorUtility.DisplayDialog("Exposure Video", "Built " + ScenePath + "\n\n" + string.Join("\n", report) +
            "\n\nPress Play to record frames to the folder set on the Director object.", "OK");
    }

    internal static AnimatorController MakeController(string name, string[] states)
    {
        System.IO.Directory.CreateDirectory(OutDir);
        var path = OutDir + name + ".controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
        foreach (var st in states)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(DrunkDir + st + ".anim") ??
                AssetDatabase.LoadAllAssetsAtPath(DrunkDir + st + ".fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (!clip) { Debug.LogWarning("[Exposure Video] missing clip " + st); continue; }
            sm.AddState(st).motion = clip;
        }
        return ctrl;
    }

    internal static void Strip(GameObject root)
    {
        if (PrefabUtility.IsPartOfPrefabInstance(root))
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(root), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        for (int pass = 0; pass < 4; pass++)   // several passes: RequireComponent blocks some removals until the dependent is gone
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is Animator || c is Renderer || c is MeshFilter || c is LODGroup) continue;
                // scripts, NavMesh, audio, lights/cameras on the character (all Behaviours), physics
                if (c is Behaviour || c is Collider || c is Joint || (c is Rigidbody && pass > 0))
                    Object.DestroyImmediate(c);
            }
    }

    // Returns an Animator with a humanoid avatar, adding one from the mesh's source model if needed.
    internal static Animator HumanoidAnimator(Transform ch)
    {
        foreach (var a in ch.GetComponentsInChildren<Animator>(true))
            if (a.avatar && a.avatar.isHuman) return a;
        var smr = ch.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.sharedMesh && s.rootBone);
        if (!smr) return null;
        var avatar = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(smr.sharedMesh)).OfType<Avatar>().FirstOrDefault(v => v.isHuman);
        if (!avatar) return null;
        // the model root is the lowest common parent of the mesh object and its skeleton
        var anc = new HashSet<Transform>();
        for (var t = smr.transform; t; t = t.parent) anc.Add(t);
        var root = smr.rootBone;
        while (root && !anc.Contains(root)) root = root.parent;
        if (!root) root = ch;
        var anim = root.GetComponent<Animator>();   // no ?? : Unity's fake null would slip through
        if (!anim) anim = root.gameObject.AddComponent<Animator>();
        anim.avatar = avatar;
        return anim;
    }

    // Stage 1: a tight two-row clump 12.5-14 m from the camera, facing it. Stage 2/3: a row facing the camera,
    // biggest one in the middle (Stage 3: the Slug in the middle, slightly behind the other two).
    static void Layout(int stage, List<Transform> chars)
    {
        var face = Quaternion.Euler(0, 180, 0);   // camera sits at z=0 looking +z
        var rnd = new System.Random(11 + stage);
        if (stage == 0)
        {
            for (int k = 0; k < chars.Count; k++)
            {
                int row = k % 2, col = k / 2, inRow = (chars.Count + 1 - row) / 2;
                float x = (col - (inRow - 1) / 2f) * 0.75f + (row == 1 ? 0.38f : 0) + (float)(rnd.NextDouble() - 0.5) * 0.2f;
                float z = 12.5f + row * 0.9f + (float)rnd.NextDouble() * 0.5f;
                chars[k].localPosition = new Vector3(x, 0, z);
                chars[k].localRotation = face * Quaternion.Euler(0, (float)(rnd.NextDouble() - 0.5) * 8f, 0);
            }
            return;
        }
        var sized = chars.OrderByDescending(c => IsSlug(c) ? 1 : 0).ThenByDescending(c => Size(c).magnitude).ToList();
        var order = new List<Transform>();   // biggest in the middle
        foreach (var c in sized) { if (order.Count % 2 == 0) order.Add(c); else order.Insert(0, c); }
        float cursor = 0; var widths = order.Select(c => Mathf.Max(0.8f, Size(c).x)).ToList();
        float total = widths.Sum() + 0.3f * (order.Count - 1);
        for (int k = 0; k < order.Count; k++)
        {
            float x = -total / 2 + cursor + widths[k] / 2; cursor += widths[k] + 0.3f;
            bool mid = k == order.Count / 2;
            order[k].localPosition = new Vector3(x, 0, 6f + (mid ? 0.8f : 0));
            order[k].localRotation = face * Quaternion.Euler(0, mid ? 0 : (x < 0 ? 12f : -12f), 0);
        }
    }

    static bool IsSlug(Transform t) =>
        t.name.Contains("Slug") || t.name.Contains("Horde_Monster") ||
        t.GetComponentsInChildren<MeshFilter>().Any(m => m.sharedMesh && AssetDatabase.GetAssetPath(m.sharedMesh).Contains("/Slug/"));

    static Vector3 Size(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return Vector3.one;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b.size;
    }

    static void BuildSet(Scene scene, GameObject[] groups)
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.10f, 0.11f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Color.black; RenderSettings.fogStartDistance = 10; RenderSettings.fogEndDistance = 32;

        var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.05f, 0.045f, 0.045f) };
        floorMat.SetFloat("_Smoothness", 0.25f);
        AssetDatabase.CreateAsset(floorMat, OutDir + "ExposureFloor.mat");

        var sets = new GameObject[groups.Length];
        for (int i = 0; i < groups.Length; i++)
        {
            var o = groups[i].transform.position;
            var set = new GameObject($"Set {i + 1}").transform; set.position = o; sets[i] = set.gameObject;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.name = "Floor"; floor.transform.SetParent(set, false); floor.transform.localPosition = new Vector3(0, 0, 8); floor.transform.localScale = new Vector3(6, 1, 6);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            Light(set, "Key Spot", LightType.Spot, new Vector3(0, 7, 1), new Vector3(55, 0, 0), new Color(1f, 0.93f, 0.82f), 90, 70, 30);
            Light(set, "Red Rim", LightType.Spot, new Vector3(0, 4, 16), new Vector3(20, 180, 0), new Color(1f, 0.15f, 0.08f), 60, 80, 30);
            Light(set, "Green Fill", LightType.Point, new Vector3(-4, 2, 4), Vector3.zero, new Color(0.35f, 1f, 0.45f), 2.5f, 0, 10);
            if (i > 0 && false)   // background horde: off (Sean wants Stage 2/3 on their own)
            {
                // Stage 1 horde shuffling toward the camera behind this stage's group (part of the set, so it only shows in this shot)
                var bg = Object.Instantiate(groups[0], set);
                bg.name = "Stage 1 Background Horde";
                bg.transform.localPosition = new Vector3(0, 0, BackgroundBehind);
                bg.transform.localRotation = Quaternion.identity;
            }
        }

        var camGo = new GameObject("Video Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.fieldOfView = 55; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200;
        camGo.tag = "MainCamera";
        camGo.transform.SetPositionAndRotation(new Vector3(0, 0, 3.65f), Quaternion.identity);   // Sean's Stage 1 start (2026-12-08)

        var dir = new GameObject("Exposure Director").AddComponent<ExposureDirector>();
        dir.cam = cam;
        dir.shots = new[]
        {
            new ExposureDirector.Shot { name = "Stage 1", group = groups[0], set = sets[0], walkers = true, maxSeconds = 12f, minSeconds = 4f },
            new ExposureDirector.Shot { name = "Stage 2", group = groups[1], set = sets[1], maxSeconds = 6f },
            new ExposureDirector.Shot { name = "Stage 3", group = groups[2], set = sets[2], maxSeconds = 7f },
        };
    }

    static void Light(Transform parent, string name, LightType type, Vector3 pos, Vector3 euler, Color c, float intensity, float angle, float range)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent, false); l.transform.localPosition = pos; l.transform.localEulerAngles = euler;
        l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.Soft;
        if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.6f; }
    }
}
