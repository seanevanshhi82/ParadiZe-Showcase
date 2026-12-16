> **Ztopia is a game about how history is created, remembered, distorted, and inherited while civilization rebuilds after the end of the world.**

# ZTOPIA - Master Character, History & Society Design Document

Revision 1.0 (Consolidated Design Direction). Intended for Systems Design Review.
(The review at the end is clearly marked.)

## LOCKED

**Locked** (design review): Stats, Moral Compass, Outlook, Trait Categories, Fears, Wounds, Anchors, Stress, Hope,
Event Records, Witnesses, Interpretations, Rumors, Myths, Ripple Tiers.

**Resolved answers**
- **Resolve** = "I keep going": fear resistance, panic resistance, sticking with hard tasks, resisting surrender,
  continuing under pain, mental pressure checks. Replaces Grit, Willpower and Mental Toughness (merged; value = their average).
- **Composure** = "I keep my cool": accuracy penalties, mistakes under pressure, emotional outbursts, precision.
- **Influence** replaces Command (values carried over).
- **Hope is a meter**, not a stat, beside Stress (e.g. Pete - Resolve 8, Composure 4, Stress 72, Hope 18).
  Gains: settlement prosperity, success, friends, traditions, anchor engagement. Losses: deaths, betrayals, settlement decline, anchor loss.
- **Traits** are sorted into Background / Personality / Habit / Talent / Mental / Condition; Fear of Heights, Claustrophobic,
  Pyrophobic, Hydrophobic and Afraid of Depths are Fears now, not traits.

**Prototype order**
1. **Farm B** (the "wait" branch) - event record, memories, witnesses, interpretations, wound, relationship.
2. **Wanderers** - party disagreement, Moral Compass reactions, ripple tiers.
3. **Farm C** - secrets, rumors, delayed discovery, historical revision.
4. **School Hallway** - community memory, myth formation, historical truth vs public belief.

**Rule:** don't build 100 fears, 300 traits or 50 flashbacks. Build one chain end to end
(one event, one wound, two witnesses, two interpretations, one rumor, one relationship change, one delayed consequence).
If it feels powerful, the architecture for the whole game is validated.

## Locked Summary (2026-11-01)

The "Locked Survivor Structure".

**Core principle:**
1. What happened?
2. Who remembers it?
3. What do they believe happened?
4. How does that belief change the future?

### The structure
- **13 stats (1-10, 5 = average):** Strength, Reflexes, Agility, Endurance, Dexterity, Awareness, Book Smarts, Street Smarts, Resolve, Composure, Influence, Immunity, Luck.
  - **Resolve** = "I keep going": fear and panic resistance, sticking with hard tasks, resisting surrender, continuing under pain.
  - **Composure** = "I keep my cool": accuracy under pressure, mistakes, outbursts, precision.
- **Moral Compass (six scales, the more negative end on the left):** Cautious-Bold, Ruthless-Merciful, Selfish-Selfless, Suspicious-Trusting, Deceitful-Honest, Cold-Compassionate.
  - All six are in the game. **Deceitful-Honest** and **Cold-Compassionate** came from the farm event.
  - **Deceitful-Honest:** lying, keeping or breaking your word, and honorable vs dishonorable conduct.
  - **Cold-Compassionate:** the tone and intent of what you say (Cold / Blunt ↔ Understanding / Empathetic). It also lets short choice
    labels like [Offer condolences] tell the system what a reply means.
- **Outlook:**
  - Expectation: Optimistic / Realistic / Pessimistic / Fatalistic
  - Worldview: Idealist / Realist / Cynic
- **Trait categories:** Background, Personality, Habit, Talent, Mental, Condition.
  - Rule: being good at something doesn't mean being bad at something else.
  - Stat-in-disguise traits carry stat modifiers.
- **Fears: 40 confirmed** (see the list below). Each fear has:
  - a trigger
  - stress (on trigger and per second)
  - a behaviour
  - a **Comfort Response** (what helps)
  - a severity **per survivor and per fear**: Uneasy / Distressed / Fearful / Panicked / Traumatized (x0.5 / 0.75 / 1 / 1.5 / 2)

  Overlapping fears stack with a cap: the strongest counts full, the others at 50%.
