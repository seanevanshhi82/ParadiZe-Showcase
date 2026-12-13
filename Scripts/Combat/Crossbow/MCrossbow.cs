using MalbersAnimations.Weapons;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// Crossbow (Claude 2026-11-21, Sean: "a new weapon type that follows most of the mechanics of the bows").
    /// A Malbers MBow underneath, so it uses the bow's aim, charge, arrows / bolts, IK and animations (and Character Setup
    /// puts it in the Left Hand like a bow). Differences: the limbs don't bend while charging and the string never
    /// follows the hand (a crossbow is cocked, not drawn). Make one from Bow Main and swap the model.
    /// Weapons in a "Crossbows" folder show up as their own type in Character Setup's Ranged dropdown.
    /// </summary>
    [AddComponentMenu("ParadiZe/Combat/Crossbow")]
    public class MCrossbow : MBow
    {
        [Tooltip("On: limbs stay rigid while charging (crossbow). Off: bends like a normal bow.")]
        public bool rigidLimbs = true;

        public override void BendBow(float normalizedTime) { if (!rigidLimbs) base.BendBow(normalizedTime); }

        public override void BowKnotToHand(bool enabled) => base.BowKnotToHand(false);
    }
}
