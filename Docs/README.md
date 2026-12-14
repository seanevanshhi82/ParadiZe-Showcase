# Design Documents: Status

**New here?** Start with [Core Concepts](Core%20Concepts%20-%20Quick%20Reference.md), then the two reference sheets: [Characters](Characters%20-%20Quick%20Reference.md) (stats, Moral Compass, traits, fears, Stress) and [Factions & Relationships](Factions%20%26%20Relationships%20-%20Quick%20Reference.md) (Love/Hate, squads, emergent factions, grudges). Prefer pictures? See the [Flow Charts](Flow%20Charts.md): the Day 2 Farm Event from start to finish, how a survivor is put together, and how a rumor spreads. Inside the docs, boxes marked **Duplicate Reference from (...)** repeat a short definition where it matters.

The game started as an earlier prototype and moved to its current Unity project with a new character and animal controller. Systems from the prototype are being carried over one at a time, so some documents say **"built"** about work that lives in the prototype and is still being ported.

| Status | Meaning |
|---|---|
| ✅ **In the game** | Running in the current project; code is in [Scripts/](../Scripts/) |
| 🔨 **In progress** | Partly in the current project |
| 🔁 **Porting** | Built and tested in the prototype; being carried over |
| 📋 **Designed** | Fully designed; not built yet |
| 🔭 **Future** | Planned for later in development |
| 📖 **Lore** | Story and setting reference |

## Design

| Document | Status | Notes |
|---|---|---|
| [Master Design: Character, History & Society](Design/Master%20Design%20-%20Character,%20History%20&%20Society.md) | 🔨 In progress | History events and the Moral Compass meters run in the current project ([Scripts/History](../Scripts/History/)). Relationships and society systems are being ported. |
| [Faction Base Camp](Design/Faction-Base-Camp-Design.md) | 🔨 In progress | Faction home bases are in ([Scripts/Factions](../Scripts/Factions/)). Settlement rules are being ported. |
| [Emergent Factions & Grudges](Design/Design%20-%20Emergent%20Factions%20%26%20Grudges.md) | 📋 Designed | Factions grow from frightened strangers instead of spawning ready-made; grudges pass to relatives and friends after permanent deaths. |
| [Food & Survival Resources](Design/Design%20-%20Food%20%26%20Survival%20Resources.md) | 📋 Designed | Lowcountry water, the pool farm, crops, livestock, fishing and fish weirs, trapping, hunting, wild plants, and the infrastructure that improves them. |
| [Character Moments](Design/Design%20-%20Character%20Moments.md) | 📋 Designed | Small funny or human moments that come from traits (the "shhh", the dropped cup, the candy bar), plus a few hand-placed ones. |
| [Living Wilderness](Design/Living%20Wilderness.md) | 🔨 In progress | Animal behaviour is in ([Scripts/Animals](../Scripts/Animals/)). Wildlife ambience is planned. |

## Systems

| Document | Status | Notes |
|---|---|---|
| [Survivor Traits](Systems/Traits/Survivor-Traits.md) | 📋 Designed | 190 traits. Infected traits are already in the game ([InfectedEnums.cs](../Scripts/Infected/InfectedEnums.cs)). |
| [Trait Master List: Sorted](Systems/Traits/Trait%20Master%20List%20-%20Sorted.md) | 📋 Designed | The same traits, sorted by category |
| [Trait Categories: Judgment Calls](Systems/Traits/Trait%20Categories%20-%20Judgment%20Calls.md) | 📋 Designed | How each trait was categorized |
| [Stat Effects](Systems/Stats/Stat%20Effects.md) | 🔁 Porting | |
| [Formulas and Percentages](Systems/Stats/Formulas%20and%20Percentages.md) | 🔁 Porting | |
| [Life History](Systems/Specs/Life%20History%20System%20Spec.md) | 🔁 Porting | |
| [Skills, Occupations & Hobbies](Systems/Specs/Skills%20Occupations%20Hobbies%20Spec.md) | 🔁 Porting | |
| [Travel System](Systems/Specs/Full_Travel_System_Production_Spec.txt) | 🔭 Future | Map transfers, interiors, routes, ferries, fast travel |
| [Vehicle Convoy](Systems/Specs/Vehicle%20Convoy%20System%20Full%20Production%20Specs.txt) | 🔭 Future | |
| [Vehicle Expansion: Boats, RVs, Tractors, Aircraft](Systems/Specs/Vehicle_Expansion_Boats_RVs_Tractors_Aircraft.txt) | 🔭 Future | |

## Story

| Document | Status | Notes |
|---|---|---|
| [Day 2 Farm Event](Story/Story%20-%20Day%202%20Farm%20Event.md) | 🔨 In progress | The event is restored and set up in the Hills Farm scene ([FarmEventSetup.cs](../Scripts/History/Editor/FarmEventSetup.cs)). Its long-term "framed neighbour" paths are designed, not scripted. |
| [Outbreak Lore](Story/Story%20-%20Outbreak%20Lore.md) | 📖 Lore | |
| [Lowcountry Settlements](Story/Story%20-%20Lowcountry%20Settlements.md) | 📖 Lore | |
| [Hilton Head Settlement](Story/Story%20-%20Hilton%20Head%20Settlement.md) | 📖 Lore | |
| [Mug's Camp](Story/Story%20-%20Mug's%20Camp.md) | 📖 Lore | |

_Documents marked "rebuilt after the PC crash" were reconstructed from code comments and design notes in October 2026 after the originals were lost._
