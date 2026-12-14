# Core Concepts: Quick Reference

> One page with the short definition of every system the design docs lean on, so no one has to read the whole project to follow a single
> doc. Each entry names the doc that holds the full version. Inside other docs, short copies of these appear in boxes marked
> **Duplicate Reference from (Original document)**, placed right where the concept matters. (Sean + Claude, 2026-12-13.)

---

## The survivor

**Stats** (1-10, most people 4-6): Strength, Reflexes, Agility, Endurance, Dexterity, Awareness, Book Smarts, Street Smarts, Resolve
("can I keep going?"), Composure ("can I stay in control?"), Influence ("will others follow me?"), Immunity, Luck.
*Full: Master Design - Character, History & Society.*

**Temperament** (the "Moral Compass"): four sliding scales for how a survivor naturally makes decisions: **Bold-Cautious,
Selfless-Selfish, Merciful-Ruthless, Trusting-Suspicious**. Choices push them over time (lying and framing push toward Suspicious). They shape
dialogue, decisions, relationships and breaking points. *Full: Master Design.*

**Outlook**: how a survivor interprets events. **Expectation** (Optimistic, Realistic, Pessimistic, Fatalistic) plus **Worldview** (Idealist,
Realist, Cynic), so a "Pessimistic Idealist" is possible. Affects Stress recovery, Hope, and reactions to tragedy and success.
*Full: Master Design.*

**Traits**: who the person is (Background, Personality, Habit, Talent, Mental, Condition). A strength never comes with an unrelated weakness.
Examples used in these docs: **Chatty** (talks more, can attract attention), **Clumsy** (drops things, makes noise), **Oblivious** (can't
read the room), **Perceptive** (reads moods), **Picky Eater** (refuses disliked food until near starvation).
*Full: Trait Master List - Sorted, Survivor-Traits.*

**Meters**
- **Stress** (0-100, changes constantly): 0-24 Steady, 25-49 Tense, 50-74 Strained, 75-99 Fraying, 100 Breaking Point (shutdown, panic,
  freezing, desperate heroism, aggression...; always telegraphed).
- **Hope** (0-100): "Do I believe tomorrow can be better?" Changes over days and weeks.
- **Trauma** (hidden): the overall psychological burden; makes wounds and fear escalation more likely.
*Full: Master Design.*

**Fears**: each has a Trigger, a Stress amount and a Behavior (40 fears: environmental, Infected, social, PTSD-type triggers). Severity per
fear: Uneasy, Distressed, Fearful, Panicked, Traumatized. Companions, light and shelter calm them. *Full: Master Design; built in code.*

**Wounds**: long-term psychological injuries (Survivor's Guilt, Broken Trust, Self Loathing, Failed To Act...). Each has an origin, what
aggravates it, symptoms and a recovery path; they can heal, scar over, or become traits. *Full: Master Design.*

**Anchors**: why a person keeps going (a person, place, object, duty or routine). Anchors lower Stress and raise Hope; losing one hurts.
*Full: Master Design.*

**Afflictions**: physical injuries and sicknesses (and their remedies) that come and go: they worsen if untreated, cause symptoms (slower,
weaker aim, pain, fatigue, coughing noises), and can be treated, eased or cured. Bad water, spoiled food and toxic plants cause them.
*Built in code (ported 2026-12-13).*

## The world

**Noise**: every sound is an event the Infected (and people) can hear: voices, footsteps, impacts, gunshots, explosions. Louder and longer
means more chances to be heard. Traps, bows and whispers are quiet; guns are not. *Built in code.*

**Love/Hate (Pixel Crushers plugin)**: tracks how every person and faction feels about each other (affinity -100 to +100), what people
witness, what they remember (memories fade), and the rumors they pass on (confidence drops each retelling). Our own systems build on it.
*Full: Design - Emergent Factions & Grudges, section 7.*

**Emergent factions**: factions aren't spawned, they grow. Every group starts as frightened strangers; what happens to them decides what they
become. *Full: Design - Emergent Factions & Grudges.*

**Faction sites**: map areas with pros and cons (defenses, water, food, parts) that gently nudge a group toward an intended faction (the
auto shop and tow yard become the Gearheads; Alljoy Boat Landing becomes the May River Runners). Bad luck and encounters can knock a group off
its path. *Full: Design - Emergent Factions & Grudges.*

**Grudges**: death is permanent, but grudges aren't. Kill someone, and their relatives, friends or whole group may come for you. Temperament
decides how they respond. Our own design, not a copy of the Nemesis system. *Full: Design - Emergent Factions & Grudges.*

**Fading memory**: people remember the point, not the details. Blame can land on the wrong person, and doubt can grow over years.
*Full: Design - Emergent Factions & Grudges; Story - Day 2 Farm Event.*

**The Day 2 Farm Event**: the main character's origin. A choice at Kay Hill's Farm on Day 2 (help, wait, or steal and possibly frame a
neighbour) ripples for up to 25 years. *Full: Story - Day 2 Farm Event.*
