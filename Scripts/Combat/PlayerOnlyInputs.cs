// Player Only Inputs - 2026-11-20 Claude (squad switching, Sean).
// Many ParadiZe input scripts listen to the shared Malbers Inputs actions (InputActionReference), so EVERY copy of Fran would react
// to the player's buttons. This component lists the input-only behaviours on a character: the Squad Manager switches them ON when the
// character gets the Player layer (becomes the leader) and OFF when it becomes a squad member (AI).
// Scripts that mix input with other logic (V6RangedAnimatorBridge, DownedFinisher) stay on and ask IsPlayerControlled() instead.
// Added + filled by ParadiZe > Character Setup (Survivor).
using System.Collections.Generic;
using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.Combat
{
    [AddComponentMenu("ParadiZe/Combat/Player Only Inputs")]
    public class PlayerOnlyInputs : MonoBehaviour
    {
        [Tooltip("Behaviours that only run while this character is the player (Squad Manager turns them on / off).")]
        public List<Behaviour> behaviours = new List<Behaviour>();

        /// <summary> Type names Character Setup puts in the list (pure input scripts). </summary>
        public static readonly string[] DefaultTypes =
        {
            "PlayerInput", "MInputLink", "WeaponUnarmInput", "MeleeLightAttackInput", "DirectionalTargetSelector", "TargetFacing", "ArrowRainSkill",
        };

        public void SetPlayer(bool isPlayer)
        {
            foreach (var b in behaviours) if (b != null) b.enabled = isPlayer;
        }

        /// <summary> Fill the list with this character's DefaultTypes behaviours (keeps any added by hand). </summary>
        public int AutoFill()
        {
            int added = 0;
            foreach (var b in GetComponentsInChildren<Behaviour>(true))
            {
                if (b == null || b == this || behaviours.Contains(b)) continue;
                if (System.Array.IndexOf(DefaultTypes, b.GetType().Name) < 0) continue;
                behaviours.Add(b); added++;
            }
            return added;
        }

        /// <summary> True when the Malbers character owning 'c' is the player (or there is no Malbers character / no squad). </summary>
        public static bool IsPlayerControlled(Component c)
        {
            if (c == null) return true;
            var a = c.GetComponentInParent<MAnimal>();
            return a == null || a.isPlayer.Value;
        }
    }
}
