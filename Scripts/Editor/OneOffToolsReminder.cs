#if UNITY_EDITOR
// One-off tools reminder (Claude 2026-11-19, Sean's rule: one-off menu tools are removed once they have been run).
// Lists the one-off ParadiZe menu tools that have NOT been run yet and pops up once per editor session while any are left.
// Menu: ParadiZe > One-Off Tools Reminder.
// To add a new one-off tool: add an entry to Tools with its menu path and a check that is true once it has been run.
// When an entry shows as done, its menu item gets removed (ask Claude) and the entry is deleted from this list.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ParadiZe.EditorTools
{
    [InitializeOnLoad]
    public class OneOffToolsReminder : EditorWindow
    {
        struct Tool { public string Menu, What; public Func<bool> Done; }

        const string HumanAC = "Assets/Malbers Animations/Common/Human Anims/AC Human v6.controller";
        const string FranPath = "Assets/-   Hilton Head Island/-   Main/Fran.prefab";

        static readonly Tool[] Tools =
        {
        };

        static OneOffToolsReminder()
        {
            if (SessionState.GetBool("ParadiZe.OneOffReminderShown", false)) return;
            EditorApplication.delayCall += () =>
            {
                SessionState.SetBool("ParadiZe.OneOffReminderShown", true);
                if (Pending().Any()) Open();
            };
        }

        static Tool[] Pending()
        {
            return Tools.Where(t => { try { return !t.Done(); } catch { return true; } }).ToArray();
        }

        static bool HasModesStateMachine(string name)
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(HumanAC);
            var l = c != null ? c.layers.FirstOrDefault(x => x.name == "Modes (Full Body)") : null;
            return l != null && l.stateMachine.stateMachines.Any(s => s.stateMachine.name == name);
        }

        [MenuItem("ParadiZe/One-Off Tools Reminder", priority = 1)]
        public static void Open()
        {
            var w = GetWindow<OneOffToolsReminder>(true, "One-Off Tools Not Run Yet");
            w.minSize = new Vector2(460, 160);
        }

        void OnGUI()
        {
            var pending = Pending();
            EditorGUILayout.HelpBox(pending.Length == 0
                ? "All one-off tools have been run. Ask Claude to remove any that are still in the menu."
                : "These one-off tools haven't been run yet. Once you run one, Claude removes it from the menu.", MessageType.Info);
            foreach (var t in pending)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent(t.Menu.Replace("ParadiZe/", ""), t.What), EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("Run", GUILayout.Width(60))) { EditorApplication.ExecuteMenuItem(t.Menu); Repaint(); }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField(t.What, EditorStyles.miniLabel);
                GUILayout.Space(4);
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close (remind me next time Unity opens)")) Close();
        }
    }
}
#endif
