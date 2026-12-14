# Trait Categories: Judgment Calls

> **Update 2026-11-01 (Sean's review):** Optimistic (#5) and Cautious (#6) are retired, because the outlook and Moral Compass already cover them. The Endurance trait (#4) is now **Hardy** (+1 Endurance). Lucky / Unlucky (#2) and Keen Eyes / Sharp Hearing (#3) now carry stat modifiers (+1 Luck / -1 Luck / +1 Awareness).

> **Rule (Sean 2026-11-01):** being good at something doesn't mean being bad at something else. A strength never comes with an unrelated weakness. Trade-offs on the same activity are allowed (for example Heavy: carries more, moves slower).

Claude, 2026-10-31 (design lock, step 2). All **185** trait assets now have a design **Kind** (TraitDefinition, Inspector field "Kind").
Five former traits became **Fears** (Assets/-Data/Fears): Fear of Heights, Claustrophobic, Pyrophobic, Hydrophobic, Afraid of Depths.

Your examples from the Master Design doc were followed exactly. Everything else went by its old group, with the exceptions below.
**To change one:** open the trait asset and set Kind. Hand-set values are never overwritten (Honestly > Data > Sort Trait Categories only fills Unsorted ones).

## Totals

| Kind | Count |
|---|---|
| Background | 8 |
| Personality | 28 |
| Habit | 49 |
| Talent | 43 |
| Mental | 14 |
| Condition | 43 |

## Rules used

- **Background:** where they come from, or never learned. Permanent.
- **Personality:** who they are with people, or their character.
- **Habit:** how they tend to do things. Can change over time, and this includes the "bad at it" side of skills.
- **Talent:** a skill that grows with experience.
- **Mental:** the mind and nerves.
- **Condition:** the body, health or senses, or something they're stuck with.

Group defaults:

| Group (Survivor-Traits.md) | Default Kind |
|---|---|
| Food and needs, Sleep and rest, Luck / items / memory | Habit |
| Movement and stealth, Combat, Driving, Swimming and climbing, Camping, Crafting | Talent |
| Mind and nerves | Mental |
| Social and personality | Personality |
| Body and health, Senses | Condition |

## The calls I'd most like you to check

1. **Street Smart and Book Smart → Background.** They share their names with the stats. They might be better merged into the stats or renamed (for example "Grew Up Rough" or "College Educated").
2. **Lucky and Unlucky → Condition.** None of the six categories fits well. Condition reads as "something you're stuck with". They could be Personality if you'd rather.
3. **Senses → Condition.** This covers Keen Eyes, Sharp Hearing, Night Blind and Deaf, which are all physical. Keen Eyes and Sharp Hearing could be Talent if you want them trainable.
4. **Body builds → Condition.** Fast, Slow, Heavy, Light, Tough, Fragile and the Endurance trait (which shares its name with the stat) go here, since there's no "Physical" category.
5. **Optimistic → Personality.** It overlaps the Expectation outlook (Optimistic / Realistic / Pessimistic / Fatalistic). It may belong in Outlook only.
6. **Reckless, Cautious and Overconfident → Personality.** They overlap the Cautious-Bold Moral Compass scale, so they could become starting Moral Compass leans instead.
7. **Negative skill traits → Habit, not Talent.** These are habits that can improve:
   - Butter Fingers, All Thumbs, Jury Rigger, Wasteful Builder, Over-Engineer, Broken Tools
   - Tent Tangle, Wet Wood, Leaky Roof, Trap Trigger, Knot Mess
   - Directionally Challenged, Compass Broken
   - Reckless Driver, Cautious Driver, Road Rage, Gas Guzzler, Stuck in Mud
   - Cautious Climber, Free Solo, Heavy Footed, Stands Out
8. **Background picks beyond your examples:**
   - City Driver
   - Lost in Woods
   - Fish Out of Water
   - Tech Illiterate (never learned)
9. **Mental picks outside "Mind and nerves":** Germaphobe, Forgetful, Pyromaniac.
10. **"Mind and nerves" traits moved to Personality:** Hot-Headed, Methodical, Cold-Blooded, Perfectionist (from Crafting), Storm Chaser (from Camping), Addictive Personality (from Food), Lazy and Hyperactive (from Sleep).
11. **Talent picks outside the skill groups:** Forager, Ration Master, Photographic Memory, Resourceful, Pack Mule.
12. **Condition picks outside Body:**
    - Food and needs: Bottomless Pit, Iron Stomach, Allergic, Food Sensitive, Slow Metabolism, Fast Metabolism, Resistant, Addict
    - Sleep: Insomniac, Sleeps Cold
    - Movement: Clumsy, Loud Breather, Flat Footed, Bogged Down
    - Swimming and climbing: Buoyant, Heavy in Water, Slippery Hands, Cramp Prone
    - Others: Weak Grip, Headlight Blind, Bug Magnet
13. **Open Air and Frustrated Fixer → Mental.** Both are stress sources and could become Fears later. Open Air is a fear of indoors, the opposite of Claustrophobic. Vertigo (a removed duplicate) pointed at Fear of Heights.

## Not done (needs you)

- New traits from your doc (Farm Raised, Teacher, Mechanic, Marine, Nurse, Carpenter, Fisherman, Hypervigilant) **were not created**. You said no new content beyond the five fears.
- **No new fears were authored.** The other fears in your doc's list (Darkness, Storms, Being Cornered, the infected fears and so on) aren't built.
- The fear stress numbers are placeholders, and nothing applies them yet. Trigger detection comes with the Stress step.
