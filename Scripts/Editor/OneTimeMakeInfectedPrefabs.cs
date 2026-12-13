// ONE-TIME TOOL (Lois): sets rigged source infected models to Humanoid and makes prefabs in Assets/-Infected.
// Deletes itself after running. Backup of the original .meta files: C:\\Users\\Sean\\Unity\\_backups\\infected_prefabs_20261118_083733
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class OneTimeMakeInfectedPrefabs
{
    static readonly string[] Models =
    {
            "Assets/-Infected/Infected/-Source/3 Skin Infected/Infected Male.fbx",
            "Assets/-Infected/Infected/-Source/3 Skin Infected 2/Infected Dr .fbx",
            "Assets/-Infected/Infected/-Source/6 pck infected/Bald Infected.fbx",
            "Assets/-Infected/Infected/-Source/6 pck infected/Big arm.fbx",
            "Assets/-Infected/Infected/-Source/6 pck infected/Boil Arm.fbx",
            "Assets/-Infected/Infected/-Source/6 pck infected/Fatman.fbx",
            "Assets/-Infected/Infected/-Source/6 pck infected/Mutant Arm.fbx",
            "Assets/-Infected/Infected/-Source/6 pck infected/Old Women.fbx",
            "Assets/-Infected/Infected/-Source/Big Infected 1/Big Infected/Big Infected.fbx",
            "Assets/-Infected/Infected/-Source/Big Infected 1/Big Infected/Big Infected_DEF.fbx",
            "Assets/-Infected/Infected/-Source/Infected Big arm/Plague arm.fbx",
            "Assets/-Infected/Infected/-Source/Infected Mutant/Stage Two Infected.fbx",
            "Assets/-Infected/Infected/-Source/Screamer/Screamer 2.fbx",
            "Assets/-Infected/Infected/-Source/Screamer/Screamer.fbx",
            "Assets/-Infected/Infected/-Source/Screamer2/Screamer2.fbx",
            "Assets/-Infected/Infected/-Source/Young Infected 1/a_highly_realistic_ma_0702104916_texture.fbx",
            "Assets/-Infected/Infected/-Source/Z-Nurse/a_highly_realistic_fe_0707090925_texture 1.fbx",
            "Assets/-Infected/Infected/-Source/Z-Nurse/female women nurse.fbx",
    };

    [MenuItem("Tools/ParadiZe/One-Time/Make Prefabs For Unstaged Infected")]
    static void Run()
    {
        if (!EditorUtility.DisplayDialog("Make Infected Prefabs",
            "Set " + Models.Length + " rigged source models to Humanoid and create prefabs in Assets/-Infected?\n\nThis tool deletes itself afterwards.", "Run", "Cancel")) return;

        var log = new StringBuilder();
        int made = 0;
        try
        {
            for (int i = 0; i < Models.Length; i++)
            {
                string path = Models[i];
                EditorUtility.DisplayProgressBar("Make Infected Prefabs", Path.GetFileName(path), (float)i / Models.Length);
                try
                {
                    var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (imp == null) { log.AppendLine("SKIP (not found): " + path); continue; }

                    if (imp.animationType != ModelImporterAnimationType.Human || imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                    {
                        imp.animationType = ModelImporterAnimationType.Human;
                        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                        imp.SaveAndReimport();
                    }

                    Avatar avatar = null;
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Avatar a) avatar = a;
                    bool human = avatar != null && avatar.isValid && avatar.isHuman;

                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (model == null || model.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
                    { log.AppendLine("SKIP (no skinned mesh): " + path + (human ? "" : "  [humanoid avatar FAILED]")); continue; }

                    string name = Path.GetFileNameWithoutExtension(path).Trim();
                    string dest = AssetDatabase.GenerateUniqueAssetPath("Assets/-Infected/" + name + ".prefab");
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    inst.name = name;
                    var anim = inst.GetComponent<Animator>();
                    if (anim != null && avatar != null) anim.avatar = avatar;
                    PrefabUtility.SaveAsPrefabAsset(inst, dest);
                    Object.DestroyImmediate(inst);
                    made++;
                    log.AppendLine((human ? "OK " : "OK, BUT HUMANOID AVATAR FAILED (check Rig tab) ") + dest + "  <-  " + path);
                }
                catch (System.Exception e) { log.AppendLine("ERROR " + path + ": " + e.Message); }
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        File.WriteAllText("Assets/-Infected/_MakeInfectedPrefabs_report.txt", log.ToString());
        Debug.Log("[Make Infected Prefabs] Made " + made + " prefabs.\n" + log);
        AssetDatabase.Refresh();

        // one-time tool: remove itself
        var self = AssetDatabase.FindAssets("OneTimeMakeInfectedPrefabs t:MonoScript");
        foreach (var g in self) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
        EditorUtility.DisplayDialog("Make Infected Prefabs", "Made " + made + " prefabs. Report: Assets/-Infected/_MakeInfectedPrefabs_report.txt", "OK");
    }
}
