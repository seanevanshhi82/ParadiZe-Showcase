# Flow Charts

> Three systems shown as pictures instead of paragraphs (Sean + Claude, 2026-12-14). GitHub draws these charts automatically; in a plain
> text editor they show as Mermaid code. Start at [Core Concepts](Core%20Concepts%20-%20Quick%20Reference.md) for the written versions.

1. [The Day 2 Farm Event, from arriving to leaving](#1-the-day-2-farm-event-from-arriving-to-leaving)
2. [How a survivor is put together](#2-how-a-survivor-is-put-together)
3. [How a rumor starts and spreads](#3-how-a-rumor-starts-and-spreads)

---

## 1. The Day 2 Farm Event, from arriving to leaving

Day 2 of the apocalypse. Sab and a follower walk through the woods to Hill's Farm, owned by Mr. Edward Hill and his wife Kay.
Every choice nudges Sab's Moral Compass. Two charts: **the approach** (the tree line to the house) and **spotted by Mr Hill** (what
happens if you're caught with his supplies). Circles are events (a sound or an action), squares are outcomes, and each wide arrow is a
choice, coloured by what it says about you: red Bold, yellow Cautious, green Kind, purple Harsh. Every path where Mr Hill dies ends in
the shared **Take Over Farm** outcome. *Every branch, line and stat change: [Farm Event: Branches & Outcomes](Story/Farm%20Event%20-%20Branches%20%26%20Outcomes.md). Story: [Story - Day 2 Farm Event](Story/Story%20-%20Day%202%20Farm%20Event.md).*

### Chart 1: The approach

![Farm event chart 1: the approach](Charts/Farm%20Event%201%20-%20The%20Approach.svg)

### Chart 2: Spotted by Mr Hill

![Farm event chart 2: spotted by Mr Hill](Charts/Farm%20Event%202%20-%20Spotted%20by%20Mr%20Hill.svg)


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
    Mind["Moral Compass: 4 sliding scales<br/>Outlook: Expectation + Worldview"]
    Heart["Fears, Anchors"]

    Base & Traits & Mind & Heart --> Survivor(["The survivor"])

    Survivor --> Play["In play"]
    Play -->|"Resolve and Composure resist"| Stress["Stress, Hope, hidden Trauma"]
    Play -->|"first success reveals a skill,<br/>repeats raise it"| Skills
    Play -->|"level ups"| Base
    Play -->|"choices push the scales"| Mind
    Stress -->|"100 Stress"| Break["Breaking Point, chosen by<br/>Moral Compass, wounds and fears"]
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
    Witness --> Interp["They decide what it meant,<br/>shaped by Moral Compass, Outlook<br/>and how they feel about the people involved"]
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
