# Story: Day 2 Farm Event + Time Rules

Sean's design (2026-10-31), recorded by Claude. Design notes only, nothing built. Places are based on real locations in Bluffton, South Carolina.

## Time

- **Real time, 1:1:** one hour in game is one hour in real life.
- **Fast forward by doing a task:** anything redundant or boring to play through can skip time. Examples: taking a nap, waiting, helping repair an engine, loading or unloading cargo, a drink at the bar, planning a travel route, reading a book.
- To check: how this fits the existing TimeManager / camping rest skip.

## The event (the main character's origin, Day 2 of the apocalypse)

The main character and 2 roommates leave their apartment and walk a short way through the woods to a farm.

**Before the farm: the apartment (Sean, 2026-12-15).** The group starts in the apartment: the main character (Sab), **Lucy** and
**Bex**. After the outbreak starts and they realize there are infected, they check on the other apartments in the building. In one
of them they find a **child whose parents have turned**, and they rescue the child. Someone has to stay back with the child, so
only **one** of the two roommates goes with Sab to the farm; the other stays at the apartment.

**Arrival.** At the tree line there's a small wagon with supplies on it and bags beside it. No one is around. Choices:
- grab some supplies and rush back to the woods
- look around for the farmer
- try to pull the wagon

Shortly after, screams for help come from the farmhouse. The player chooses:
- **A** go and investigate
- **B** pause in fear and wait
- **C** grab food and run

This choice sets the starting point of the **Bold ↔ Cautious** meter.

### Option A: rush in
The farmer has a shotgun and is trying to pull his infected granddaughter away from his wife, who is holding her off with a chair. The player can intervene and kill the granddaughter, saving the wife, who survives for the rest of the story.

**Outcome:** the farmer loves you. He works the farm for years and keeps you supplied, free while your group is small and at a reduced cost as it grows. His wife appears in later flashbacks.

### Option B: wait
A shotgun blast. The farmer runs out in shock, planning to kill himself: the shot killed both the granddaughter and his wife. He sees you and points the gun: "what are you doing here?" Dialogue leads to one of two things:
- he blames you for not helping, or
- he accuses you of stealing while his family died.

That forces either a **showdown**, or a warning that he'll shoot you if you come back.

**Outcomes:**
- **He hates you.** It takes a long time before he'll do business with you, and a lot before he fully forgives you, if he ever does.
- **You kill him in the showdown** and take the farm. But you don't know how to farm, so without help or learned knowledge every harvest is poor and limited until you find someone who can manage it.

### Option C: grab and run
As you vanish behind the tree line, you see him run onto the porch. He's about to kill himself, sees the missing supplies, becomes enraged, and swears vengeance on whoever did it.

**Outcome:** you escape with a good amount of supplies, but he hunts for the thief. He searches and accuses the few neighbouring houses, and eventually you. You can:
- deny it
- blame someone else, e.g. plant a couple of empty bags at the edge of a neighbour's property, then point him there or wait for him to find them himself

He takes his revenge on them, stops suspecting you, and trades with you as normal. **But** there's always a chance he finds out the truth later. Depending on how long after, he either seeks revenge on you, or is plagued with guilt over murdering his innocent neighbours, neglects the farm, and production plummets.

## What it feeds

- **Trauma and stress** for survivors and NPCs. Most NPCs are playable or recruitable somehow during the story. A group can carry heavy guilt for not helping, for stealing, or for causing the other family's deaths.
- **Moral Compass meters:**
  - Bold ↔ Cautious (the A / B / C choice)
  - Merciful ↔ Ruthless
  - Selfless ↔ Selfish
  - Trusting ↔ Suspicious (Sean: "people that are liars are often the most suspicious of others": lying / framing pushes toward Suspicious)
- **Relationships:** the farmer's opinion of you (love / hate / suspicion / hidden truth) drives supply prices and access, and the farm's output.

### Suggested meter nudges (Claude's first guess, for Sean to set)

| Choice | Cautious-Bold | Selfish-Selfless | Ruthless-Merciful | Suspicious-Trusting |
|---|---|---|---|---|
| A: rush in, save the wife | toward Bold | toward Selfless | (killing the infected child: neutral or slight Ruthless) | - |
| B: wait | toward Cautious | slight Selfish | - | - |
| B: showdown, kill the farmer | toward Bold | toward Selfish | toward Ruthless | - |
| C: grab and run | toward Cautious | toward Selfish | - | - |
| C: deny it | - | - | - | toward Suspicious |
| C: frame a neighbour | - | toward Selfish | toward Ruthless | toward Suspicious (liar) |

Systems this needs that don't exist yet: Stress / trauma (see Docs/Stat Effects.md "Planned"), NPC opinion / memory of the player, "secret found out later" events, farm production and trade prices, and the fast-forward-by-task system.

## Later paths of Option C (planned, not scripted yet; Sean + Claude 2026-12-13)

The frame-a-neighbour branch keeps playing out for years (up to ~25) after Day 2. Nothing here is decided at the start: it runs off the farmer's memory, Moral Compass and what he finds.

> **Duplicate Reference from (Design - Emergent Factions & Grudges)**
> **Grudges:** death is permanent, but grudges aren't. Kill someone, and their relatives, friends or group may come for you; Moral Compass
> decides whether they hunt, confront, forgive or wait. **Fading memory:** people keep the point but lose details, so blame can land on the
> wrong person and doubt can grow over the years. **Love/Hate** (plugin) tracks who witnessed what, memories, rumors and affinity.


1. **The killing.** The farmer finds the planted sacks (or is pointed to them), snaps, and kills the neighbour, whom he blames for his wife's and daughter's deaths. The neighbour's family / friends now hold a grudge too, aimed at the farmer (the wrong target for the theft, the right one for the killing).
2. **Doubt.** As the years pass the farmer's certainty fades (memory blurs, details don't add up). Small events can feed it: someone mentions the neighbour was away that day, an old trade record, a witness.
3. **The truth.** He finds out the neighbour wasn't even home when the goods were stolen. What he does depends on who he is by then and whether he learns *who* lied:
   - **Rage:** he learns it was the player and becomes a revenge hunter (grudge system).
   - **Guilt:** he can't place the blame on anyone but himself. He killed a man he knew well and never let him explain. He neglects the farm, production falls, and in the darkest version he takes his own life over a lie the player told 25 years earlier.
4. **Ripples.** Anyone who knew of or took part in the lie carries it: Stress / Trauma for squad members who helped plant the sacks, Hope loss, and Suspicious-Trusting / Deceitful-Honest reactions when they hear what happened. The neighbour's family may learn the truth too and turn their grudge from the farmer to the player.

Systems it needs: NPC memory that fades and can be wrong (misplaced blame, details lost in retelling), a "secret found out later" event, grudges / revenge passed to relatives and friends (permanent death; our own design, NOT a copy of the WB Nemesis patent), and long-time-skip events.
