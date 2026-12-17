# Stat Effects

What each CharacterStats stat does in the game **today** (13 stats). Use it to decide what every stat should drive next.

**Scale:** stats run **1-10**. 1 = terrible, 5 = average (most people 4-6), 10 = among the best in the world (rare).
All 77 survivor prefabs (and Grim in FireTest) were converted from the old 1-20 scale (old / 2, so the old average 10 = 5); they all start at 5.

**Stat curve** (`Assets/-Data/Resources/StatCurve.asset`, editable; `StatCurve.Bonus / Gain / Reduce`): bonus % per point

| Stat | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| Bonus % | -65 | -45 | -35 | -25 | 0 | +10 | +20 | +30 | +50 | +80 |

**Shape rule (every stat table):** the steps between points are small (10) except 1-2 (20), 4-5 (25, the jump into average), 8-9 (20) and 9-10 (30).

A gain multiplies by (1 + bonus/100): 0.35 at 1, 1.8 at 10. A cost multiplies by (1 - bonus/100): 1.65 at 1, 0.2 at 10.
Formulas written before the curve (shield, kickback, grab break, carry/push) still use their own straight-line math, noted below.

Traits can add to a stat (TraitDefinition Stat Modifiers, added in `CharacterStats.Get`), but only these trait assets carry one: Keen Eyes +1 Awareness, Sharp Hearing +1 Awareness, Hardy (was the "Endurance" trait) +1 Endurance, Lucky +1 Luck, Unlucky -1 Luck. The modifier changes the effective stat (Get / Check / formulas, clamped 1-10); the base value and points spent are unchanged. 183 traits (Optimistic and Cautious retired 2026-11-01: Outlook / Moral Compass cover them).
Level-ups give **1 point per level** (was 2 on the 1-20 scale); AI survivors spend theirs at random (weighted by traits), the player in the Stat Points panel.

## Summary

| Stat | Used by today | In short |
|---|---|---|
| Strength | 7 systems | carry / push / lift limits, swing weight cost, one-handing and dual-wielding melee weapons, gun kickback, shield arm speed, breaking a grab, "Pick Up Heavy" gate |
| Reflexes | 1 | shield arm speed |
| Street Smarts | 1 (dialogue) | StrangerTest "Talk him round" option |
| Book Smarts | 1 gate (no caller) | "Repair" gate |
| Endurance | 1 (all drain) | every stamina cost |
| Resolve (was Grit + Willpower + Mental Toughness) | 3 | breaking a grab, "Climb Ladder" gate, StrangerTest "Stare him down" option |
| Influence (was Command) | 1 gate (no caller) | "Lead Squad" gate |
| Awareness | - | nothing yet (CharacterAwareness does not read it) |
| Agility | - | nothing yet |
| Immunity | - | nothing yet |
| Composure | 1 | "Climb Ladder" gate |
| Dexterity | 2 gates | "Drive" gate, "Craft" gate (no caller) |
| Luck | - | nothing yet |

## Per stat (file - what it does - formula)

### Strength
- **Carry / push / tip limits** - `World/CarrySettings.cs` (CarryLimitFor / PushLimitFor), read by `Survivor/SurvivorInteract.cs` (StrengthStat, CarryLimitLbs, PushLimitLbs, TipLimitLbs) for props, team pushes and barricades.
  **Carry:** 30 lb (= Strength 0) + a Strength bonus, no body weight: Strength 1..10 = 65, 90, 105, 120, 150, 165, 180, 195, 220, 255 lb (5 = 150).
  **Push / pull:** 2 x body lb + body lb x (Strength / 10)^2 (190 lb survivor: Strength 5 = 427 lb, 10 = 570); tip = push x Tip Multiplier. The old body-weight carry rule (50 + body lb x (Str/10)^2) is still selectable (Carry Rule).
- **Swing stamina (weight part)** - `Combat/MeleeSettings.cs` SwingCost, called by `Combat/SurvivorCombat.cs` SwingStamina.
  Swing = 6 + 1.2 x weapon kg x grip x (1 - bonus(Strength)/100, min 0.15). Grip = 2 one-handing a TwoHanded weapon. (Endurance is applied on top, see Endurance.)
- **One-handing / dual-wielding melee weapons** - `Combat/SurvivorCombat.cs` CanOneHand / CanDualWield, using SurvivorCombat.Strength (kept equal to CharacterStats Strength).
  One-hand a TwoHanded weapon if Strength >= weight (kg) x Strength Per Kg (1); dual-wield if Strength >= 2 x weight x 1 (Light weapons: free). Greatsword 6 kg needs 6.
