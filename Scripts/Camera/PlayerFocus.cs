// Player Focus (2026-11-21 Claude, Sean's rules):
//  - The Game Camera always follows: the object tagged "Point of Interest" (cutscenes) > the object tagged "Player" >
//    the character on the Player layer > Malbers' main player.
//  - Cutscenes: PlayerFocus.SetPointOfInterest(obj) tags it "Point of Interest" (only one at a time; its old tag is kept) and
//    ClearPointOfInterest() gives the old tag back when the cutscene is done. Can also be called from UnityEvents via the
//    PointOfInterest component's methods.
//  - Only ONE character may have the Player tag or be on the Player layer at any time (runtime only). Extra ones are handed back to
//    their squad as AI (Squad Manager), or set to tag Untagged / layer Neutral when they are in no squad. The one kept is Malbers'
//    main player, else the player squad's leader, else the first found.
using System.Collections.Generic;
using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.CameraSystem
{
    public static class PlayerFocus
    {
        public const string PlayerTag = "Player", PoiTag = "Point of Interest", PlayerLayer = "Player";

        static GameObject s_Poi; static string s_PoiOldTag;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_Poi = null; s_PoiOldTag = null; }

        /// <summary> Camera looks at this until ClearPointOfInterest. Replaces any previous point of interest. </summary>
        public static void SetPointOfInterest(GameObject go)
        {
            if (go == null) return;
            ClearPointOfInterest();
            s_Poi = go; s_PoiOldTag = go.tag;
            try { go.tag = PoiTag; } catch (UnityException) { Debug.LogWarning("[PlayerFocus] Add the tag '" + PoiTag + "' in Tags and Layers."); }
        }

        /// <summary> Cutscene over: the point of interest gets its old tag back and the camera returns to the player. </summary>
        public static void ClearPointOfInterest()
        {
            if (s_Poi != null && s_Poi.CompareTag(PoiTag)) { try { s_Poi.tag = string.IsNullOrEmpty(s_PoiOldTag) ? "Untagged" : s_PoiOldTag; } catch (UnityException) { } }
            s_Poi = null; s_PoiOldTag = null;
            // anything else still tagged by hand loses the tag too
            foreach (var o in FindTagged(PoiTag)) { try { o.tag = "Untagged"; } catch (UnityException) { } }
        }

        static GameObject[] FindTagged(string tag) { try { return GameObject.FindGameObjectsWithTag(tag); } catch (UnityException) { return new GameObject[0]; } }

        /// <summary> What the camera should follow right now. </summary>
        public static Transform CameraTarget()
        {
            var poi = FindTagged(PoiTag); if (poi.Length > 0 && poi[0] != null) return poi[0].transform;
            var p = Player(); return p != null ? p.transform : null;
        }

        /// <summary> The one player character (Player tag, else Player layer, else Malbers' main player). </summary>
        public static GameObject Player()
        {
            var main = MAnimal.MainAnimal;
            var tagged = FindTagged(PlayerTag);
            if (main != null && main.CompareTag(PlayerTag)) return main.gameObject;
            foreach (var t in tagged) if (t != null && t.activeInHierarchy) return CharacterRoot.Of(t.transform).gameObject;
            int pl = LayerMask.NameToLayer(PlayerLayer);
            if (pl >= 0) foreach (var a in Object.FindObjectsByType<MAnimal>()) if (a.gameObject.layer == pl) return a.gameObject;
            return main != null ? main.gameObject : null;
        }

        static readonly List<MAnimal> s_Players = new List<MAnimal>();
        /// <summary> Only one character keeps the Player tag / layer. Called by the Game Camera twice a second. </summary>
        public static void EnforceSinglePlayer()
        {
            int pl = LayerMask.NameToLayer(PlayerLayer);
            s_Players.Clear();
            foreach (var a in Object.FindObjectsByType<MAnimal>())
                if (a != null && (a.CompareTag(PlayerTag) || (pl >= 0 && a.gameObject.layer == pl))) s_Players.Add(a);
            if (s_Players.Count < 2) return;
            MAnimal keep = s_Players.Contains(MAnimal.MainAnimal) ? MAnimal.MainAnimal : null;
            if (keep == null && Squad.SquadManager.PlayerSquad != null && s_Players.Contains(Squad.SquadManager.PlayerSquad.Leader)) keep = Squad.SquadManager.PlayerSquad.Leader;
            if (keep == null) keep = s_Players[0];
            foreach (var a in s_Players)
            {
                if (a == keep) continue;
                var sq = Squad.SquadManager.Of(a);
                if (sq != null) sq.MakeAI(a);
                if (a.CompareTag(PlayerTag) || a.gameObject.layer == pl)   // no squad (or the squad left it): neutral bystander
                {
                    try { a.gameObject.tag = "Untagged"; } catch (UnityException) { }
                    int nl = LayerMask.NameToLayer("Neutral");
                    if (pl >= 0 && nl >= 0) foreach (var t in a.GetComponentsInChildren<Transform>(true)) if (t.gameObject.layer == pl) t.gameObject.layer = nl;
                }
                Debug.Log("[PlayerFocus] Only one Player allowed: " + a.name + " is no longer Player (kept " + keep.name + ").", a);
            }
        }
    }
}
