// ParadiZe combat feel setup menus (Claude 2026-11-18). ParadiZe > Combat > Feel > ...
//  Create Default Assets          - trail materials + Human / Infected Hit Feel profiles (Malbers blood effects) in -Scripts/-Combat/Feel
//  Add Gun Feel To Gun Prefabs    - every MShootable prefab under Assets/-Weapon and Fran's V6 Test folder (bows skipped), preset from V6 type
//  Add Melee Feel To Melee Prefabs- every MMelee prefab under Assets/-Weapon
//  Add Auto Attach To Open Scene  - a "Combat Feel" object that adds the components at runtime to everything in the scene
//  Build Combat Feel Test Scene   - copies Targeting Test, adds infected + Auto Attach -> -Scenes 1/Tests/Combat Feel Test.unity
// Prefabs are copied to _backups/combat-feel-<date>/ before they are changed. Prefabs that already have the component are skipped.
using System.IO;
using MalbersAnimations.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ParadiZe.Combat.Feel.EditorTools
{
    public static class CombatFeelSetup
    {
        public const string Root = "Assets/-Scripts/-Combat/Feel";
        const string Mats = Root + "/Materials", Profiles = Root + "/Profiles";
        const string BulletTrailPath = Mats + "/Bullet Trail.mat", WeaponTrailPath = Mats + "/Weapon Trail.mat";
        const string HumanPath = Profiles + "/Human Hit Feel.asset", InfectedPath = Profiles + "/Infected Hit Feel.asset";
        const string MalbersFlash = "Assets/Malbers Animations/Common/Prefabs/Weapons/Projectiles/Muzzle Flash.prefab";
        const string MalbersBlood = "Assets/Malbers Animations/Common/Particles/Prefabs/Hit Effect Blood.prefab";
        const string MalbersBloodBullet = "Assets/Malbers Animations/Common/Particles/Prefabs/Hit Effect Blood Bullet.prefab";
        const string TestScene = "Assets/-Scenes 1/Tests/Combat Feel Test.unity", BaseScene = "Assets/-Scenes 1/Tests/Targeting Test.unity";

        static string BackupDir => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "_backups", "combat-feel-" + System.DateTime.Now.ToString("yyyy-MM-dd"));

        static void Backup(string assetPath)
        {
            var full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            var dst = Path.Combine(BackupDir, assetPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (!File.Exists(dst)) { File.Copy(full, dst); if (File.Exists(full + ".meta")) File.Copy(full + ".meta", dst + ".meta", true); }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Material MakeTrailMat(string path, Color tint)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            m = new Material(sh) { name = Path.GetFileNameWithoutExtension(path) };
            if (m.HasProperty("_Surface")) { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); }   // transparent, additive
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static HitFeelProfile MakeProfile(string path, bool infected)
        {
            var p = AssetDatabase.LoadAssetAtPath<HitFeelProfile>(path);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<HitFeelProfile>();
            p.bloodPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MalbersBloodBullet);
            p.heavyBloodPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MalbersBlood);
            if (infected)
            {
                p.flashColor = new Color(1f, 0.85f, 0.8f);
                p.heavy.knockback = 0.75f;      // infected are lighter on their feet than a braced survivor
                p.voiceChance = 0.35f;
            }
            else
            {
                p.light.knockback = 0.05f; p.medium.knockback = 0.18f; p.heavy.knockback = 0.45f;
                p.voiceChance = 0.6f;
            }
            AssetDatabase.CreateAsset(p, path);
            return p;
        }

        public const string PelletPath = Root + "/Resources/Pellet.prefab";

        /// <summary> Resources/Pellet.prefab: a tiny dark sphere (no collider) + short hot trail + Shotgun Pellet. </summary>
        static void MakePellet()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PelletPath) != null) return;
            EnsureFolder(Root + "/Resources");
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Pellet";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.03f;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var bodyMat = AssetDatabase.LoadAssetAtPath<Material>(Mats + "/Pellet.mat");
            if (bodyMat == null && lit != null) { bodyMat = new Material(lit) { name = "Pellet" }; bodyMat.SetColor("_BaseColor", new Color(0.25f, 0.24f, 0.22f)); AssetDatabase.CreateAsset(bodyMat, Mats + "/Pellet.mat"); }
            if (bodyMat != null) mr.sharedMaterial = bodyMat;
            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(BulletTrailPath);
            tr.time = 0.05f; tr.widthMultiplier = 0.025f; tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            tr.minVertexDistance = 0.05f; tr.autodestruct = false; tr.emitting = false;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.colorGradient = GunFeel.DefaultTrailGradient();
            go.AddComponent<ShotgunPellet>();
            PrefabUtility.SaveAsPrefabAsset(go, PelletPath);
            Object.DestroyImmediate(go);
        }

        // Menu "ParadiZe/Combat/Feel/Create Default Assets" removed 2026-11-19 (already run / covered by Character Setup); method kept.
        public static void CreateDefaults()
        {
            EnsureFolder(Mats); EnsureFolder(Profiles);
            MakeTrailMat(BulletTrailPath, new Color(1f, 0.85f, 0.55f, 1f));
            MakeTrailMat(WeaponTrailPath, new Color(0.85f, 0.9f, 1f, 0.8f));
            MakeProfile(HumanPath, false);
            MakeProfile(InfectedPath, true);
            MakePellet();
            if (AssetDatabase.LoadAssetAtPath<GunBalance>(Root + "/Resources/Gun Balance.asset") == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GunBalance>(), Root + "/Resources/Gun Balance.asset");
            AssetDatabase.SaveAssets();
            Debug.Log("[CombatFeel] default assets ready in " + Root);
        }

        static string[] GunFolders => new[] { "Assets/-Weapon", "Assets/-   Hilton Head Island/-   Main/Fran/V6 Test" };

        [MenuItem("ParadiZe/Combat/Feel/Add Gun Feel To Gun Prefabs", priority = 301)]
        public static string AddGunFeelToPrefabs()
        {
            CreateDefaults();
            var trail = AssetDatabase.LoadAssetAtPath<Material>(BulletTrailPath);
            var flash = AssetDatabase.LoadAssetAtPath<GameObject>(MalbersFlash);
            int n = 0; var log = new System.Text.StringBuilder();
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", GunFolders))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var s = asset != null ? asset.GetComponent<MShootable>() : null;
                if (s == null || s is MBow || asset.GetComponent<GunFeel>() != null) continue;
                Backup(path);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var gs = root.GetComponent<MShootable>();
                    var f = root.AddComponent<GunFeel>();
                    f.gun = gs; f.ApplyPresetFromV6Type(); f.trailMaterial = trail;
                    var mp = root.transform.Find("Muzzle Point");
                    f.muzzlePoint = mp;                                  // null = the gun's Aim Origin (already at the barrel)
                    f.muzzleFlashPrefab = root.transform.Find("Muzzle Flash") != null ? null : flash;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    n++; log.AppendLine($"{path}: {f.preset}");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Debug.Log($"[CombatFeel] Gun Feel added to {n} gun prefabs (backups in {BackupDir}).\n{log}");
            return $"{n} guns\n{log}";
        }

        [MenuItem("ParadiZe/Combat/Feel/Add Melee Feel To Melee Prefabs", priority = 302)]
        public static string AddMeleeFeelToPrefabs()
        {
            CreateDefaults();
            var trail = AssetDatabase.LoadAssetAtPath<Material>(WeaponTrailPath);
            int n = 0; var log = new System.Text.StringBuilder();
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/-Weapon" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponent<MMelee>() == null || asset.GetComponent<MeleeFeel>() != null) continue;
                Backup(path);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var f = root.AddComponent<MeleeFeel>(); f.weapon = root.GetComponent<MMelee>(); f.trailMaterial = trail;
                    PrefabUtility.SaveAsPrefabAsset(root, path); n++; log.AppendLine(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Debug.Log($"[CombatFeel] Melee Feel added to {n} melee prefabs.\n{log}");
            return $"{n} melee\n{log}";
        }

        static CombatFeelAutoAttach MakeAutoAttach()
        {
            CreateDefaults();
            var go = new GameObject("Combat Feel");
            var a = go.AddComponent<CombatFeelAutoAttach>();
            a.humanProfile = AssetDatabase.LoadAssetAtPath<HitFeelProfile>(HumanPath);
            a.infectedProfile = AssetDatabase.LoadAssetAtPath<HitFeelProfile>(InfectedPath);
            a.muzzleFlashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MalbersFlash);
            a.bulletTrailMaterial = AssetDatabase.LoadAssetAtPath<Material>(BulletTrailPath);
            a.weaponTrailMaterial = AssetDatabase.LoadAssetAtPath<Material>(WeaponTrailPath);
            return a;
        }

        [MenuItem("ParadiZe/Combat/Feel/Add Auto Attach To Open Scene", priority = 320)]
        public static void AddAutoAttachToScene()
        {
            if (Object.FindAnyObjectByType<CombatFeelAutoAttach>() != null) { Debug.Log("[CombatFeel] scene already has a Combat Feel Auto Attach."); return; }
            var a = MakeAutoAttach();
            Undo.RegisterCreatedObjectUndo(a.gameObject, "Add Combat Feel");
            EditorSceneManager.MarkSceneDirty(a.gameObject.scene);
            Selection.activeObject = a.gameObject;
        }

        // Menu "ParadiZe/Combat/Feel/Build Combat Feel Test Scene" removed 2026-11-19 (already run / covered by Character Setup); method kept.
        public static string BuildTestScene()
        {
            CreateDefaults();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScene) == null && !AssetDatabase.CopyAsset(BaseScene, TestScene))
                return "could not copy " + BaseScene;
            var scene = EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Additive);
            try
            {
                var prev = EditorSceneManager.GetActiveScene();
                EditorSceneManager.SetActiveScene(scene);
                bool has = false;
                foreach (var r in scene.GetRootGameObjects()) if (r.GetComponentInChildren<CombatFeelAutoAttach>(true) != null) has = true;
                if (!has) MakeAutoAttach();

                // a few infected in front of the player (stage 1 with ragdoll + Malbers damage bridge)
                Vector3 origin = Vector3.zero;
                foreach (var r in scene.GetRootGameObjects())
                {
                    var an = r.GetComponentInChildren<MalbersAnimations.Controller.MAnimal>(true);
                    if (an != null && an.isPlayer.Value) { origin = an.transform.position; break; }
                }
                int placed = 0;
                foreach (var r in scene.GetRootGameObjects()) if (r.name.StartsWith("Feel Test Infected")) placed++;
                if (placed == 0)
                {
                    GameObject inf = null;
                    foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/-Infected/-Stage 1" }))
                    {
                        var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));
                        if (go != null && go.GetComponent<RagdollDeathSwitch>() != null && go.GetComponent<InfectedBehavior>() != null) { inf = go; break; }
                    }
                    if (inf != null)
                        for (int i = 0; i < 3; i++)
                        {
                            var o = (GameObject)PrefabUtility.InstantiatePrefab(inf, scene);
                            o.name = "Feel Test Infected " + (i + 1);
                            o.transform.position = origin + new Vector3(-3f + i * 3f, 0f, 5f);
                            o.transform.rotation = Quaternion.LookRotation(Vector3.back);
                        }
                }
                EditorSceneManager.SaveScene(scene);
                if (prev.IsValid()) EditorSceneManager.SetActiveScene(prev);
                return "built " + TestScene;
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
