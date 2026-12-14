# Characters: Quick Reference

> Everything that describes a single survivor: stats, Moral Compass, outlook, traits, meters, fears, wounds, anchors and afflictions, on one
> page. Each entry names the doc with the full version. (Sean + Claude, 2026-12-13.)
>
> **Groups, factions and how people feel about each other** are on the companion sheet:
> [Factions & Relationships: Quick Reference](Factions%20%26%20Relationships%20-%20Quick%20Reference.md).
> Shared world systems (Noise, the Day 2 Farm Event) are in [Core Concepts](Core%20Concepts%20-%20Quick%20Reference.md).

Status key: ✅ in the game · 🔨 in progress · 📋 designed, not built.

---

## Who they are

**Stats** ✅ (1-10, most people 4-6): Strength, Reflexes, Agility, Endurance, Dexterity, Awareness, Book Smarts, Street Smarts, Resolve
("can I keep going?"), Composure ("can I stay in control?"), Influence ("will others follow me?"), Immunity, Luck. Survivors level up and
spend points. *Full: Master Design - Character, History & Society.*

**Moral Compass** ✅: six sliding scales for how a survivor naturally makes decisions, the more negative end on the left:
**Cautious-Bold, Ruthless-Merciful, Selfish-Selfless, Suspicious-Trusting, Deceitful-Honest, Cold-Compassionate**. The first four are in the game; Deceitful-Honest (lying, keeping your word, honorable conduct) and
Cold-Compassionate (the tone and intent of what you say) are 📋 designed. Choices push them over time (lying pushes toward Deceitful). They shape
dialogue, decisions, relationships and breaking points. *Full: Master Design.*

**Outlook** ✅: how a survivor interprets events. **Expectation** (Optimistic, Realistic, Pessimistic, Fatalistic) plus **Worldview**
(Idealist, Realist, Cynic), so a "Pessimistic Idealist" is possible. Affects Stress recovery, Hope, and reactions to tragedy and success.
*Full: Master Design.*

**Traits** ✅ (185 defined; effects being wired one at a time): who the person is, in six kinds: Background, Personality, Habit, Talent,
Mental, Condition. Rule: a strength never comes with an unrelated weakness. Examples used in the design docs: **Chatty** (talks more, can
attract attention), **Clumsy** (drops things, makes noise), **Oblivious** (can't read the room), **Perceptive** (reads moods), **Picky Eater**
(refuses disliked food until near starvation). *Full: Systems/Traits/Trait Master List - Sorted, Survivor-Traits.*

**Anchors** 📋: why a person keeps going: a person, place, object, duty or routine. Anchors lower Stress and raise Hope; losing one hurts and
may cause a Wound. *Full: Master Design.*

## How they're holding up

**Meters** ✅
- **Stress** (0-100, changes constantly): 0-24 Steady, 25-49 Tense, 50-74 Strained, 75-99 Fraying, 100 **Breaking Point** (shutdown, panic,
  freezing, desperate heroism, aggression...; always telegraphed so the player understands why).
- **Hope** (0-100): "Do I believe tomorrow can be better?" Changes over days and weeks.
- **Trauma** (hidden): the overall psychological burden; makes wounds and fear escalation more likely.

**Fears** ✅: each has a Trigger, a Stress amount and a Behavior. 40 fears in four groups: environmental (heights, darkness, confined
spaces...), Infected (hordes, corpses, silence...), social (abandonment, crowds...), PTSD-type triggers (gunshots, sirens, hospitals...).
Severity per fear: Uneasy, Distressed, Fearful, Panicked, Traumatized. Companions, light and shelter calm them. *Full: Master Design.*

**Wounds** ✅ (data and Hope effects; symptoms being wired): long-term psychological injuries: Survivor's Guilt, Broken Trust, Unresolved
Grief, Self Loathing, Failed To Act... Each has an origin, what aggravates it, symptoms and a recovery path; they can heal, scar over, or
become traits. *Full: Master Design.*

**Afflictions** ✅ (effects not yet read by movement / combat): physical injuries and sicknesses and their remedies. They worsen if untreated,
cause symptoms (slower, weaker aim, pain, fatigue, coughing noises) and can be treated, eased or cured. Bad water, spoiled food and toxic
plants cause them. *Full: Design - Food & Survival Resources (causes).*

## The scripts (in `Scripts/Character`)

| Script | What it does |
|---|---|
| `CharacterStats.cs` | Stats, level-ups, Stress / Hope / Trauma, traits, fears, Moral Compass, Outlook, and text checks like `Resolve >= 6` or `trait:Quiet` for dialogue and action gates |
| `Traits/TraitDefinition.cs` | One trait (data asset): kind, stat modifiers, description |
| `Fears/FearDefinition.cs`, `FearSensor.cs`, `FearTriggerZone.cs` | Fear data; the sensor that notices triggers in the world and turns them into Stress; zones that set off place-based fears |
| `Wounds/WoundDefinition.cs`, `Wounds.cs` | Wound data and the per-survivor list |
| `Health/AfflictionDefinition.cs`, `RemedyDefinition.cs`, `Afflictions.cs` | Afflictions, remedies, and the runtime that ticks them |
| `ProgressionSettings.cs`, `StatCurve.cs` | XP, levels, and action gates |
| `Testing/FearTestPanel.cs` | On-screen test panel for fears, stress and afflictions |
