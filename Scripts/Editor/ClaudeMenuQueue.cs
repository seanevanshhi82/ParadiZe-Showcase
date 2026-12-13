using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Runs Unity menu items for Claude (who can't click menus). Does nothing unless Logs/claude_menu_queue.txt exists.
// One menu path per line, run top to bottom after a compile, once Unity is idle (not playing/compiling/importing).
// Each line is removed before it runs (so a crash/reload never repeats it) and logged to Logs/claude_menu_queue_done.txt.
// A line "WAIT" stops the queue there until the next compile (lets reimports/recompiles settle between tools).
public static class ClaudeMenuQueue
{
    const string Queue = "Logs/claude_menu_queue.txt", Done = "Logs/claude_menu_queue_done.txt";

    [InitializeOnLoadMethod]
    static void Init() { if (File.Exists(Queue)) EditorApplication.delayCall += Step; }

    static void Step()
    {
        if (!File.Exists(Queue)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        { EditorApplication.delayCall += Step; return; }
        var lines = File.ReadAllLines(Queue).Where(l => l.Trim().Length > 0).ToList();
        if (lines.Count == 0) { File.Delete(Queue); return; }
        string item = lines[0].Trim();
        lines.RemoveAt(0);
        if (lines.Count == 0) File.Delete(Queue); else File.WriteAllLines(Queue, lines);
        if (item == "WAIT") { File.AppendAllText(Done, $"[{System.DateTime.Now:HH:mm:ss}] WAIT (resumes after next compile)\n"); return; }
        bool ok;
        try { ok = EditorApplication.ExecuteMenuItem(item); }
        catch (System.Exception e) { ok = false; Debug.LogException(e); }
        File.AppendAllText(Done, $"[{System.DateTime.Now:HH:mm:ss}] {(ok ? "ran" : "NOT FOUND/FAILED")}  {item}\n");
        Debug.Log($"[Claude menu queue] {(ok ? "ran" : "FAILED")}: {item}");
        if (File.Exists(Queue)) EditorApplication.delayCall += Step;
    }
}
