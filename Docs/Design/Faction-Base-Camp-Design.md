# Faction, Base and Camp Design

> **REBUILT 2026-10-25 after the PC crash.** The original (Sean + Claude, 2026-10-20, with a build order) was lost.
> This copy was rebuilt from the design notes at the top of `Settlement.cs`, `SettlementRules.cs`,
> `SettlementGovernment.cs`, `Camping.cs`, `CampLoot.cs`, `SurvivorRelax.cs`, from `Assets/-Data/Claude Changes.txt`
> and from `Docs/Team Discussion.txt`. The section numbers match what the scripts point to (government and defence
> = sections 3-4, camps = section 9). Wording is a summary of what was built, so ideas from the original that were
> never built may be missing - Sean, add anything you remember.
>
> Numbers for everything below are in `Docs/Formulas and Percentages.md`.
>
> **How factions come to exist** (strangers growing into a faction, encounters, tribute, splits, grudges): see
> [Design - Emergent Factions & Grudges](Design%20-%20Emergent%20Factions%20%26%20Grudges.md) (2026-12-13). This doc covers how a faction runs once it exists.

---

## 1. The faction

- The player's faction is the player squad plus everyone living at its bases (Residents). Allied squads are friends,
  Neutral squads leave everyone alone unless attacked, Hostile squads fight anyone else (SquadManager).
- Each person carries **Loyalty** (0-1), **Conformity** (0 rebellious - 1 conformist), **Morale** (Comfort), a
  **Standing** in the base (0-100) and an opinion of the leader. Traits will set these later (Docs/Survivor-Traits.md).
- **Obedience** comes from conformity, loyalty and morale. It decides whether someone keeps each rule (rolled daily).
- **On the road vs at base:** inside a settlement's area = "at base" (its policies apply). Outside every settlement =
  "on the road" (squad / convoy rules, people eat from their own bags at their own times).

## 2. Bases (Settlement)

- A Settlement is an empty at the middle of the base (Tools > Make Base). Its area is the polygon of its
  **Perimeter Points**; a point named "Gate..." puts a gate in the side that starts there. Fewer than 3 points =
  a Box Collider or a Radius.
- **A base is a safe zone with a real border** (Sean 2026-10-20): Tools > Base > Build Fence Along Perimeter lines
  each side with the Fence Prefab and the Gate Prefab (a hinged Door: open / close / lock / brace).
  **Secure** = every piece standing and every gate shut. Infected Inside are counted.
- For now the way in / out is a gate. Climbing over and sneaking out come later.
- **Residents** live at the base outside any squad (sheriff, cooks, guards). They count as our side and get rations.
- **Stores**: the base's food and water. Communal meals and rations come from here.
- First base in the test scene: "Base (Apartments)" at Sab, 80 x 80 m fence square, Mac as sheriff.

## 3. Government (who decides rule changes)

- **Single Leader** - the leader decides, fast. Unpopular changes cost the leader the most opinion.
- **Leader + Advisors** - the leader decides after hearing the advisors (votes logged). People feel they have a voice.
- **Triad** - three rulers vote, 2 of 3 to pass. Slower.
- **Council** - the council votes, majority to pass. Slowest, most morale.
- A failed vote locks that rule for a day. The survivor you control always votes yes on their own proposal.
- **Succession:** when the leader dies, the member with the best standing takes over; morale dips for 2 days.
  A dead triad / council member is replaced the same way.

## 4. Defence (who protects it)

- **Volunteers** (default), **Militia** (everyone takes watch turns, a little sloppier), **Security Force** (only the
  watch crew stands watch, never skips), **Sheriff + Deputies** (deputies always report like the sheriff),
  **Standing Army** (an extra guard per shift, half the dozing, but it feels like a barracks), **Elite + Recruits**
  (the elite never doze and spot further).

## 5. Rules and laws

- **Tiers:** Suggestion < Custom < Policy < Order < Law. "Rule" means any of them.
- Each rule has an **Enforcement** (how likely a breach is noticed), a **Punishment** (Disliked < Lecture < Extra Duty
  < Fine < Prison < Exile < Execution) and the hours it is in force.