- **Wounds:** what hurt this person. Each has an origin, vulnerability, symptoms and a recovery path. Includes Failed To Act.
- **Anchors:** People, Places, Objects, Duties, Routines. **Faith** takes the place of Religion.
- **Strengths:** what hardship made better, often grown from healed Wounds.
- **Meters:** Stress (0-100, five states), Hope (0-100), and a hidden Trauma.
- **History system:** truth, witnesses, interpretations, rumors, myths.
  - **Event Records:** name, date, place, participants, witnesses, truth, importance, visibility, ripple tier.
  - **Ripple tiers:** Immediate / Near / Life Stage / Historical.
  - **Community memory:** founders, heroes, villains, traditions, holidays, memorials.
- **Time skip = living:** every activity feeds the systems. The list now includes **Teaching** and **Community Work**.

### The 40 fears

| Group | Fears |
|---|---|
| Environmental (15) | Heights, Falling, Darkness, Nightfall, Fire, Water, Afraid of Depths, Storms, Fog, Confined Spaces, Open Spaces, Underground Areas, Ruins, Being Cornered, Cold / Deep Snow |
| Infected (9) | Hordes, Specific Infected Type, Recently Turned, Dead Faces, Corpses (kept separate from Dead Faces), Infection, Being Watched (hypervigilance), Distant Screams, Silence |
| Social (4) | Abandonment, Captivity, Crowds, Outsiders |
| Trigger (12) | Sirens, Gunshots, Hospitals, Needles, Vehicles, Radios, Phones, Mirrors, Children's Voices, Sacred Places, Specific Dates, Animals |

**Notes:**
- **Watch in testing:** Open Spaces and Ruins.
- **For later:** Fear of Failure.

**What's built.** Assets are in `Assets/-Data/Fears`. FearSensor feeds Stress.
- **36 detect by themselves.** Water and depths from swimming, nightfall from the sun, underground from being below the ground, ruins / hospitals / churches / mirrors from named objects nearby, sirens / screams / radios / phones / children's voices from sounds playing, vehicles, being grabbed, and strangers who aren't in your squad.
- **4 need a Fear Trigger Zone or a script:** Cold, Storms, Needles, Specific Dates (no weather, temperature or game clock yet). Zones still work for every fear.
- The full table is in Docs/Trait Master List - Sorted.md.
- **Breaking points are built** (BreakingPoint, on every survivor). At Fraying (75) the break they're heading for is picked from the Moral Compass, Resolve, Composure, Hope, wounds and what's around them, and shown with the reason, so at 100 it's no surprise. Panic, Frozen (can't move), Shutdown (can't move or act), Aggression, Desperate Heroism (fear can't touch them for a while) and Obsession. Afterward Stress drops, Trauma rises, and a freeze can leave the Failed To Act wound.

## Core design philosophy

Ztopia is not fundamentally a zombie game. The infected serve as environmental pressure, much like storms, predators, disease, or war.
The real game is about: People, Communities, Memory, History, Recovery, Civilization, Legacy.

Central design pillar: **Consequences spread through people, not through reputation meters.**
The player is not building a morality score. The player is building a history. That history becomes:
Memories, Rumors, Wounds, Relationships, Community stories, Traditions, Myths.

## The core loop

Experience Event -> Remember It -> Interpret It -> Tell Others About It -> Live With The Consequences

The unique element is not tracking what happened. It is tracking: what actually happened, what people think happened, and how those beliefs shape the future.

## Survivor model (seven layers)

### 1. Stats - what can this survivor do?
Scale 1-10. Most people 4-6. Exceptional individuals 8-10.
- **Physical**
  - Strength: carry weight, heavy weapons, breaking grabs, physical force.
  - Reflexes: attack speed, shield speed, reaction checks.
  - Agility: dodging, balance, stealth movement.
  - Endurance: stamina consumption, sprint duration, fatigue resistance.
  - Dexterity: reloading, lockpicking, fine motor skills, crafting speed.
- **Mental**
  - Awareness: spotting threats, noticing details, environmental perception.
  - Book Smarts: science, medicine, engineering, formal education.
  - Street Smarts: reading people, improvisation, practical solutions.
- **Personal**
  - Resolve ("Can I keep going?"): fear resistance, resisting surrender, resisting panic, continuing difficult actions.
  - Composure ("Can I stay in control?"): accuracy under stress, avoiding mistakes, panic recovery.
  - Influence ("Will others follow me?"): leadership, negotiation, persuasion.
  - Immunity: physical disease resistance.
  - Luck: random event modifier.

### 2. Moral Compass - how does this survivor naturally make decisions?
Scale -1 to +1: Bold <-> Cautious, Selfless <-> Selfish, Merciful <-> Ruthless, Trusting <-> Suspicious.
These influence dialogue, breaking points, decision making, relationship growth.

