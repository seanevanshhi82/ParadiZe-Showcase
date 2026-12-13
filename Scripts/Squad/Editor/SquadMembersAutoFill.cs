// Squad members auto-fill (2026-11-21 Claude, Sean's ask): in the editor, whenever the hierarchy changes, every Squad Manager with a
// Members Parent (Player Squad, Allied Squad, Neutral Squad, Hostile Squad under the Scene Manager) refills its Members list from the
// characters under that parent. Drop a character under "Hostile Squad" and it is a Hostile squad member. Runtime sync is in SquadManager.
using ParadiZe.Squad;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.EditorTools
{
    [InitializeOnLoad]
    public static class SquadMembersAutoFill
    {
        static SquadMembersAutoFill() { EditorApplication.hierarchyChanged -= Sync; EditorApplication.hierarchyChanged += Sync; }

        static void Sync()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var m in Object.FindObjectsByType<SquadManager>(FindObjectsInactive.Include))
            {
                if (m.membersParent == null || EditorUtility.IsPersistent(m)) continue;
                Undo.RecordObject(m, "Squad members");
                if (m.FillFromParent()) { EditorUtility.SetDirty(m); PrefabUtility.RecordPrefabInstancePropertyModifications(m); }
            }
        }
    }
}
