// Per-type movement / behaviour rules (Claude 2026-11-19, Sean's quick rules). One entry per InfectedDefintions value,
// stored in Resources/Infected Type Rules.asset (code defaults below are used for any type missing from the asset).
// InfectedBehavior reads its Definition's entry at start (and after turning); Character Setup applies it too.
using System;
using System.Collections.Generic;
using UnityEngine;
using Def = InfectedEnums.InfectedDefintions;

public enum InfectedConceal
{
    None,
    /// <summary> Faker: lies like a dead body (Corpse layer, Dead pose) until prey is in grab range, then leg-grabs. </summary>
    PlayDead,
    /// <summary> Echo: passes for a survivor (survivor-side layer), keeps its back turned, looks busy until found out. </summary>
    Echo,
}

[Serializable]
public class InfectedTypeRule
{
    public Def definition;
    [Tooltip("Can walk. Off = only Idle or Run (no walk speed at all).")]
    public bool canWalk = true;
    [Tooltip("Can run.")]
    public bool canRun = true;
    [Tooltip("Only ever crawls: crawl speed and crawl animations, never stands up.")]
    public bool crawlOnly;
    [Tooltip("Never moves from its spot (still turns and attacks what comes close).")]
    public bool stationary;
    [Tooltip("Walk speed x this (0.5 = half). Plays the walk animation slower so the feet keep up.")]
    [Range(0.1f, 2f)] public float walkSpeedScale = 1f;
    [Tooltip("Root-motion distance per step x this (a huge body covering more ground). Leave 1 when the model is already scaled up.")]
    [Range(0.5f, 3f)] public float stepScale = 1f;

    [Header("Disguise (Faker / Echo)")]
    public InfectedConceal conceal = InfectedConceal.None;
    [Tooltip("Faker: grab range. Echo: this close and it turns and lunges for you.")]
    public float revealDistance = 1.5f;
    [Tooltip("Echo: seconds a survivor with nothing else to fight must watch it before it counts as a target.")]
    public float watchTime = 5f;
    [Tooltip("Echo: a survivor looking within this many degrees of it counts as watching.")]
    public float watchAngle = 20f;
    [Tooltip("Echo: seeing its face from this close (m) gives it away.")]
    public float faceSeeDistance = 10f;
    [Tooltip("Echo: lunge movement speed x this after it turns on someone close.")]
    public float revealLungeSpeed = 2f;
    [Tooltip("Paired (grab / bite) animations x this speed (Faker leg grab = 2).")]
    public float pairedAnimSpeed = 1f;
    [Tooltip("Echo: Animator states (Base layer) to pick from while 'busy' (looking out a window, drying a dish, napping...). Empty = plain idle.")]
    public string[] busyStates = Array.Empty<string>();

    public InfectedTypeRule() { }
    public InfectedTypeRule(Def d) { definition = d; }
    public bool MovesAtAll => !stationary;
}

[CreateAssetMenu(menuName = "ParadiZe/Infected/Infected Type Rules", fileName = "Infected Type Rules")]
public class InfectedTypeRules : ScriptableObject
{
    public List<InfectedTypeRule> rules = new();

    static InfectedTypeRules cached;
    static Dictionary<Def, InfectedTypeRule> lookup;
    static readonly InfectedTypeRule s_Default = new();

    public static InfectedTypeRules Get()
    {
        if (cached == null) { cached = Resources.Load<InfectedTypeRules>("Infected Type Rules"); lookup = null; }
        if (cached == null) { cached = CreateInstance<InfectedTypeRules>(); cached.rules = Defaults(); lookup = null; }
        return cached;
    }

    /// <summary> The rule for this type (asset entry, else the code default, else plain walk + run). </summary>
    public static InfectedTypeRule For(Def d)
    {
        var a = Get();
        if (lookup == null)
        {
            lookup = new Dictionary<Def, InfectedTypeRule>();
            foreach (var r in Defaults()) lookup[r.definition] = r;
            foreach (var r in a.rules) if (r != null) lookup[r.definition] = r;
        }
        return lookup.TryGetValue(d, out var rule) ? rule : s_Default;
    }

    void OnValidate() { lookup = null; }

    /// <summary> Sean's rules 2026-11-19. Every type gets an entry so the asset lists them all. </summary>
    public static List<InfectedTypeRule> Defaults()
    {
        var list = new List<InfectedTypeRule>();
        foreach (Def d in Enum.GetValues(typeof(Def))) list.Add(new InfectedTypeRule(d));
        InfectedTypeRule R(Def d) => list.Find(r => r.definition == d);

        // no running (shamblers): walk only
        foreach (var d in new[] { Def.Walker, Def.Shuffler, Def.Dragger, Def.Dazed, Def.Rotter, Def.Lump, Def.Slug, Def.Bloater,
                                  Def.Wanderer, Def.Charred, Def.MouthBreather, Def.Limper, Def.Shambler })
            R(d).canRun = false;
        // half walk speed
        foreach (var d in new[] { Def.Limper, Def.Rotter, Def.Dragger }) R(d).walkSpeedScale = 0.5f;
        // never walk: Idle or Run only
        foreach (var d in new[] { Def.Twitcher, Def.Rash, Def.Fevered, Def.Rager, Def.Scratcher, Def.Runner }) R(d).canWalk = false;
        // crawl only
        R(Def.Crawler).crawlOnly = true;
        // Faker: plays dead, leg-grabs (2x speed), then only crawls
        var f = R(Def.Faker); f.crawlOnly = true; f.conceal = InfectedConceal.PlayDead; f.revealDistance = 1.3f; f.pairedAnimSpeed = 2f;
        // Echo: passes for a survivor until watched 5 s / face seen / too close (lunges at 2x)
        var e = R(Def.Echo); e.conceal = InfectedConceal.Echo; e.revealDistance = 2.5f; e.revealLungeSpeed = 2f;
        // Fleshwall: stationary
        R(Def.Fleshwall).stationary = true;
        // big stage 3: no running (their size makes each step cover more ground)
        foreach (var d in new[] { Def.Titan, Def.Behemoth, Def.HiveSwarm, Def.PlagueCarrier, Def.Monstrocity, Def.Devourer, Def.Abomination })
            R(d).canRun = false;
        foreach (var d in new[] { Def.HiveSwarm, Def.PlagueCarrier, Def.Monstrocity, Def.Abomination }) R(d).walkSpeedScale = 0.5f;
        return list;
    }
}
