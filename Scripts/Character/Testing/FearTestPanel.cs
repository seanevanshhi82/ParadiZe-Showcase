// Fear & Stress test panel (2026-12-13 Claude). On-screen panel for trying the ported CharacterStats / FearSensor / Afflictions in Play mode.
// Add it with ParadiZe > Testing > Add Fear & Stress Test Panel (fills the fear / affliction / remedy lists for you). F8 shows / hides it.
// Watches the player survivor (or Target). Shows Stress (state), Hope, Trauma, fears held and fears firing right now, afflictions and their
// effects. Buttons: give a fear, fire a held fear, gunshot nearby, add affliction, use remedy, reset. Test tool only - remove before release.
using System.Collections.Generic;
using MalbersAnimations.Controller;
using ParadiZe.Animals;
using ParadiZe.CameraSystem;
using UnityEngine;

namespace ItsNotSoBad
{
    public class FearTestPanel : MonoBehaviour
    {
        [Tooltip("Survivor to watch. Empty = the player.")]
        public GameObject target;
        public KeyCode toggleKey = KeyCode.F8;
        public bool show = true;
        public List<FearDefinition> fears = new List<FearDefinition>();
        public List<AfflictionDefinition> afflictions = new List<AfflictionDefinition>();
        public List<RemedyDefinition> remedies = new List<RemedyDefinition>();

        private int fearPick, affPick, remPick, sevPick = 2;
        private Vector2 scroll;
        private static readonly string[] Sev = { "Uneasy", "Distressed", "Fearful", "Panicked", "Traumatized" };

        private GameObject Target()
        {
            if (target != null) return target;
            var p = PlayerFocus.Player();
            if (p != null) return p;
            var a = FindAnyObjectByType<MAnimal>();
            return a != null ? a.gameObject : null;
        }

        private void Update() { if (Input.GetKeyDown(toggleKey)) show = !show; }

        private void OnGUI()
        {
            if (!show) return;
            var go = Target();
            GUILayout.BeginArea(new Rect(10, 10, 340, Screen.height - 20), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label($"<b>Fear & Stress test</b>  ({toggleKey} hides)", Rich());
            if (go == null) { GUILayout.Label("No survivor found (no player, no MAnimal)."); End(); return; }
            var stats = CharacterStats.Of(go.transform);
            if (stats == null) { GUILayout.Label(go.name + " has no CharacterStats."); End(); return; }
            var sensor = FearSensor.Of(stats);
            var aff = Afflictions.Of(stats);
            GUILayout.Label("<b>" + go.name + "</b>", Rich());

            Bar("Stress", stats.stress, 100f, $"{stats.stress:0} - {stats.StressNow}");
            Bar("Hope", stats.hopeMeter, 100f, $"{stats.hopeMeter:0}");
            GUILayout.Label($"Trauma (hidden): {stats.trauma:0.0}");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Stress +20")) stats.AddStress(20f);
            if (GUILayout.Button("Stress 0")) stats.SetStress(0f);
            if (GUILayout.Button("Hope -10")) stats.AddHope(-10f);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label("<b>Firing now:</b> " + (sensor != null && sensor.ActiveFears.Count > 0 ? string.Join(", ", sensor.ActiveFears) : "none"), Rich());
            GUILayout.Label("<b>Fears held</b> (Fire = 5 s):", Rich());
            if (stats.fears != null)
                for (int i = 0; i < stats.fears.Count; i++)
                {
                    var f = stats.fears[i]; if (f.fear == null) continue;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{f.fear.DisplayName} ({f.severity}, {f.fear.trigger})", GUILayout.Width(220));
                    if (GUILayout.Button("Fire") && sensor != null) sensor.Trigger(f.fear, 5f);
                    if (GUILayout.Button("X")) { stats.RemoveFear(f.fear); GUILayout.EndHorizontal(); break; }
                    GUILayout.EndHorizontal();
                }
            if (fears.Count > 0)
            {
                fearPick = Picker(fearPick, fears.Count, fears[Mathf.Clamp(fearPick, 0, fears.Count - 1)]?.DisplayName);
                sevPick = Picker(sevPick, Sev.Length, Sev[sevPick]);
                if (GUILayout.Button("Give this fear")) stats.SetFear(fears[fearPick], (FearSeverity)sevPick);
            }
            if (GUILayout.Button("Gunshot 15 m away"))
                Noise.Emit(go.transform.position + go.transform.right * 15f, NoiseKind.Gunshot, 80f, gameObject);

            GUILayout.Space(6);
            GUILayout.Label("<b>Afflictions:</b>", Rich());
            if (aff != null)
            {
                foreach (var a in aff.List) if (a != null && a.IsValid)
                    GUILayout.Label($"- {a.definition.Label}  {a.elapsedHours:0.0}h" + (a.treated ? " (treated)" : ""));
                var e = aff.Effects;
                GUILayout.Label($"Move x{e.moveSpeedMult:0.00}  Stamina x{e.staminaRegenMult:0.00}  Aim x{e.accuracyMult:0.00}  Pain {e.pain:0.0}");
                if (afflictions.Count > 0)
                {
                    affPick = Picker(affPick, afflictions.Count, afflictions[affPick]?.Label);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Add")) aff.AddAffliction(afflictions[affPick]);
                    if (GUILayout.Button("Cure")) aff.CureAffliction(afflictions[affPick]);
                    if (GUILayout.Button("Clear all")) aff.ClearAfflictions();
                    GUILayout.EndHorizontal();
                }
                if (remedies.Count > 0)
                {
                    remPick = Picker(remPick, remedies.Count, remedies[remPick]?.Label);
                    if (GUILayout.Button("Use remedy")) aff.UseRemedy(remedies[remPick]);
                }
            }
            End();
        }

        private static void End() { GUILayout.EndScrollView(); GUILayout.EndArea(); }
        private static GUIStyle rich;
        private static GUIStyle Rich() { if (rich == null) rich = new GUIStyle(GUI.skin.label) { richText = true }; return rich; }

        private static int Picker(int i, int count, string label)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(25))) i = (i - 1 + count) % count;
            GUILayout.Label(label ?? "(empty)", GUILayout.Width(250));
            if (GUILayout.Button(">", GUILayout.Width(25))) i = (i + 1) % count;
            GUILayout.EndHorizontal();
            return Mathf.Clamp(i, 0, count - 1);
        }

        private static void Bar(string name, float v, float max, string text)
        {
            var r = GUILayoutUtility.GetRect(300, 18);
            GUI.Box(r, GUIContent.none);
            var fill = new Rect(r.x, r.y, r.width * Mathf.Clamp01(v / max), r.height);
            var old = GUI.color; GUI.color = name == "Stress" ? Color.Lerp(Color.green, Color.red, v / max) : new Color(0.4f, 0.7f, 1f);
            GUI.DrawTexture(fill, Texture2D.whiteTexture); GUI.color = old;
            GUI.Label(r, " " + name + ": " + text);
        }
    }
}
