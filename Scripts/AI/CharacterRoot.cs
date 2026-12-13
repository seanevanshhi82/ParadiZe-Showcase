// Character Root (2026-11-21 Claude, Sean's ask): targeting ignores EMPTY parent objects used to tidy the hierarchy
// (e.g. all infected under an "Infected" parent, squads under "Player Squad"). transform.root would return that group and
// aim at its position; CharacterRoot.Of returns the top-most ancestor that is a real object instead.
// "Empty group" = a GameObject with no components except Transform (or only a Horde / Squad Manager or a HUD canvas).
using UnityEngine;

namespace ParadiZe
{
    public static class CharacterRoot
    {
        /// <summary> Like transform.root, but skips empty grouping parents above the character. </summary>
        public static Transform Of(Transform t)
        {
            if (t == null) return null;
            // 1) a character: the top-most Malbers animal / infected / rigidbody body (squads now live under the Scene Manager's HUD canvas)
            Transform body = null;
            for (Transform p = t; p != null; p = p.parent)
                if (p.GetComponent<MalbersAnimations.Controller.MAnimal>() != null || p.GetComponent<InfectedBehavior>() != null || p.GetComponent<Rigidbody>() != null) body = p;
            if (body != null) return body;
            // 2) anything else: the top-most ancestor that is not an organising parent
            Transform best = t;
            for (Transform p = t; p != null; p = p.parent)
                if (!IsEmptyGroup(p)) best = p;
            return best;
        }

        /// <summary> True for a pure organising parent (only a Transform, maybe a manager script). </summary>
        public static bool IsEmptyGroup(Transform t)
        {
            if (t == null) return false;
            var comps = t.GetComponents<Component>();
            foreach (var c in comps)
            {
                if (c == null || c is Transform) continue;
                if (c is ParadiZe.Squad.SquadManager || c is ParadiZe.Infected.Horde.HordeManager) continue;
                if (c is Canvas || c is UnityEngine.UI.CanvasScaler || c is UnityEngine.UI.GraphicRaycaster) continue;   // Scene Manager HUD parents
                return false;
            }
            return true;
        }
    }
}
