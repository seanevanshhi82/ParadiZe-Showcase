# Factions & Relationships: Quick Reference

> Everything about groups and how people feel about each other: squads, factions, home bases, Love/Hate, emergent factions, faction sites,
> grudges and memory, on one page. Each entry names the doc with the full version. (Sean + Claude, 2026-12-13.)
>
> **A single survivor's stats, Moral Compass, traits, fears and meters** are on the companion sheet:
> [Characters: Quick Reference](Characters%20-%20Quick%20Reference.md).
> Shared world systems (Noise, the Day 2 Farm Event) are in [Core Concepts](Core%20Concepts%20-%20Quick%20Reference.md).

Status key: ✅ in the game · 🔨 in progress · 🔁 porting from the prototype · 📋 designed, not built.

---

## Love/Hate: the relationship engine (Pixel Crushers plugin) ✅

Much of the relationship side runs on **Love/Hate**, a Unity plugin by Pixel Crushers (third-party, so its code isn't in this repo). Our own
scripts expand and supplement it where it stops.

What it gives us:
- **Faction database:** every faction, with **parent factions** whose relationships they inherit.
- **Affinity** (-100 to +100): how each person feels about each other person and faction. Characters can **switch factions**.
- **Deeds and witnesses:** people see what others do and judge it against their own personality traits.
- **Memory:** short- and long-term memories that expire.
- **Rumors and gossip:** people pass on what they remember; each rumor's **confidence** drops with every retelling and depends on how much
  they trust the teller.
- **Emotions** (pleasure, arousal, dominance).

*Full: Design - Emergent Factions & Grudges, section 7 (what Love/Hate covers vs what we add).*

## Our scripts on top of Love/Hate

| Script | Status | What it does |
|---|---|---|
| `Squad/SquadManager.cs` | ✅ | Squads: Player, Allied, Neutral or Hostile. The player leads; control passes to another member on death; AI members follow in formation and fight threats |
| `Squad/SquadCommandMenu.cs` | ✅ | Orders for the player's squad |
| `Factions/FactionHomeBase.cs` | ✅ | Marks a place as a Love/Hate faction's home base (e.g. the Hawks at the high school), with its leader and second in command |
| `Factions/FactionBaseManager.cs` | ✅ | All home bases, and which ones the player has discovered |
| Settlement rules, government, jobs, camps | 🔁 | How a faction runs once it exists: food policy, watch, jobs, laws, who leads. *Full: Faction-Base-Camp-Design* |
| Family / friend links, grudges, game-time memory | 📋 | See below |

## How factions come to exist 📋

**Emergent factions:** factions aren't spawned, they grow. Every group starts as **frightened strangers** who don't trust each other, some
sure it will all blow over, some adapting fast. What happens to them decides what they become. *Full: Design - Emergent Factions & Grudges.*

**Faction sites:** map areas with pros and cons (defenses, water, food, parts) that gently nudge a group toward an intended faction. Left
alone, the auto shop and tow yard become the **Gearheads** (mechanics who repair and upgrade vehicles); Alljoy Boat Landing becomes the **May
River Runners** (a floating outpost of lashed-together boats). Bad luck can knock a group off its path.

**Encounters:** groups pick where to go and when; they only meet when both choose the same place at the same time, and both sides choose
what happens. One encounter can turn would-be Gearheads into a starving tribute camp, raiders, or nothing at all.

**After forming:** the same faction can end up anywhere on a spectrum (the Runners as a peaceful fishing village, or an armored blockade
controlling the waterways); splits and new leaders can change it further.

## Grudges and memory 📋

**Grudges:** death is permanent, but grudges aren't. Kill someone, and their relatives, friends or whole group may come for you.
Moral Compass decides how they respond: hunt, confront, forgive, or wait years. Our own design, not a copy of the Nemesis system.

**Fading memory:** people keep the point but lose details. Blame can land on the wrong person, stories change in retelling, and doubt can
grow over years (the farmer in the Day 2 Farm Event). Builds on Love/Hate's memories and rumors.

## How it connects to the character sheet

Moral Compass, Outlook, traits (Trusting, Honest, Oblivious, Perceptive...) and Stress drive who trusts whom, who leaves a group, how people
react to deeds and rumors, and how they respond to a grudge. Those are defined on the
[Characters: Quick Reference](Characters%20-%20Quick%20Reference.md) sheet.