### 3. Outlook - how does this survivor interpret events?
- Expectation: Optimistic, Realistic, Pessimistic, Fatalistic.
- Worldview: Idealist, Realist, Cynic.

Outlook affects stress recovery, Hope gain / loss, reactions to tragedy, reactions to success.

### 4. Traits - who is this person?
Traits are not wounds. Traits are not fears. Traits describe the person.
**Rule:** being good at something doesn't mean being bad at something else. No unrelated weakness attached to a strength; same-activity trade-offs are fine.
- **Background traits** (permanent): City Kid, Farm Raised, Teacher, Mechanic, Marine, Nurse, Carpenter, Fisherman, Bushcrafter.
- **Personality traits:** Honest, Greedy, Generous, Team Player, Loner, Leader Material, Aloof, Social Butterfly.
- **Habit traits** (can change over time): Constant Snacker, Loud Cook, Overpacker, Campfire Cook, Night Owl, Early Bird.
- **Talent traits** (develop with experience): Marksman, Driver's Instinct, Rope Expert, Grease Monkey, Trap Setter.
- **Mental traits:** Calm, Anxious, Brave, Cowardly, Hypervigilant, Paranoid, Trauma Hardened.
- **Condition traits:** Insomniac, Addict, Allergic, Sickly.

### 5. Fears - what scares this person right now?
Every Fear requires a **Trigger** (what causes it), **Stress** (how much stress is generated) and a **Behavior** (what the survivor actually does). Without all three it is not a Fear.
- **Environmental:** Heights, Falling, Darkness, Nightfall, Fire, Water, Storms, Fog, Confined Spaces, Open Spaces, Underground Areas, Ruins / Collapsing Structures, Being Cornered, Cold / Deep Snow.
- **Infected:** Hordes, Specific Infected Type, Recently Turned, Dead Faces, Corpses, Infection, Being Watched, Distant Screams, Silence.
- **Social:** Abandonment, Captivity, Crowds, Outsiders.
- **Trigger (PTSD-type):** Sirens, Gunshots, Hospitals, Needles, Vehicles, Radios, Phones, Mirrors, Children's Voices, Sacred Places, Specific Dates, Animals.

**Fear severity**, tracked per Fear (not globally): Uneasy, Distressed, Fearful, Panicked, Traumatized.

### 6. Wounds - what hurt this person?
Long-term psychological injuries; unlike fears, wounds are vulnerabilities.
Each wound has an **Origin** (what caused it), a **Vulnerability** (situations that aggravate it), **Symptoms** (how behaviour changes) and a **Recovery Path** (how healing occurs).

| Wound | Origin |
|---|---|
| Survivor's Guilt | Someone died because of them |
| Broken Trust | Betrayed by someone important |
| Unresolved Grief | Loss of family or community |
| Self Loathing | Shame over past actions |
| Death Wish | Failed to save someone important |
| Failed Leader | People died under their leadership |
| Burdened | Too much responsibility |
| Shell Shock | Extended combat exposure |
| Emotional Numbness | Repeated trauma |
| Failed To Act | Froze when it mattered (the Farm B wound) |

Wounds are not necessarily permanent. Depending on time, support and choices they may heal, scar over, or transform into Traits.

