using UnityEditor;
using UnityEngine;

namespace ParadiZe.Interact.EditorTools
{
    /// <summary>
    /// (Claude 2026-11-26) ParadiZe > Level > Make Working Door From Selected: select a door frame prefab and a door prefab
    /// (the one with "frame" in its name is the frame) and it saves a new "Working Door" prefab next to the door:
    /// root (ParadiZeDoor) > frame (Mesh Collider added) + door (matches the frame's rotation, as in the Z Source sample
    /// scene) + Interact Zone (trigger, Item layer, Malbers MInteract). The source prefabs are not changed.
    /// </summary>
    public static class DoorBuilder
    {
        [MenuItem("ParadiZe/Level/Make Working Door From Selected (Frame + Door)")]
        static void FromSelection()
        {
            GameObject frame = null, door = null;
            foreach (var o in Selection.gameObjects)
            {
                var src = PrefabUtility.IsPartOfPrefabAsset(o) ? o : PrefabUtility.GetCorrespondingObjectFromOriginalSource(o);
                if (src == null) continue;
                if (src.name.ToLower().Contains("frame")) frame = src; else door = src;
            }
            if (frame == null || door == null)
            {
                EditorUtility.DisplayDialog("Make Working Door", "Select two prefabs: a door frame (name has 'frame') and a door.", "OK");
                return;
            }
            var path = Build(frame, door, null);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        /// <summary> Builds and saves the prefab, returns its path. path == null: "Working Door.prefab" next to the door. </summary>
        public static string Build(GameObject framePrefab, GameObject doorPrefab, string path)
        {
            if (string.IsNullOrEmpty(path))
                path = AssetDatabase.GenerateUniqueAssetPath(System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(doorPrefab)).Replace('\\', '/') + "/Working Door.prefab");
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            try
            {
                var f = (GameObject)PrefabUtility.InstantiatePrefab(framePrefab, root.transform);
                var d = (GameObject)PrefabUtility.InstantiatePrefab(doorPrefab, root.transform);
                f.transform.localPosition = Vector3.zero;
                d.transform.localPosition = Vector3.zero;
                d.transform.localRotation = f.transform.localRotation;
                if (f.GetComponentInChildren<Collider>() == null)
                    foreach (var mf in f.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>();
                if (d.GetComponentInChildren<Collider>() == null)
                {
                    var mf = d.GetComponentInChildren<MeshFilter>();
                    if (mf != null) { mf.gameObject.AddComponent<BoxCollider>(); var rb = mf.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false; }
                }
                var door = root.AddComponent<ParadiZeDoor>();
                door.leaf = d.transform;
                door.BuildZone();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
            return path;
        }
    }
}