- **Gun kickback threshold** - `Combat/SurvivorShooting.Charge.cs` Kickback: stagger / knockdown thresholds x max(0.3, 1 + (Strength - 5) x 2 x 0.05) (x1.3 crouched, x2 prone, x1.5 in cover).
- **Shield arm speed** - `Combat/SurvivorDefense.Shield.cs` ArmSpeed: x max(0.3, 1 + 0.06 x (Strength - 5) + 0.08 x (Reflexes - 5)), slowed by shield weight / size.
- **Breaking free of an infected grab** - `Combat/PairedAction.cs` BreakChance: 15% + 5% per earlier roll + 0.02 x (max(0, Strength - 5) + max(0, Resolve - 5)), divided by the infected's hold strength.
- **Gate "Pick Up Heavy"** - `Shared/ProgressionSettings.cs` (asset `Assets/-Data/Resources/ProgressionSettings.asset`), checked in `SurvivorInteract.TryPickUp`: `Strength >= 3 | trait:Heavy`.

### Reflexes
- **Shield arm speed** - see Strength (+0.08 per point above 5).

### Street Smarts
- **Dialogue** - `Assets/-Data/Dialogue/StrangerTest.ink`: option "Talk him round" needs `Street Smarts >= 6` or the Leader Material trait.

### Book Smarts
- **Gate "Repair"** - ProgressionSettings: `!trait:Tech Illiterate | Book Smarts >= 6 | trait:Mechanic Mind`. Nothing calls the Repair gate yet (Ink `can("Repair")` could).

### Endurance
- **Every stamina cost** - `Shared/CharacterHealth.cs` SpendStamina (switch Endurance Scales Drain): cost x (1 - bonus(Endurance)/100), min 0.15 = x1.65 at 1, x1.45 at 2, x1.35 at 3, x1.25 at 4, x1 at 5, x0.9, x0.8, x0.7, x0.5 at 9, x0.2 at 10.
  Covers sprint (8/s, SurvivorMovement), melee swings (SurvivorCombat), blocking (SurvivorDefense), grabbing (SurvivorGrab), holding a bow / charge draw (SurvivorShooting.Charge).
  Climbing and pushing don't cost stamina yet. Regen and the stamina cap are not affected.

### Resolve (2026-10-31: replaces Grit, Willpower and Mental Toughness - all were 5, so Resolve is 5 everywhere)
- **Breaking free of a grab** - see Strength (+0.02 per point above 5).
- **Gate "Climb Ladder"** - ProgressionSettings, checked in `SurvivorMovement.EnterLadder`: `!fear:Fear of Heights | Composure >= 5 | Resolve >= 6` (only matters with the Fear of Heights fear).
- **Dialogue** - StrangerTest.ink option "Stare him down" needs `Resolve >= 6`.

### Influence (2026-10-31: was Command)
- **Gate "Lead Squad"** - ProgressionSettings: `Influence >= 4 | trait:Leader | trait:Leader Material`. No caller yet.