**What's built (wounds).** All ten wounds exist, each with what aggravates it, a stat cost, Hope lost per day and a recovery path. What can cause them (always a chance, never certain):
- **From the first days and months (off-screen history):** losing family (Unresolved Grief), leaving someone behind and watching them die (Survivor's Guilt), being left behind or shut out (Broken Trust), seeing many people die (Shell Shock), always having to make the call (Burdened), being pushed out as leader (Failed Leader), doing things they were against (Self Loathing).
- **In play:** freezing at a breaking point (Failed To Act), lashing out (Self Loathing, likelier for kind people), panicking under fire (Shell Shock), breaking again and again (Emotional Numbness), losing a loved one (Unresolved Grief), losing their last anchor (Death Wish).

### 7. Anchors - why does this person keep going?
Among the most important systems in the game.
- **Person:** Spouse, Child, Friend, Mentor.
- **Place:** Settlement, Farm, Neighborhood, Beach, Home.
- **Object:** Wedding Ring, Guitar, Photograph, Journal, Medal.
- **Duty:** Convoy Company, Community, Religion, Militia.
- **Routine:** Reading, Fishing, Gardening, Drinking at Tavern, Storytelling.

Rules: anchors reduce Stress, increase Hope and aid healing. Losing an anchor causes high Stress and Hope loss, and may create or worsen Wounds (not automatically).

**What's built.** Every survivor carries their anchors. While one is present (the person close by, being at the place, still having the object, a duty or routine done recently) it slowly drains Stress and raises Hope. Losing one costs Stress, Hope and Trauma, and may leave a grief wound, likelier for a strong anchor or someone already carrying a lot; losing your last one hits hardest. Survivors from the off-screen history start with theirs: family who lived, the people who saved them, keepsakes, a pet, a duty they took on. Not yet: anchors helping wounds heal, and new anchors forming over time.

### Strengths - how has hardship improved this person?
Not every trauma creates weakness. Examples: Protective, Self Reliant, Community Builder, Crisis Leader, Determined, Tireless, Excellent Judge of Character.
Strengths often emerge from healed Wounds.

**What's built (healing).** Wounds heal slowly while the survivor is calm (Stress under 50), faster with their anchors near and Hope high, slower the deeper the wound. A breaking point sets healing back. A wound halfway healed eases (its triggers hit softer); fully healed it either scars over or, if their Hope is 50 or more, turns into a Strength trait. Scripts can push healing along a wound's recovery path, and a moment of Desperate Heroism heals Failed To Act by half (they acted this time).

**Strength traits (built):** Protective, Self Reliant, Community Builder, Crisis Leader, Determined, Tireless, Excellent Judge of Character, each worth +1 to a stat. Failed To Act can become Protective, Survivor's Guilt can become Determined.

## Active meters

- **Stress (0-100):** short-term pressure that changes constantly.
  - Sources: fear triggers, injury, hunger, fatigue, loss, being outnumbered.
  - States: 0-24 Steady, 25-49 Tense, 50-74 Strained, 75-99 Fraying, 100 Breaking Point.
- **Hope (0-100):** "Do I believe tomorrow can be better?" Changes over days and weeks.
  - Affects stress recovery, motivation, depression-style systems and anchor formation.
  - Hope does NOT replace Resolve.
- **Trauma** (hidden, not player-facing; the player doesn't manipulate it directly): measures overall psychological burden.
  - Used for recovery difficulty, wound formation likelihood and fear escalation rates.
  - Specific Wounds remain the primary consequence system: Trauma is the summary, Wounds are the detail.

## Breaking points

At Stress 100 the survivor suffers a Breaking Point.
- **Outcome depends on:** Moral Compass, wounds, fears, resolve, situation.
- **Examples:** Shutdown, Panic, Frozen, Desperate Heroism, Aggression, Obsession.
- Breaking Points must be **predictable and telegraphed**: players should understand WHY they happened.

## History system

A core system and major gameplay pillar, not lore or flavour.
- **Historical truth:** objective facts, what actually happened. Players rarely know all of it.
- **Witness accounts:** what individuals observed. May be inaccurate or incomplete.
- **Interpretations:** what they believe happened. Two people can witness the same event and reach different conclusions.
- **Rumors:** spread through convoys, taverns, trade, radio and travellers. Rumors distort over time.
- **Myths:** long-term cultural stories that may be accurate, distorted or completely incorrect. Myths shape communities.

### Event records
Events are only created when they matter: when the event changes survival, relationships, leadership, settlement identity, beliefs, fears, wounds, anchors or future opportunities.

Event data: Event Name, Date, Location, Participants, Witnesses, Historical Truth, Event Importance, Visibility, Ripple Tier.

Important distinction: **Event Importance** (how significant the event is to the world) is not the same as **Memory Strength** (how strongly a particular survivor remembers it).

### Memory system
- **Each survivor stores:** Memory (the specific event), Interpretation (what they believe happened), Memory Strength (1-100), Emotional Weight (positive or negative).
- **Memory decay:** minor memories fade, strong memories remain. Retelling stories can strengthen memories, even false versions.

### Community memory
Settlements develop shared history: founders, heroes, villains, traditions, local myths, holidays, memorials, landmarks.
- **School settlement:** Principal's Birthday, Hallway Memorial, Founder's Day.
- **Hilton Head:** Ice Cream Truck, Beaches, Gator Trench Story.
- **Savannah:** Harbor Legends, Founding Fleet, Floating Market.

### Ripple tiers (used when authoring flashbacks)
- **Tier 1 - Immediate** (minutes to days): camp morale, arguments, rewards.
- **Tier 2 - Near** (days to weeks): raids, trade effects, recruitment changes.
- **Tier 3 - Life Stage** (years later): children become adults, witnesses become leaders.
- **Tier 4 - Historical:** community-defining events, such as settlement founding, major battles, the Farm Event.

Historical does NOT mean consequences never change. It means the event becomes part of history.

## Time system

Time Skip is not Waiting. Time Skip = Life. Every activity should affect systems:

| Activity | Effect |
|---|---|
| Sleep | stress recovery |
| Reading | Hope gain, Book Smarts growth |
| Fishing | anchor engagement |
| Drinking | relationships, stress reduction |
| Repairing | talent growth |
| Gardening | settlement improvement, Hope gain |
| Route planning | travel bonuses |
| Visiting a grave | can aid Wounds or aggravate them, depending on survivor state |

## Prototype target

Before expanding content further, build one complete chain. Recommended candidate: **the Farm Event**. Track:
- Historical Truth
- Two Witnesses
- Two Interpretations
- One Rumor
- One Wound
- One Relationship Change
- One Community Consequence
- One Long-Term Payoff

If this chain works, the entire game's framework is validated.

## Final design tenet

The player is not building a character sheet. The player is not building a morality score. The player is not even building a settlement.
The player is building a history. And twenty-five years later the world is still reacting to what people remember, what they believe, and the stories they continue to tell.

---

## Review: how this maps to the current project

### Stats: proposed 13 vs the 16 in code today
| In code now | In the design | Change |
|---|---|---|
| Strength, Reflexes, Agility, Endurance, Dexterity, Awareness, Book Smarts, Street Smarts, Composure, Immunity, Luck | same | keep (purposes as listed) |
| Command | Influence | rename (keeps values; Lead Squad gate -> Influence) |
| Grit, Willpower, Mental Toughness | Resolve | merge into Resolve (today Grit gates the ladder / grab escape / one dialogue line - those move to Resolve) |
| Hope (stat) | Hope (0-100 meter) | stat becomes a meter |
| - | Resolve | new (from the merge) |

Expectation gains **Realistic** (4 options: Optimistic / Realistic / Pessimistic / Fatalistic).

### Already in code that this builds on
- CharacterStats (stats, traits, Moral Compass, outlook, Check() conditions) and TraitDefinition (190 traits). The design's trait categories (Background / Personality / Habit / Talent / Mental / Condition) would be a new category field. Some design traits are new (Farm Raised, Teacher, Marine, Nurse, Carpenter, Fisherman, Hypervigilant).
- Fear of Heights already gates ladders (ProgressionSettings) - a first "Fear" with a trigger and behaviour, but no Stress yet.
- Endurance -> stamina drain and Strength -> carry are built (StatCurve). Reflexes / Dexterity / Agility effects were built and rolled back (2026-10-31), ready to redo.
- Ink dialogue (check / lean / nudge), Settlement rules / opinions / loyalty (SettlementRules), TimeManager, Camping rest.

### New systems needed (in dependency order)
1. **Stat migration** (13 stats, Resolve, Influence) + Expectation "Realistic".
2. **Meters:** Stress (states + sources), Hope, hidden Trauma.
3. **Fears:** data (trigger, stress, behaviour, per-fear severity) + trigger detection.
4. **Event records + memory:** truth, witnesses, interpretations, memory strength, emotional weight, decay.
5. **Wounds / Anchors / Strengths:** data with origin, vulnerability, symptoms and recovery path; anchor gain / loss.
6. **Breaking points:** telegraphed outcomes picked from Moral Compass + wounds + fears + Resolve.
7. **Rumors, community memory, myths;** time-skip activities feeding the systems.

### Farm Event prototype - a concrete plan
- **One EventRecord** "The Farm" (truth: who did what, e.g. "the player took the supplies, the wife died").
- **Two witnesses:** the farmer, plus one roommate. Each gets a Memory with their own Interpretation (e.g. farmer "a neighbour stole while my family died", roommate "we ran").
- **One Rumor** carried to a second settlement by a traveller, distorted ("a raider family robbed the old farm").
- **One Wound:** Survivor's Guilt on the roommate (Option B / C).
- **One Relationship change:** the farmer's opinion of the player.
- **One Community consequence:** farm prices / supply.
- **One Long-term payoff:** the truth discovered years later (Tier 3), resolved by the farmer's Moral Compass.

This needs the stat migration, Stress / Hope, EventRecord + Memory, one Wound and the farmer's opinion - not the whole list.

### Open questions
1. Grit, Willpower and Mental Toughness -> one Resolve stat: OK to merge (values averaged)?
2. Should the 190 existing traits be sorted into the six new categories, and should fears in the trait list (Fear of Heights, Claustrophobic, Pyrophobic, Hydrophobic, Afraid of Depths) move to Fears?
3. Is Hope purely a meter now (no stat)?
4. For the prototype, which branch first: A, B or C?
