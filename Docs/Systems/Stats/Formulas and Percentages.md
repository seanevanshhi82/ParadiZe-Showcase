# Formulas and Percentages

> **REBUILT 2026-10-25 after the PC crash.** The original (first written 2026-10-20, updated 10-21) was lost.
> This copy was rebuilt from `Assets/-Data/Claude Changes.txt` and the comments, tooltips and defaults in the
> current scripts under `Assets/-Scripts`. Where a number here and a script's Inspector value disagree, **the
> script wins** (scene / prefab values can also override C# defaults). Sections the original had that this copy
> may be thinner on: vehicles, base rules and light at a point.

Every game formula and number so far, sorted by system. Times are real seconds unless "game hours" is said.

---

## 0. Stat curve (all stats - 2026-10-30, Sean; `StatCurve` asset `Assets/-Data/Resources/StatCurve.asset`)

Stats are 1-10: 1 = terrible, 10 = among the best in the world (rare), most people 4-6. Read straight from CharacterStats (above 10 counts
as 10). The gaps are biggest at the ends, with a jump into the average (Sean 2026-10-31): the steps between points are small (10) except 1-2 (20), 4-5 (25, the jump into average), 8-9 (20) and 9-10 (30).
Same shape for every stat table (carry, stamina...).

| Stat | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| Bonus % | -65 | -45 | -35 | -25 | 0 | +10 | +20 | +30 | +50 | +80 |

- A gain (damage, carry, speed...): x (1 + bonus/100) -> 1 = x0.35, 5 = x1, 10 = x1.8 (`StatCurve.Gain`).
- A cost (stamina drain...): x (1 - bonus/100) -> 1 = x1.65, 5 = x1, 10 = x0.2 (`StatCurve.Reduce`, with a floor).
- Fractional stats (trait bonuses) blend between points. Used so far by: swing stamina (Endurance, Strength).
- 2026-10-30: every stat moved to 1-10 (CharacterStats range, defaults 5, Stat Max 10, 1 point per level). All 77 survivor prefabs + Grim converted (old / 2: 10 -> 5); gate / dialogue thresholds halved. What each stat drives today: Docs/Stat Effects.md.
- 2026-10-31 (design lock): 13 stats - Grit + Willpower + Mental Toughness -> **Resolve** (all were 5 -> 5), Command -> **Influence**, Hope -> a meter. Grab break-free: 15% + 5% per earlier roll + 0.02 x (max(0, Strength - 5) + max(0, Resolve - 5)) / hold strength. Ladder: `!fear:Fear of Heights | Composure >= 5 | Resolve >= 6`. Lead Squad: `Influence >= 4`.
- **Meters** (CharacterStats, clamped, no triggers yet): Stress 0-100 -> Steady 0-24, Tense 25-49, Strained 50-74, Fraying 75-99, Breaking Point 100 (thresholds editable). Hope 0-100 (starts 50). Trauma hidden, 0+.
- **Fear stress** (FearDefinition, not applied yet): stress on trigger + stress per second, x severity scale Uneasy 0.5 / Distressed 0.75 / Fearful 1 / Panicked 1.5 / Traumatized 2. Starting values: Fear of Heights 10 + 2/s, Claustrophobic 5 + 2/s, Pyrophobic 10 + 1/s, Hydrophobic 5 + 1/s, Afraid of Depths 15 + 3/s.

## 1. Health, damage and death (CharacterHealth.cs)

| What | Value |
|---|---|
| Health bars | Head 50, Torso 100, Legs 50, Total 200 |
| A hit | spends its zone's bar **and** the total |
| Death | Head = 0 or Total = 0 |
| Reaction by damage | < 5 none, < 15 light, < 30 medium, >= 30 heavy (to the knees), >= 45 or knockback >= 4 m/s knockdown |
| Legs = 0 | infected crawl for good; survivors walk only (GaitCap = 1) |
| Leg damage before 0 | random stumbles while running, up to 25% per second at worst |
| Injured movement | total health below 35% |
| Death noise | 20 m |
| Essential | cannot die (knocked down at 1 health), never turns |
| Optional regen | Regen Per Second / Delay / Cap (off by default) |

**Turning (lore):** bitten and then dies = turns 80%. Start Dead bodies roll Start Dead Turn Chance (50%).
**Carrier course (2026-10-25):** a bite on the LIVING rolls Fast Turn 70 / Immune 10 / Slow Turn 20 (inspector weights). Fast: dies 90-300 real s later, then the normal turn. Immune: carrier symptoms 48-120 game h, then recovers (never turns). Slow: carrier afflictions build over 72-168 game h (rage episodes after 40%), then dies and turns. Carrier Antidote cures before Stage 1; Purified Serum halts within 24 game h; Stabilizer Shot forces recovery in 24 game h; AntiVirus Shot masks symptoms, adds AntiVirus Shot Carrier (airborne, kills the host) and any infected that feeds on the body dies.
Timer 60-240 s; an infected eating the body speeds it up x5-10. The body only rises while the player can see it.

**Stamina (survivors):** sprint drains 8/s; empty = winded, no sprint until back at 30; regen 18/s after 0.6 s.
**Endurance on every drain** (2026-10-30, Sean; `CharacterHealth.SpendStamina`, switch Endurance Scales Drain): every stamina cost
(sprint, melee swings, blocking, grabbing, holding a bow / charge draw) x (1 - Stat Curve bonus(Endurance) / 100), min 0.15:
Endurance 1..10 = x1.65, 1.45, 1.35, 1.25, 1, 0.9, 0.8, 0.7, 0.5, 0.2. Sprint = 13.2 / 8 / 1.6 per s at Endurance 1 / 5 / 10.

**Nausea / acid (survivors):** Nausea 0-100, fades. Shaky aim up to +80% spread, slower stamina regen, retching
staggers over 60. Acid = damage per second for a set time.

---

## 1b. Afflictions and remedies (AfflictionDefinition.cs, RemedyDefinition.cs, CharacterHealth.cs)
- Assets in Assets/-Data/Afflictions: Sicknesses (17), Injuries (8), Remedies (28) + Remedies/Items (25 ItemDefinitions; using one calls UseRemedy).
- Ticks on TimeManager game hours (no clock: 1 game h per real minute). Self-resolving ones end after their rolled duration; untreated ones worsen after Worsen After Hours (cuts / burns / rash -> Basic Infection 18-72 h -> Sepsis 72 h).
- Symptoms stack: multipliers multiply (lerped by how eased they are), pain / fatigue / nausea take the worst, sway / drain / episode chances add. Masked = no symptoms (still worsens).
- Effects: move speed x (SurvivorMovement), no sprint, spread x (2 - accuracy) x (1 + sway/2) (SurvivorShooting), hunger + thirst x Hunger Rate (SurvivorRelax), stamina cap x (1 - pain/400), regen x (1 - fatigue/200), health drain per game h, nausea floor.
- Episodes: noises (Noise.Emit Voices), blackout (40% knockdown else stagger), rage (6-15 s forced sprint, 18 m scream, 4 self damage).
- Treatments: Cures (strength = chance), Shortens (remaining x (1 - s)), Eases (symptoms x (1 - s)), Halts (no worsening), Masks; Apply Within Hours window; Effect Hours (0 = for good).
- Remedies: own buffs / side effects for Effect Hours, crash chance (stimulants), addiction chance, overdose = more than Overdose Doses inside the window.
## 2. Melee combat (SurvivorCombat.cs)

- **Damage area hit:** `16 x weapon damage x definition multiplier x tier`, tier = quick 0.7 / medium 1 / heavy 1.6.
  Active 30-60% of the clip (or the definition's own timing). Walls and holding fences block it.
- **Blade sweep hit:** active 15-80% of the clip; blade / fist must move >= 2.5 m/s; damage x0.7-1.3 by swing speed.
- **Knockback:** definition Knockback Force, or by tier 1.5 / 2.5 / 3.5 m/s.
- **Melee immunity** per attacker: 0.3 s.
- **Hit stop** (player): 0.02 s, heavy or kill 0.05 s.
- **Lunge / turn onto target:** Lunge Range 3.5 m, Angle 70 deg.
- **Combos:** Combo Slots 3; a press only counts after the hit window; Combo Drop 0.5 s back to slot 1.
- **Charge:** hold 0.25 s = charge; hold loop drains 6 stamina/s; damage and knockback x1-2 by hold time (full at 1.2 s).
- **Swing stamina** (2026-10-30, Sean; `MeleeSettings` asset `Assets/-Data/Resources/MeleeSettings.asset`, `SurvivorCombat.SwingStamina`):
  `cost = (Base 6 + Per Kg 1.2 x weapon kg x Grip x Weight Factor) x Stamina Factor`
  - Stamina Factor = 1 - Stat Curve bonus(**Endurance**) / 100, min 0.15 - Endurance lowers the drain. Since 2026-10-30 this is applied
    once for ALL drains in CharacterHealth.SpendStamina (section 1); the swing itself then only adds the Strength / weight part (no double scaling).
  - Weight Factor = 1 - Stat Curve bonus(**Strength**) / 100, min 0.15, on the weapon's weight part only (Weight Uses Strength, on).
  - Grip = 2 when a TwoHanded weapon is swung one-handed, else 1. Weight = the Melee Weapon Definition's kg; unarmed = 0 kg.
  - Stats of 5 = the old cost. No CharacterStats on the character = the old fixed 6 + 1.2/kg.
  - Stat Rule = Old Ratio keeps the first version: clamp(Average / stat, 0.5, 2) (Average 5 since the 1-10 move).
  - Stamina per swing incl. the Endurance drain (End = Str): 1 / 3 / 5 / 7 / 9 / 10 -> unarmed 9.9 / 8.1 / 6.0 / 4.8 / 3.0 / 1.2; knife 0.3 kg 10.9 / 8.8 / 6.4 / 5.0 / 3.1 / 1.2;
    bat 1 kg 13.2 / 10.3 / 7.2 / 5.6 / 3.3 / 1.2; sledge 5 kg 26.2 / 19.0 / 12.0 / 8.6 / 4.5 / 1.4; sledge one-handed 42.6 / 30.0 / 18.0 / 12.5 / 6.0 / 1.7.

- **Hit spheres:** fists / feet / infected mouth and hands radius 0.3 m.
- **Contact reach IK:** 0.06 s in, 0.08 s hold, 0.18 s out, max 0.45 m.
- **AI melee combos:** Combo Chance 0.5, 2-3 hits.

## 3. Defense (SurvivorDefense.cs)

| What | Value |
|---|---|
| Damage through a block | shield 0.15, weapon 0.3, bare hands 0.5 |
| Stamina per blocked point | 0.6 |
| Bulwark (Down) | soaks, x0.6 more stamina, no parry |
| Deflecting (Left) | 2x parry window |
| Parry | guard raised <= 0.18 s before the hit = 0 damage, attacker staggers (+0.06 s hit stop) |
| Guard break | out of stamina |
| Passive dodge | lean / step dodge takes 0.2 of the damage; never bullets |
| Recovery | 0.35 s + shield kg x 0.06 |
| Raised shield vs bullets | stops 80% |

## 4. Grab (SurvivorGrab.cs)

- Reach 1.6 m, front cone 70 deg, or right behind.
- **Chance by size** (body mass bands 1-4), victim size relative to you -2 / -1 / same / +1 / +2:
  **20 / 45 / 70 / 88 / 95%** for the player.
- Multipliers: blocking x0.1, mid-swing x1.5, staggered x1.4; side x1.2, behind x1.6. Kept to 2-98%.
- Costs 12 stamina; 5 s between player attempts. 2 sizes bigger than you = shove only; 3+ = nothing.
- Hostage hold (from behind): escape x0.5.
- Holding: slam 14 damage + knockdown; hit 8 damage (50% they break loose).
- Escape: none for 2 s, then a roll every 5 s by size (players mash). Hit on the holder: 35% lets go.
- **Infected grab-bites:** 30% of attacks within 1.3 m; crawlers 60% leg bites; a survivor facing it with a melee
  weapon out shoves it off 35%.

## 5. Shooting (SurvivorShooting.cs, RangedWeapon.cs, WeaponMod.cs)

- Hip / quick shot damage x0.8. Auto-aim radius 15 m, within 60 deg of facing (sticks to 110 deg), dropped when
  moving > 120 deg away or hidden 0.5 s.
- Old queued-shot rule (replaced 10-19 by "shots leave on the press"): 2 deg aimed / 8 deg hip, 20 deg vertical leeway, 1.2 s.
- Cover: push into a wall 0.3 s, or Roll toward cover within 4 m.
- Tracers 0.06 m wide, 0.09 s.
- **Camera kick by gun type** (m): pistol 0.15, SMG 0.12, rifle 0.25-0.4, shotgun 0.6, double barrel 0.75, launcher 0.8.
- **Improvised silencer shots:** soda can 5, water bottle 3, pillow 2, potato 1. Crafted / oil filter: heat per shot, may break hot.
- **AI gunfire:** bursts of 2-4 shots, 0.3-0.6 s apart, 1.5-3 s pauses (automatics 0.12 s); gun bash under 1.6 m;
  ranged past 4 m; under fire 60% look for cover within 6 m. Lost sight: search 6 s.

## 6. Movement (SurvivorMovement.cs)

- Gait: 0 idle / 1 walk (stick < 0.55) / 2 jog / 3 dash / 4 boost (sprinting > 1.5 s) / 5 power dash (double-tap Run).
- Turn clips: start-turn > 60 deg; Turn180 > 135 deg at jog+. Roll cooldown 0.25 s.
- **Combat movement** (hostile within 12 m, aiming, cover or swinging): walk 3.2 / run 5.5 m/s, accel 30, decel 50,
  turn 720 deg/s; crouched x0.55, prone x0.25.
- **Jump (2026-10-25, Sarge):** `Height = Lerp(0.45, 1.2, curve(speed / 6 m/s))`; take-off momentum x1; air control 0.12 of
  take-off speed per second, air turn 60 deg/s; jumping attack 0.6 and 540 deg/s.
- Crouch capsule 0.62; footsteps crouched x0.4, prone x0.2.

## 7. Bumps, shoves, trips (CharacterBody.cs)

- Each body's weight = Rigidbody mass x 0.8-1.25.
- **Bump score** = closing speed x mass ratio x state (running 1.25 / walking 0.85 / staggered) x where it lands
  (shoulder 0.9 / side 1.1 / back 1.35 / legs 1.25) x angle (glancing 0.55) x random +/-18%.
- Thresholds: nudge 0.8, stagger 2.6, stumble 4, knockdown 7 (bumper must be 2x heavier). Rebound capped at stagger.
- Infected vs infected x0.5, never a knockdown (frenzy: x1.4, knockdowns at 1.3x weight, shoves x1.8, thresholds at 60%).
- **Shoves / pressure:** a shove every 0.25 s; pressure walker ~1/s, runner ~1.6/s, x weight ratio; bleeds 1.2/s;
  2.5 = stumble, 5 = ragdoll fall. Pusher moves at 55% speed while pressing.
- **Trips:** running > 2.8 m/s into something < 0.45 m tall or over a body = stumble; > 5.5 m/s = ragdoll fall.
- Climbing over a body = half speed; the downed one stays pinned until 1.5 s after the last climber.
- Falls: ragdoll off again 2.2 s after the get-up. Corpses freeze 2.5 s after death once still 1 s (or after 12 s).
- Friendly survivors: only a light nudge unless sprinting. Squad personal space 1.2 m.

## 8. Awareness (CharacterAwareness.cs, SurvivorAwareness, InfectedAwareness)

- **Sight:** noticed out to 150 m x visibility, 120 deg cone. Instant inside 6 m straight ahead; ~2x slower at 40 m;
  half speed outside 30 deg. Out of view clarity fades 0.15/s; last known position kept 30 s.
- **Visibility:** dark 0.3, crouch 0.6, prone 0.3, still 0.6, sprint 1.4; a lit light makes you much easier to see.
- Hostiles within 3.5 m always targeted (no cone). Scan every 0.5 s. AI faces a target after 0.5 s idle.
- **Being attacked:** attacker seen 35 m / 75 deg or within 3.5 m; Under Fire = shot passes within 6 m; flanked = attackers 120+ deg apart.
- **Alert meter:** 0-100, decays 1.5/s; investigate from 12; SpotUnknown +3; infected run at 50.
- **Footstep steps:** walk 1.55 m / run 2.15 m. Noise radius: walk 6, run 10, land 12, jump 4.5 m.
- **Infected senses:** touch 1.6 m; hearing = noise radius x hearing / 18 x traits; footsteps only from alert 40;
  non-scream infected noises x0.25; notices figures to 80 m; movement-only vision forgets a still target after 1 s.
- **Indoor light:** RoofHider Indoor Light 0.15.

## 9. Team sight (TeamSight.cs)

View cone 140 deg, 35 m, clear line; once spotted tracked 360 deg while any of us has a line (45 m).

## 10. Infected (Infected.cs, InfectedTrait.cs, managers)

- **Hunger / rage:** hunger +0.25/s, -6/s while eating; rage +10 per hit, +14 when it loses its prey, +1.5/s while
  hunger > 70, cools 1.2/s. Full rage: +40% speed, +8 attack damage.
- Bite x1.25, swipe x0.85; hands must move >= 1.5 m/s. Wind-up lunge to 0.75 m (up to 3 m/s).
- Detection clip not within 4 m, 12 s cooldown. Wall bang 35% per check; thud noise 8 m.
- Shove reactions: max once per 2.5 s; 30% of firm nudges.
- Turn clip when facing off by > 60 deg (never in a chase); no turn clip for 1.5 s after one.
  Run turn when the way swings 60-150 deg; walking veer 30-90 deg.
- Fence grab within 0.9 m; no new grab 2 s after letting go. Dormant on a bed until a survivor within 4 m.
- Climbing: vault <= 0.8 m, climb <= 1.35 m, tall climb <= 1.8 m; deeper than 1.6 m skipped; stuck 0.45 s first.
- Frenzy: weave +/-28 deg, x1.15 speed. Clip speed stretch max x2 (play up to x2.6).
- **Doors:** lean 300 N (x1.3 runners, back ranks 60%); pound -0.03 latch. Latch 500, lock +2200, brace +1500 each (x2),
  barricade +3000 each (up to 2) N*m. Pick lock 3 s, 70%.
- **Breakable fence wear:** 2/s per pusher x pushers^1.2 / Strength 100; bends up to 22 deg.
- **Spawn:** Target Alive x1.6 at night. **Horde:** loud noises within 150 m turn it.
- **Pack (Evolved Leader):** members flank on a 2.5 m ring; packs of 8+ split.
- **Traits (selected):** Ravenous hunger x2, smell x1.6; Wanderlust roam x4; Long Memory lose x3 / search x2;
  Nocturnal / Day Lover x1.3 / x0.7; Vibration Sensitive x2.5 alert; Fire Phobic 5 m; Skittish 15 m, 30% when hit;
  Tunnel Vision 70 deg; Lock Smasher / Window Breaker pound x3; Stalker rushes under 5 m; Dormant 3 m; Ambusher 6 m.
  Echo: face read x0.3, back x0.04, bites within 2.2 m. Bloodhound smells through walls 18 m, trail 30 m.
- **Mutations:** Boils up to 6 bursts (~2.5 m, enrage infected within 10 m); Extra Limbs attacks 40% faster, grabs x1.5;
  Tentacles +1 m reach, grabs from +1.5 m; Bone Spurs takes 35% less, cuts for 4, hits x1.4; Giant Arm wind-up x2.2,
  hit x3 + knockdown, cooldown x1.7, moves x0.8; Flesh Wall never moves, x5 health.
- Loner moves off if one comes within 4 m; Herd re-closes past 2.5 m, joins packs from 2x as far.

## 11. Hunger and thirst (SurvivorRelax.cs)

- Drain per GAME hour on a curve (fast near full, crawling near empty): ~80% at 4 h, 74% at 10 h, 50% at ~1.5 days,
  28% after 2 weeks. Water ~1.5x faster.
- Hungry < 70%: morale slips. Very hungry < 50%: stamina cap and recovery x0.85, occasional migraine.
  Starving < 20%: stamina x0.7, recovery x0.6, frequent migraines (aim spread x1.3; pain killers clear).
- Health only drops after 3 days at 0 food / 2 days at 0 water, then 1 per game hour.
- Personal meal times: breakfast 6-9, lunch (60% of people) 11:30-14, dinner 17:30-21. Snack / drink between meals below 45%.
- Appetite multiplier per person (1 normal, 1.5 hungry fast, 0.6 slow) - for Fast / Slow Metabolism traits.

## 12. Relax mode (SurvivorRelax.cs)

Leader still 8 s; Use Points within 14 m; stays 20-60 s or until the need fills; squad moving 8 m off = up.
Squad AI falls back when 3+ hostiles within 4 m, or badly hurt with one close.

## 13. Base: food policy and stores (Settlement.cs)

- New base starts with 20 cans + 20 water.
- **Rationing** fills a meal / ration to: Full 90%, Reduced 70%, Strict 55%.
- **Quartermaster** sets rationing: Strict under 1.5 days of stores, Reduced under 3, Full over 6; warns under 3 days.
- Builder: a fallen fence piece takes twice as long to repair.

## 14. Base: rules, obedience and opinions (Settlement.cs, SettlementRules.cs)

- **Obedience** = conformity 40% + loyalty 35% + morale 25%. Each rule is rolled once a day. A Law is never broken by
  someone with obedience 50%+.
- **Seen = counted:** the sheriff sees 35 m and always reports; others 25 m with a clear line, by the rule's Enforcement chance.
  Curfew / alone breaches are caught walking back in (first 20 s inside).
- Warned AI keep the curfew for 2 minutes. Never Alone company = anyone of our side within 15 m (checked every 2 s).
- Small Group: under 8 members, nothing harsher than a fine. Prison 48 h.
- **Rule opinions** (-100..+100%): a disliked rule costs morale per day: Custom 1%, Policy 2%, Order 3%, Law 4% (x2 if hated);
  a liked one gives half back. Ramps in over 3 days. All rules together cap at -12% / +6%. Newcomers (first 3 days) feel half.
- Harsh enforcement (disliked, enforcement > 60%, Prison or worse) wears loyalty 0.5%/day (to -10%); back 1%/day.
- Seeing a punishment: -(weight x 0.5)% morale for 2 days if they dislike the rule (execution -5% for 6 days); + half if they like it.
- **Unrest:** morale < 40% + a disliked rule = complaining; < 25% for 2 days = protesting; < 15% = frustrated, leaves after 2 more days.
- **Rule changes:** take effect after Suggestion / Custom 6 h, Policy 12 h, Order / Law 24 h; locked again 1 / 2 / 3 days.
  Upset people think -10 of the leader (fades 1 a day); repealing a liked rule -10.

## 15. Base: government and defence (SettlementGovernment.cs)

| Government | Passes | Change time | Upset penalty | Morale |
|---|---|---|---|---|
| Single Leader | leader decides | x1 | -10 | - |
| Leader + Advisors | leader after advisors | x1 | -6 | +1% |
| Triad | 2 of 3 | x1.25 | -3 | +1% |
| Council | more than half | x1.5 | -3 | +2% |

A failed vote locks the rule for a day. Members vote yes if their opinion of the new version is -10% or better.
Succession: leader dies = best standing takes over; -5% morale for 2 days (Single Leader), -2% for the others.

| Defence | Effect |
|---|---|
| Volunteers | as normal |
| Militia | everyone takes turns, dozing x1.2 |
| Security Force | only Watch Crew / Watch jobs, never skip |
| Sheriff + Deputies | deputies always report |
| Standing Army | +1 guard per shift, half the dozing, -1% morale for everyone |
| Elite + Recruits | elite never doze, spot 30% further |

## 16. Base: watch (Settlement.cs)

- Watch hours 21:00-06:00, 3 shifts, 1 guard per shift; spot range 35 m in daylight (shrinks toward a third in the dark);
  heard through the fence within 10 m. A tired guard (Rest < 25%) may doze.
- Alarm wakes sleepers within 30 m (everyone with an Alarm Bell). Dogs cover 25 m and never sleep.

## 17. Camping (Camping.cs)

- Hold Select 1 s (or K). Trouble 0.03 per hour, then: dark x1.3; nobody watching while others sleep x2.5;
  campfire at night x1.4 (small fire x1.2); party x1.6, celebrate x1.25; x(1 + 0.1 per person away); x(1 - 0.15 per fortify level).
- Finds per hour: Forage 0.5, Scavenge 0.35, Hunt 0.2, Fish 0.3 (water nearby); half in the dark; 2% rare surprise.
- Rest: + sleep hours x 0.12 x quality (fire 0.9, none 0.75); Night Watch -0.25 rest.
- Morale: Relax +0.03 per hour (max 4 h), Night Watch -0.05, fire 2 h+ +0.05 campfire / +0.03 small,
  Celebrate +0.08, Party +0.12 (-0.1 rest), Pray +0.05, Home Cooked meal with a fire +0.1, nothing to eat -0.04, No Meal -0.05.
- Free Time picks: Rest if Rest < 40% or night; morale < 25% = 50% nothing; Fullness < 55% = forage.
- Trouble comes from 25-35 m (watched). Camp breaks 30 m away.

## 18. Vehicles (Vehicle.cs, Convoy.cs, Roadblock.cs)

- Run-over above 3.5 m/s: knockdown + damage by speed^2 x mass (car's OWN speed, not relative). Slower = shoved.
- One crash per thing per 0.3 s. Engine noise 18 m + 1.5 per m/s. Get out below 2 m/s.
- Off road: low rating loses top speed (to 35%), pull and grip. Off-Road Tyres +0.3, Lift Kit +0.25, 4x4 Conversion +0.35.
- Ram Rod x2. Passengers board within 15 m; 3 passenger seats default.

## 19. Weapons, items, traps, explosives

- Default ammo by type: Handgun / Rifle / Sniper Standard, Shotgun Buckshot, Machine Gun Ball, Arrow Broadhead.
- Bear trap: 25 leg damage, held 5-9 s. Tripwire min 2.5 m/s. Deadfall crush 45 x speed. Oil slick above 1.6 m/s.
  Sprung trap noise 12 m.
- Explosive: Inner -> Outer Damage over Blast Radius (walls block). Grenade leaves the hand 0.5 s into the throw.
- Props: tip-over at 2.2+ m/s (once per 2 s); push / pull strength = body kg x 2.2; Tip Over needs strength >= 0.6 x mass,
  Restore >= 0.8 x mass; max prop speed 8 m/s unless thrown / kicked; scaled props capped at 300 kg.

## 20. Surrender

35% base, x1.8 with a gun aimed at them, halved per execution seen; a hostile within 10 m. Released prisoners walk off 8 s.

## 21. Time and light

- Clock 1:1 real time (Time Scale 1); old Minutes Per Second 30. Skip fade 1 s. Night spawn x1.6.
- Moonlight from ~20:00, 0.12; night ambient 0.4.
- Only the 2 AI carried lights nearest the camera are real lights. Light at a point ignores lights behind a wall.

## 22. Charged shots, kickback, arrows (2026-10-28 b, Claude - placeholders for Sean to tune)

- Bow draw: aim for Draw Seconds (0.8) = full draw. Firing early: damage x lerp(Min Draw Power 0.3, 1, draw), speed x lerp(0.6, 1, draw). Holding on after full draw: charge level 1 at +2 s, level 2 at +5 s; damage x 1 / 1.25 / 1.5, arrow speed x 1 / 1.2 / 1.4 (RangedWeaponDefinition). Crossbow: no charge levels.
- Arc (right stick up while aiming a bow / crossbow): launch angle = lerp(max(straight line + 8, 12) deg, 70 deg, stick); speed solved so the arrow lands on the aim point under 9.81 m/s2, capped at the arrow's speed x charge.
- Multi-barrel volley (hold the trigger 0.5 s): fires min(loaded, barrels) at once, 1 round each. Next shot waits Volley Interval Mult (2) x the normal interval ("half the speed" = half the fire rate). Overheat = 0.3 s x barrels fired (no firing or reloading), then a forced reload. Magazine of a multi-barrel gun = its barrel count.
- Kick of a shot / volley = definition Kickback x 10 x barrels fired x charge damage x recoil mods. Threshold scale = max(0.3, 1 + 0.1 x (Strength - 5)) (stats 1-10 since 2026-10-30; same effect per old point) x 1.3 crouched / x 2 prone, x 1.5 in cover. Stagger when kick >= Stagger Kick x scale, knocked down (ragdoll fall + get-up) when kick >= Knockdown Kick x scale. Normal guns 18 / 35 (never); Multi-Barrel definitions 4 / 7 barrels' worth (10-barrel handgun volley 12 vs 8.4 = knocked down; quad shotgun 24 vs 24 = stagger).
- Stuck arrows: slow per arrow head 4%, torso 6%, arm 3%, leg 12%, max 60%. Swing with arrows in: 1 damage each (arms x2, legs x0.5). Pulled: bleed 0.25 / s per arrow up to 600 s + Arrow Wound (2 HP / game hour) until bandaged / stitched / cauterized. Broadhead: bleed 3 / s (bolt 4) for 8 s, Minor Cut 25% (35%). World arrows max 20; 5 per scene kept on unload (30%).
- XP: infected kill 10 / 25 / 50 by stage, hostile survivor 20; 2 points per level (CharacterStats).

## 23. Props: handling, strength in lb, pushing, barricades (2026-10-29, Claude + Sean - CarrySettings asset: Assets/-Data/Resources/CarrySettings.asset)

- Weight (lb) = Rigidbody mass (kg) x 2.2046, or the prop's Weight Lbs override (HeavyObject).
- Carry limit (lb) = 50 + per Strength point: points 2-8 +20 each, points 9-10 +30 each -> Str 1 = 50, 5 = 130, 8 = 190, 10 = 250. Points 11-20: +30 (placeholder - UNUSED: stats run 1-10 since 2026-10-30). One person lifts a Light / Heavy Carry prop when weight <= their carry limit, else they can only push it.
- Push / pull limit (lb) = 150 + per point: 2-5 +75, 6-8 +50, 9-10 +100 -> Str 1 = 150, 5 = 450, 8 = 600, 10 = 800 (11-20 +100 placeholder - UNUSED since the 1-10 move). Push Multiplier 3 is only a fallback (carry limit x 3) when the push table is empty.
- Team push: everyone pushing adds their push limit as a vector (opposite sides cancel). The prop moves when the NET push >= its weight (or its Required Strength override). Two Str 5 helpers = 900 lb.
- Push speed (m/s) = Base Push Speed 1.0 x clamp(1 - weight / net push, Min Push Speed Factor 0.15, 1); pulling (walking away with it) x Pull Speed Factor 0.8; under the weight = 0 (strain: the clip changes, the prop wobbles). Max Push Speed (1.3, HeavyObject) still caps it.
- Tip over: (tipper's push limit + everyone pushing it) x Tip Multiplier 1.0 >= weight; a harder tip with more margin (up to x1.6 spin). Standing it back up needs 1.33 x that.
- Surface friction hook (OFF): when on, the push limit is divided by Surface Friction x the ground tag's multiplier (e.g. carpet 1.3, grass 1.5).
- Categories (HeavyObject.Handling; Auto = tag lists, then the old flags): Light (one hand, weapon stays out), Heavy Carry (two hands, the player's weapon is put away and drawn again on put-down), Push Only, Tippable, Team Push. Tag lists now: Heavy Carry = Table, Chair, Bench; Push Only = Sofa, Couch; Team Push = Bed.
- Infected push limits (lb, CarrySettings, per role; a per-definition list beats the role): default 375 (= a Str 4 survivor), Walker 375, Shambler 375, Shuffler 300, Runner 300, Crawler 100 (any crawling infected 100), Fast Crawler 120, Lump / Bloater 900, Bulker / Titan 1500, Behemoth 2000.
- Barricade: props in a shut door's swing zone (1.4 m deep) on the far side hold it shut. Everyone leaning on the door adds their push limit; it goes into the props shared by weight (stacked props add up) minus anyone pushing back from inside. Once the net push beats the props' weight they slide away, and when the zone is clear the door gives as before (latch / lock / integrity).
- Real-world masses (Honestly > Props > Set Real-World Masses, report Assets/-Data/Prop Mass Report.txt): chair 7 kg, office chair 15, stool 4, table 12 / 20 / 35 by size, dining 35, desk 40, bench 25, sofa 45, armchair 30, bed 60, bunk 70, wardrobe 70, locker 40, shelf 30, fridge 80, vending 300, crate 20, barrel 25, cardboard 3, concrete barrier 900. Vehicles (curb kg): car 1500, police 1800, Interceptor 2100, SUV 2100, pickup 2200, van 2000, ambulance 4500, box truck / ZIL 7000, semi 9000, bus 12000, fire truck 15000, tank 20000, wreck 900.
- **Revision 2026-10-29 4 AM (Sean, replaces the push / carry point tables above as the source; the lines above are history):**
  - **Carry limit, 2026-10-31 (Sean; default, Carry Rule = Strength Table):** Carry Base 30 lb (= Strength 0) + Carry Bonus By Strength, no body weight.
    Strength 0..10 = 30, 65, 90, 105, 120, 150, 165, 180, 195, 220, 255 lb (per point +35, +25, +15, +15, +30, +15, +15, +15, +25, +35: the stat shape). Editable on CarrySettings.asset.
    The lines below (body-weight curve) are the Body Weight Curve rule, still selectable; push / pull still uses the body-weight rule.
  - Strength bonus (lb) = body weight (lb) x Curve Scale 1.0 x (Strength / Curve Max Strength 10) ^ Curve Power 2 (CarrySettings "Strength curve").
  - Push / pull limit (lb) = 2 x body weight (lb) + Strength bonus. 190 lb: Str 0 = 380, 5 = 427, 10 = 570 (stats max out at 10).
  - Carry / lift limit (lb) = Base Carry Lbs 50 + Strength bonus. 190 lb: Str 0 = 50, 5 = 97, 10 = 240.
  - Team push / team lift: the total limit is everyone's own limit added up (push: as a vector, opposite sides cancel); speed uses the combined limit (the speed curve above is unchanged).
  - Body weight = the character's Rigidbody / CharacterBody mass; no mass = Default Body Kg 80.
