// Squad Commands HUD builder (2026-11-18 Claude, ported from ZTopia's FullSetupSurvivor.SquadCommands.cs).
// ZTopia added the menu to its Scene Manager prefab's HUD canvas; ParadiZe has no Scene Manager, so this makes a standalone prefab:
//   Assets/-Scripts/-Squad/Squad Commands HUD.prefab
//     Squad Commands HUD  (Canvas, Screen Space Overlay, 1920 x 1080 scaler, sort order 100)
//       Squad Commands    (full screen, SquadCommandMenu script)
//         Dim             (black full-screen image, faded in to ~35% while the menu is up)
//         SquadControls   (the Squad Orders card, Assets/-Scripts/-Squad/UI/SquadControls.png, centre of the screen at 2x)
//
//   (Build menu removed 2026-11-19) Build() still (re)builds the prefab. Safe to repeat: only adds what is missing, never moves
//                                                   or resizes anything you already placed.
//   ParadiZe > Squad > Add Squad Commands HUD To Scene - drops the prefab into the open scene (once).
using ParadiZe.Squad;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ParadiZe.EditorTools
{
    public static class SquadCommandsHudBuilder
    {
        public const string PrefabPath = "Assets/-Scripts/-Squad/Squad Commands HUD.prefab";
        public const string CardArt = "Assets/-Scripts/-Squad/UI/SquadControls.png";
        public const string MainInputsPath = "Assets/-Scripts/MainInputs.inputactions";
        private const string MenuName = "Squad Commands", CardName = "SquadControls";

        // Menu item removed 2026-11-19 (prefab already built; Add To Scene rebuilds it if missing).
        public static void BuildMenu() => Debug.Log("[Squad Commands] " + Build());

        [MenuItem("ParadiZe/Squad/Add Squad Commands HUD To Scene", priority = 11)]
        public static void AddToSceneMenu() => Debug.Log("[Squad Commands] " + AddToScene());

        /// <summary> Builds / repairs the prefab. Returns what it did. </summary>
        public static string Build()
        {
            var added = new System.Collections.Generic.List<string>();
            GameObject root;
            bool isNew = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null;
            root = isNew ? new GameObject("Squad Commands HUD", typeof(RectTransform)) : PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                root.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5;
                var canvas = root.GetComponent<Canvas>();
                if (canvas == null)
                {
                    canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
                    var sc = root.AddComponent<CanvasScaler>();
                    sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
                    added.Add("Canvas");
                }

                var menuT = root.transform.Find(MenuName);
                if (menuT == null)
                {
                    var go = new GameObject(MenuName, typeof(RectTransform)); go.layer = root.layer;
                    go.transform.SetParent(root.transform, false); Stretch((RectTransform)go.transform);
                    menuT = go.transform; added.Add(MenuName);
                }
                var menu = menuT.GetComponent<SquadCommandMenu>();
                if (menu == null) { menu = menuT.gameObject.AddComponent<SquadCommandMenu>(); added.Add("SquadCommandMenu script"); }

                var dimT = menuT.Find("Dim");
                if (dimT == null)
                {
                    var go = new GameObject("Dim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); go.layer = root.layer;
                    go.transform.SetParent(menuT, false); go.transform.SetAsFirstSibling(); Stretch((RectTransform)go.transform);
                    var img = go.GetComponent<Image>(); img.color = new Color(0f, 0f, 0f, 0f); img.raycastTarget = false;
                    go.SetActive(false); dimT = go.transform; added.Add("Dim");
                }
                var dimImg = dimT.GetComponent<Image>(); if (dimImg == null) dimImg = dimT.gameObject.AddComponent<Image>();

                if (AssetImporter.GetAtPath(CardArt) is TextureImporter ti && (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single))
                { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.SaveAndReimport(); }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardArt);
                var cardT = menuT.Find(CardName);
                if (cardT == null)
                {
                    var go = new GameObject(CardName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); go.layer = root.layer;
                    go.transform.SetParent(menuT, false); go.transform.SetAsLastSibling();
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = sprite != null ? sprite.rect.size * 2f : new Vector2(892f, 500f);
                    var img = go.GetComponent<Image>(); img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false;
                    go.SetActive(false); cardT = go.transform; added.Add(CardName + " card");
                }
                else
                {
                    var img = cardT.GetComponent<Image>(); if (img == null) img = cardT.gameObject.AddComponent<Image>();
                    if (img.sprite == null) { img.sprite = sprite; img.preserveAspect = true; }
                }

                if (menu.card == null) menu.card = cardT.gameObject;
                if (menu.dim == null) menu.dim = dimImg;
                if (menu.commandInputs == null) menu.commandInputs = AssetDatabase.LoadAssetAtPath<InputActionAsset>(MainInputsPath);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return PrefabPath + ": " + (added.Count > 0 ? "added " + string.Join(", ", added) : "already there, wiring checked") +
                       (sprite == null ? " | MISSING " + CardArt : "") + (menu.commandInputs == null ? " | MISSING " + MainInputsPath : "");
            }
            finally
            {
                if (isNew) Object.DestroyImmediate(root); else PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary> Puts the prefab in the open scene (once). </summary>
        public static string AddToScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Build(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath); }
            if (prefab == null) return "could not build " + PrefabPath;
            if (Object.FindAnyObjectByType<SquadCommandMenu>(FindObjectsInactive.Include) != null) return "scene already has a Squad Commands menu";
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(inst, "Add Squad Commands HUD");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(inst.scene);
            return "added to " + inst.scene.name + " (save the scene to keep it)";
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
        }
    }
}
