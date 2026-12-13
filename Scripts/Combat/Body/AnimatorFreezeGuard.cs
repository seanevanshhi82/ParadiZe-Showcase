using MalbersAnimations.Controller;
using UnityEngine;

namespace ParadiZe.Combat
{
    /// <summary>
    /// (Claude 2026-11-19, Sean: "sometimes she gets stuck in mid walk/run cycle and is frozen in place")
    /// Hit stops set Animator.speed to 0 for a few frames: ours (CombatFeel.HitStop) and Malbers' own damager "stop animator"
    /// coroutine (MDamager / MAttackTrigger / MMelee). Malbers' restore is lost if the weapon or attack trigger is switched off
    /// mid stop, and MAttackTrigger remembers its "default" speed 1 s after it wakes - if that lands inside a hit stop it later
    /// "restores" 0. Either way the pose freezes for good. This puts the speed back when it has been 0 for longer than any hit
    /// stop (Max Freeze, real time) while MAnimal is running. Added by Character Setup (Survivor).
    /// </summary>
    [DefaultExecutionOrder(32000)]
    [AddComponentMenu("ParadiZe/Combat/Animator Freeze Guard")]
    public class AnimatorFreezeGuard : MonoBehaviour
    {
        [Tooltip("Seconds (real time) at speed 0 before the Animator is woken up.")]
        public float maxFreeze = 0.5f;
        public bool logWhenFixed = true;

        Animator anim;
        MAnimal animal;
        float zeroFor;

        void Awake()
        {
            animal = GetComponentInChildren<MAnimal>();
            anim = animal != null && animal.Anim != null ? animal.Anim : GetComponentInChildren<Animator>();
        }

        void LateUpdate()
        {
            if (anim == null || !anim.isActiveAndEnabled || (animal != null && !animal.enabled) || Time.timeScale <= 0f) { zeroFor = 0f; return; }
            if (anim.speed > 0.001f || Feel.CombatFeel.IsFrozen(anim)) { zeroFor = 0f; return; }
            zeroFor += Time.unscaledDeltaTime;
            if (zeroFor < maxFreeze) return;
            float speed = animal != null ? animal.AnimatorSpeed * animal.TimeMultiplier : 1f;
            anim.speed = speed > 0.001f ? speed : 1f;
            zeroFor = 0f;
            if (logWhenFixed) Debug.LogWarning($"[AnimatorFreezeGuard] {name}: Animator speed was stuck at 0 (a hit stop never restored it) - set back to {anim.speed:0.##}.", this);
        }
    }
}