- **A breach only counts if someone sees it** (Sean). The sheriff always reports; anyone else by chance.
  Out after curfew / out alone is caught walking back in. Squad mates never report each other (Sean's rule, kept).
- Rules built: **Night Curfew**, **Never Alone**, **Lights Out**, **Quiet Hours**, **Keep Watch** (WatchDuty),
  **Rationing**. Listed for later: **No Stealing** (needs theft), **Murder** (major crime).
- **Leader May Authorize** (per rule, off by default): anyone out with the survivor you control is exempt
  (a mission the leader leads).
- **For now (Sean 2026-10-20): Yell Only** - every catch is a telling-off; the sheriff shouts it. The sheriff also
  warns anyone heading out after curfew. Exile / execution only for major crimes. A small group (under 8) never goes
  past a fine. Severe sentences on the survivor you control are announced, not carried out (story later).
- **Opinions:** everyone likes or dislikes each rule (their nature, the rule, how harsh it is, how it hits them - hungry
  people hate strict rations, tired people hate the watch - plus a personal leaning). Disliked rules cost morale daily;
  harsh enforcement wears loyalty; seeing a punishment moves morale.
- **Unrest:** complaining -> protesting (refuse their most disliked rule) -> frustrated (demand a repeal, then leave the
  faction). Fixing the cause ends it. The survivor you control never leaves.
- **Rule Book screen** (at base: L, or hold Start 1 s): change a rule; the change takes effect after a delay by tier,
  then the rule is locked for a few days. Rationing, food policy and watch policy are rules and change the same way.
- Source for the laws design: Sean's laws proposal + Lois's research (`_cody_tmp\lois_reports\Laws_Research_1021.md`, old PC).

## 6. Food policy (build step 1)

- **Individual** - daily ration from Stores into each bag at Ration Hour; people eat at their own loose times.
- **Household** - same, but a household shares meal times.
- **Communal** - no hand-outs; everyone eats together at the Meal Hours from the Stores.
- **Mixed** - household rations + a communal meal.
- **Rationing:** Full / Reduced / Strict. Empty stores = missed meals. As a rule, someone who doesn't keep Rationing
  sneaks extra food at night (a breach if seen).
- Hunger and thirst are slow and almost never deadly (Sean): "hungry" is common, starving is rare.

## 7. Watch (build step 3)

- Watch hours (21:00-06:00) cut into shifts; guards stand at Watch Posts (Tools > Base > Add Watch Post; none = gates).
- **Watch Policy:** Rotation (whoever stood watch longest ago; Extra Duty first), Random Pick, Crew (the watch crew in turn),
  None (risky).
- A picked AI may skip (Keep Watch rule) and a tired guard may doze - both are breaches if noticed.
- An awake guard who spots infected raises the alarm; an Alarm Bell wakes the whole base. Dogs never sleep.
- The player is only picked with Player Takes Turns (a notice only). Guards are exempt from Lights Out.

## 8. Jobs (build step 4)

Jobs list: who, the job, an optional Work Spot, working hours. Residents always; squad members while the squad is idle at base.

- **Sheriff** - patrols inside the fence, catches, warns.
- **Watch** - on the Watch Crew.
- **Gatekeeper** - opens the gate for our people and shuts it after them; keeps it shut and locked while infected are near
  or the alarm is up. With no gatekeeper our AI open a closed unlocked gate themselves and it swings shut.
- **Quartermaster** - daily stores count (warning under 3 days); can set the rationing level.
- **Cook** - a communal meal with the cook on duty gives extra morale.
- **Builder** - repairs the weakest fence piece (stands fallen pieces back up).
- **Medic** - patches up the most hurt person in the base.
- **Scavenger, Radio Operator, Farmer, Fisher** - listed for later; for now they go to their Work Spot.

## 9. Camps (build step 5)

- Hold Select 1 s (or K) when the squad is safe (no fight, not driving, not in a base): the camp screen opens, the game holds.
- **Camp kind:** Quick Rest (2 h, maybe a meal), Overnight Camp (until 7:00), Encampment (1-2 days, a forward post).
- **Fire:** none / small / campfire - warmth and morale, but seen and smelt at night.
- **Meal:** what we carry, MREs, canned, preserved, what we catch, home cooked, no meal.
- **Leader's call:** celebrate / party / pray.
- **Tasks per person** (unassigned = Free Time by their needs; low morale may do nothing): Forage, Scavenge, Hunt,
  Fish (water close by), Fortify, Rest, Nap then Watch, Watch then Nap, Night Watch, Relax.
- Start: the screen fades, time passes (TimeManager.Skip), then a report: what each task brought in and how everyone is.
- **Trouble:** each hour a chance infected wander in - more with nobody watching while others sleep, a fire at night, a
  party, people out scavenging; less once fortified. Watched = they come from the treeline with a warning; unwatched =
  already close. Trouble cuts the camp short.
- The camp stays (fire burning) until the squad walks 30 m away or breaks camp.
- Loot: `Assets/-Data/Resources/Camp Loot` (Tools > Camps > Make Camp Items): forage, scavenge, hunt, fish and a rare surprise.
- Sleep quirks come with the survivor traits.

## 10. Build order and status

| Step | What | Status |
|---|---|---|
| 1 | Food policy, stores, rations | Built 2026-10-20 (tested) |
| 2 | Base rules, sheriff, perimeter fence | Built 2026-10-20 (tested) |
| 3 | Watch policy + night shifts | Built 2026-10-21 (compiled, not play-tested) |
| 4 | Jobs: sheriff, quartermaster, gatekeeper, cook, builder, medic | Built 2026-10-21 (not play-tested) |
| 5 | Camps | Built 2026-10-21 (not play-tested) |
| 6 | Government and defence types (+ rule opinions, unrest, Rule Book) | Built 2026-10-21 (not play-tested) |
| 7 | Survivor traits wired in (Docs/Survivor-Traits.md) | Next |
| Later | Climbing over walls / sneaking out, theft (No Stealing), murder detection, deferred punishments for the player, Mac fighting outside a squad, Scavenger / Radio / Farmer / Fisher jobs, making Coligny a Settlement | Not started |

Note: steps 4-6 have no entries in the surviving `Claude Changes.txt` (the log on the new PC stops at the 10-21 watch
entry); they are known from the scripts themselves (file dates 2026-10-21).