### Awareness
- Nothing yet. (Sight / hearing ranges live in CharacterAwareness and don't read the stat.)

### Agility
- Nothing yet.

### Immunity
- Nothing yet. (Infection, nausea and afflictions in CharacterHealth don't read it.)

### Composure
- **Gate "Climb Ladder"** - see Resolve (`Composure >= 5` lets someone with Fear of Heights climb).

### Dexterity
- **Gate "Drive"** - ProgressionSettings, checked in `World/Vehicle.cs`: `Dexterity >= 2 | trait:Mechanic Mind`.
- **Gate "Craft"** - ProgressionSettings: `Dexterity >= 3 | trait:Crafty Hands`. No caller yet.

### Luck
- Nothing yet.

### Hope, Stress, Trauma - meters, not stats (2026-10-31)
- On CharacterStats: `stress` 0-100 (Steady 0-24, Tense 25-49, Strained 50-74, Fraying 75-99, Breaking Point 100), `hopeMeter` 0-100 (starts 50), hidden `trauma`. SetStress / AddStress / SetHope / AddHope / AddTrauma clamp and fire OnStressChanged / OnStressStateChanged / OnHopeChanged.
- 2026-11-01: **fears now raise Stress** (FearSensor on every survivor: first hit + per second x severity; overlapping fears: strongest full, others 50%; comfort halves the gain; 3 s calm -> drains 0.5/s, x2 with a squad mate near). Nothing lowers Hope or uses Trauma yet; no breaking points yet. Check terms: `stress >= 50`, `stress:Fraying`, `hope < 30`, `trauma > 0`.

## Planned - what the stats SHOULD drive (not built yet unless marked)

| Stat | Planned effect |
|---|---|
| Resolve + Endurance | How much damage they take (damage reduction). |
| Reflexes | Swing speed; shield movement speed (built: shield arm speed); a limited passive auto-block - the shield comes up by itself when an incoming attack is detected. |
| Agility + Reflexes | A limited passive auto-dodge: not a full miss - moving so a strike doesn't land square, so less damage. |
| Dexterity | Weapon handling; bow fire / draw speed; reload speed; lock-picking skill checks (Door Pick Lock is a flat 70% today). |
| Book Smarts | Building systems (e.g. a power source / generator). |
| Street Smarts | Repairing / maintaining those systems with fewer resources or missing parts (ingenuity). |
| Resolve | How well they handle stress and trauma (fear / panic resistance, keeps going under pain). |
| Stress (new 0-100 meter) | Higher = negative effects; 100 = breaking point with serious consequences. Resolve slows it / softens it. (Meter built 2026-10-31, no triggers yet.) |
| Influence (renamed 2026-10-31) | How much people listen to you (squad orders, dialogue, base rules). |
| Endurance | Every stamina cost (built). |
| Strength | Carry / push / weapon handling (built). |
| Composure | Today only the ladder gate (Fear of Heights). |
| Still open | Awareness, Immunity, Luck. (Hope is a meter now.) |

**Stress triggers (built, in FearSensor - everyone has them, held fear or not):** getting hurt (by how much health was lost); a squad mate dying (double if you saw it, plus Hope loss and Trauma); being outnumbered (infected in sight against your side, worse for Jumpy, half for Steady Nerves); low Hope (a slow creep below 30); each body seen up close, and carnage (4+ bodies around you). Trauma-Hardened takes the dead and losses at half.
Still to come: personal triggers per character - the same event hits some far harder (e.g. seeing a dead child).
**Fears (data built 2026-10-31, Assets/-Data/Fears):** Fear of Heights, Claustrophobic, Pyrophobic, Hydrophobic, Afraid of Depths - each with a trigger, a stress amount and a behaviour, and a per-survivor severity (Uneasy .. Traumatized). Trigger detection is not built; each tied to its own triggers
(feeding the Stress meter / gating actions the way Fear of Heights gates ladders).
Open: what each stress level does, and what happens at 100 (breaking point).

## Moral Compass and outlook (not 1-10 stats)
- **Moral Compass scales** (-1 .. +1): all six are in the code, named Bold-Cautious, Selfless-Selfish, Merciful-Ruthless, Trusting-Suspicious, Honest-Deceitful, Compassionate-Cold (the design writes them negative end first: Cautious-Bold, Ruthless-Merciful, Selfish-Selfless, Suspicious-Trusting, Deceitful-Honest, Cold-Compassionate). Breaking points read them to pick how someone breaks. Read only by dialogue: Ink `lean("Ruthless")`, `nudge(...)`, `check("Bold > 0.3")` (`World/InkDialogue.cs`, `CharacterStats.Check`). No gameplay system reads them yet.
- **Outlook** (Expectation: Optimistic / Realistic / Pessimistic / Fatalistic; Worldview: Idealist / Realist / Cynic): only `check("outlook:...")` / Requirement lists. Nothing in gameplay yet.

## Notes
- Gate thresholds were halved with the stat move (old -> new): Strength 6 -> 3, Composure 9 -> 5, Grit 12 -> 6, Dexterity 4 -> 2 and 5 -> 3, Book Smarts 12 -> 6, Command 8 -> 4; StrangerTest Grit 12 -> 6, Street Smarts 11 -> 6.
- An average survivor (all 5s) passes the same gates as before (Strength, Composure, Dexterity) and fails the same ones (Resolve 6, was Grit 6, Street Smarts 6, Book Smarts 6).
- Carry limit (2026-10-31): 30 lb base + Strength table, average Strength 5 = 150 lb (was 97 lb for a 190 lb survivor on the body-weight curve).

## Built: stats in play

- **Toughness (Resolve + Endurance):** takes a little less damage, or a little more for low stats.
- **Dodge (Agility + Reflexes):** a chance to mostly avoid a melee hit. Bullets can't be dodged.
- **Luck:** a small chance a hit only grazes.
- **Strength:** melee hits harder.
- **Dexterity:** steadier aim, faster reloads, and lock-picking.
- **Lock-picking:** press Interact on a locked door with no key. It takes about 3 seconds, faster with good hands and slower without a tool (a lockpick, bobby pin, paperclip, hairpin or screwdriver). The base chance is 70%, better with Dexterity. Picking scratches (a small noise); moving away or getting hurt stops it, and a failed try can jam the lock for good. A squad mate with better hands steps in for you.
- **Repairs (Book Smarts and Street Smarts):** a Grease Monkey patches a car fastest. Anyone with Book Smarts 6+ (or a Mechanic Mind) can do it more slowly. Book Smarts makes it faster; Street Smarts gets more out of what's on hand.
- **Influence:** safe orders (follow, retreat, hide, take cover, hold) are followed at once. Risky ones (charge, advance, flank, ambush) depend on the leader's Influence and the member's stress and traits: they go, they hesitate a few seconds, or they flat-out refuse for a while.
- **Still to come:** swing speed (Reflexes), building systems (Book Smarts), and Influence in dialogue and base rules.
