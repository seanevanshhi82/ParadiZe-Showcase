# Flow Charts

> Three systems shown as pictures instead of paragraphs (Sean + Claude, 2026-12-14). GitHub draws these charts automatically; in a plain
> text editor they show as Mermaid code. Start at [Core Concepts](Core%20Concepts%20-%20Quick%20Reference.md) for the written versions.

1. [The Day 2 Farm Event, from arriving to leaving](#1-the-day-2-farm-event-from-arriving-to-leaving)
2. [How a survivor is put together](#2-how-a-survivor-is-put-together)
3. [How a rumor starts and spreads](#3-how-a-rumor-starts-and-spreads)

---

## 1. The Day 2 Farm Event, from arriving to leaving

Day 2 of the apocalypse. Sab and his roommates Lucy and Bex walk through the woods to Hills Farm, owned by Mr. Edward Hill and his wife Kay.
Every choice nudges Sab's Temperament (Bold-Cautious, Selfless-Selfish, Merciful-Ruthless, Trusting-Suspicious) and raises the squad's
Stress. This follows the playable prototype script. *Full story: [Story - Day 2 Farm Event](Story/Story%20-%20Day%202%20Farm%20Event.md).*

```mermaid
flowchart TD
    Start(["Sab, Lucy and Bex come out of the woods at Hills Farm"]) --> Sacks["Sacks of supplies sit by an empty wagon<br/>Lucy: let's grab those sacks and hurry back"]
    Sacks --> C1{"Choice 1"}
    C1 -->|"Grab the supplies<br/>3 sacks"| Crash
    C1 -->|"Look for the farmer<br/>no sacks"| Crash
    Crash["A loud crash from the house"] --> C2{"Choice 2<br/>Think a second / Help / Leave"}
    C2 --> Scream["A scream<br/>Lucy: We need to leave NOW!"]
    Scream --> C3{"Choice 3"}
    C3 -->|"Check alone"| Reveal
    C3 -->|"Follow me"| Reveal
    C3 -->|"Leave"| Race

    Reveal["Kay runs out the door. Mr Hill backs out after her,<br/>shotgun aimed at their infected granddaughter Sally"] --> C4{"Choice 4"}
    C4 -->|"Tell him to shoot"| R1["He can't do it. Sally bites Kay, and Sab shoots Sally.<br/>Kay says goodbye and walks off with the shotgun. One blast.<br/><b>Kay and Sally die.</b> He's grateful: farm 100%, big discount,<br/>two graves in the backyard on later visits"]
    C4 -->|"Shoot her yourself"| R2["Sab does what Mr Hill couldn't.<br/><b>Kay lives.</b> Farm 120%, and a truckload<br/>of supplies arrives the next day"]

    Race["Run for the tree line. A shotgun blast at the halfway mark:<br/>5 seconds to reach the trees"] --> Porch["Mr Hill staggers onto the porch.<br/>Kay and Sally are both dead inside"]
    Porch -->|"Made it"| OA["Unseen. He notices the missing sacks:<br/>I'll find you, I swear I'll find you.<br/>Suspicious, and starts investigating"]
    Porch -->|"Too slow"| Seen["He sees Sab and aims:<br/>You were here and you didn't help"]

    Seen --> C5{"Choice 5"}
    C5 -->|"I froze"| R5a["Just please go.<br/>A final blast behind you"]
    C5 -->|"It happened too fast"| R5b["Take the sack and leave me be.<br/>A final blast behind you"]
    C5 -->|"Run"| R5c["Sab throws his sack and runs. A missed shot:<br/>don't you ever come back. 2 sacks"]
    C5 -->|"Shoot first"| Slow["Time slows. A bird hangs in mid-air.<br/>Sab draws his handgun"]

    Slow --> C6{"Choice 6"}
    C6 -->|"Shoot and run"| R6["Everyone misses. He'll trade with the group,<br/>but never with Sab directly. 2 sacks"]
    C6 -->|"Shoot him"| Down["Mr Hill goes down, wounded"]
    Down --> C7{"Then"}
    C7 -->|"I'm sorry"| R7a["Back away, gun up. He lives,<br/>overcharges you, farm 70%"]
    C7 -->|"Offer help"| R7b["Patch him up. He hates you at first,<br/>but can become an ally over time"]
    C7 -->|"Finish him off"| R7c["The farm is yours, but nobody knows how to farm.<br/>Harvests start near zero and take years to recover"]
    C7 -->|"Take over the farm"| R7d["You work for us now. Take his truck.<br/>He hates you forever and walks with a limp. Farm 50%"]

    R1 & R2 & OA & R5a & R5b & R5c & R6 & R7a & R7b & R7c & R7d --> Leave(["Back through the woods. The results screen shows<br/>who lived, sacks carried, meter changes and the farm's future"])

    OA -.->|"Later"| Hunt["He hunts the thief. Deny it,<br/>or plant empty sacks on a neighbour's land"]
    Hunt -.-> Years["Years later, doubt creeps in. If he learns the truth:<br/>rage and revenge on you, or guilt that destroys him"]
```

**Mr Hill's opinion of you** after each ending, from grateful to hateful: Shoot her yourself +80 · Tell him to shoot +50 · It happened too
fast -20 · Made it unseen -30 · I froze -40 · I'm sorry -50 · Run, Shoot and run -80 · Offer help -90 · Take over the farm -100.

---

## 2. How a survivor is put together

There's no character creator screen. Every survivor is built like a life: about 35 years of history give them a **slight head start**, and
everything else is learned by doing it in the game. *Full: [Characters: Quick Reference](Characters%20-%20Quick%20Reference.md),
[Life History](Systems/Specs/Life%20History%20System%20Spec.md).*

```mermaid
flowchart TD
    subgraph LIFE["Their life before"]
        Gen["Generation<br/>Old World Adult / Grew Up Fast / Born To The Fall"]
        Job["Occupations<br/>main job full, side job half"]
        Hob["Hobbies, 1 to 3"]
        Exp["Life experiences<br/>and missing experiences"]
    end

    Base["Base stats, 1 to 10, most people 4 to 6<br/>Strength, Reflexes, Agility, Endurance, Dexterity,<br/>Awareness, Book Smarts, Street Smarts,<br/>Resolve, Composure, Influence, Immunity, Luck"]

    Gen -->|"one background trait"| Traits
    Job & Hob & Exp -->|"+1 to a stat, never above 10"| Base
    Job & Hob & Exp -->|"small skill head starts"| Skills["Skills, 0 to 100"]

    Traits["Traits, 6 kinds<br/>Background, Personality, Habit, Talent, Mental, Condition"] -->|"stat modifiers"| Base
    Mind["Temperament: 4 sliding scales<br/>Outlook: Expectation + Worldview"]
    Heart["Fears, Anchors"]

    Base & Traits & Mind & Heart --> Survivor(["The survivor"])

    Survivor --> Play["In play"]
    Play -->|"Resolve and Composure resist"| Stress["Stress, Hope, hidden Trauma"]
    Play -->|"first success reveals a skill,<br/>repeats raise it"| Skills
    Play -->|"level ups"| Base
    Play -->|"choices push the scales"| Mind
    Stress -->|"100 Stress"| Break["Breaking Point, chosen by<br/>Temperament, wounds and fears"]
    Stress -->|"hard events"| Wounds["Wounds"]
    Wounds -->|"heal, scar over,<br/>or become a trait"| Traits
```

---

## 3. How a rumor starts and spreads

Nobody in the world knows the full truth. People know what they saw, what they *think* it meant, and what someone told them. *Full:
[Master Design](Design/Master%20Design%20-%20Character,%20History%20&%20Society.md) (History system),
[Factions & Relationships](Factions%20%26%20Relationships%20-%20Quick%20Reference.md) (Love/Hate rumors).*

```mermaid
flowchart TD
    Event(["Something happens<br/>the historical truth"]) --> Seen{"Did anyone see it?"}
    Seen -->|"No"| Secret["It stays a secret,<br/>until it's found out later"]
    Seen -->|"Yes"| Witness["Each witness sees only part of it"]
    Witness --> Interp["They decide what it meant,<br/>shaped by Temperament, Outlook<br/>and how they feel about the people involved"]
    Interp --> Memory["Memory: strength 1 to 100, good or bad feeling"]
    Memory -->|"not talked about"| Fade["Details fade; only the point is kept"]
    Memory -->|"told to someone"| Tell["Rumor<br/>told at taverns, by traders, travellers,<br/>convoys and over the radio"]
    Tell --> Change["Each retelling: confidence drops,<br/>details shift, blame can land on someone else"]
    Change --> Listener{"Does the listener<br/>trust the teller?"}
    Listener -->|"No"| Doubt["Shrugged off"]
    Listener -->|"Yes"| Believe["Believed: opinions, prices,<br/>trust and grudges change"]
    Believe -->|"retelling strengthens memories,<br/>even false ones"| Tell
    Believe -->|"told for years"| Myth(["Community memory or myth<br/>true, twisted or completely wrong"])
    Secret -.->|"a witness turns up,<br/>a record, a slip of the tongue"| Witness
```

**Farm example:** Sab grabs the sacks and escapes unseen. Mr Hill only knows *someone* was there. A traveller hears a version of it at
the next settlement: "a raider family robbed the old farm." Twenty years on, kids in that settlement may grow up believing it.
