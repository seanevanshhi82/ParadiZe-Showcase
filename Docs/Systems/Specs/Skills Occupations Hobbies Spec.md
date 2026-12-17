# Skills, Occupations and Hobbies Spec

> **Built:** the skill catalog, hidden skills that are discovered by use, learning by doing (guns, melee, driving, camping, repairs, lock-picking, leading), gun and melee effects, perks at milestones for the skills the game uses (cars, camp, cooking, lock-picking, driving, leading), skills that make camp tasks, car repairs, lock-picking, fuel use and squad orders better, skills kept between scenes, and conditions for dialogue. Still to come: perks for the remaining skills, navigation, trade and medicine uses.

("Profession" renamed to "Occupation" everywhere.)

Status: FIRST PASS BUILT (untested in Play). Part A = the design. Part A2 = the answers to the open questions, Part A3 = two occupations, Part A4 = Entertainment & Hospitality + attributes + life experiences (all override Part B / C where they differ). Part B = the original plan. Part C = what was built.
Related: `CharacterStats` (13 stats, XP/level/points), traits (`TraitDefinition`, Talent category), `Vehicle/CrewMember.cs` (convoy occupation, unused level/experience).

---

## Part A: The design (as given)

### Rule

Be careful not to make the occupation system too broad and the hobby system too narrow.

- **Occupation** = how you made money. **Former Occupation = 1.**
- **Hobby** = how you spent free time. **Hobbies / Interests = 1-3.**

A character is built from:

**Generation + Age + Occupation + Hobbies + Traits + Talents**, and then gains skills through gameplay.

### Occupation list

**Food Service**
- Chef: Cooking, Food Preservation, Kitchen Management
- Line Cook: Cooking, Knife Skills, Food Safety
- Baker: Baking, Food Preparation
- Butcher: Meat Processing, Knife Skills, Food Preservation
- Waiter / Waitress: Customer Service, Persuasion, Memory
- Bartender: Social Skills, Conflict Resolution, Customer Service

**Transportation**
- Delivery Driver: Driving, Navigation, Vehicle Care
- Rideshare Driver: Driving, Social Skills
- Truck Driver: Heavy Vehicle Operation, Navigation, Inspection
- Bus Driver: Passenger Transport, Driving

**Retail & Service**
- Cashier: Customer Service, Inventory
- Retail Worker: Stocking, Customer Service
- Salesman: Persuasion, Negotiation
- Hair Stylist: Personal Care, Social Skills

**Trades**
- Handyman: Repair, Carpentry, Basic Plumbing
- Construction Worker: Construction, Salvage, Heavy Equipment
- Contractor: Construction, Planning, Leadership
- Landscaper: Plant Knowledge, Outdoor Equipment
- Mechanic: Vehicle Repair, Small Engines
- Welder: Metalworking, Fabrication
- Electrician: Electrical Systems, Generator Repair
- Plumber: Plumbing, Water Systems
- Painter: Painting, Surface Preparation
- Sewer / Tailor: Sewing, Clothing Repair
- Pool Maintenance: Water Chemistry, Pumps, Filtration

**Industrial**
- Factory Worker: Manufacturing, Equipment Operation
- Janitor: Cleaning, Building Maintenance
- Warehouse Worker: Inventory, Logistics

**Medical**
- Nurse: First Aid, Patient Care
- EMT: Trauma Care, Emergency Response
- Doctor: Diagnosis, Medicine, Surgery
- Pharmacist: Medicine, Chemistry

**Emergency Services**
- Firefighter: Emergency Response, Firefighting, Rescue
- Police Officer: Firearms, Investigation, Security
- Security Guard: Observation, Security
- Lifeguard: Swimming, Rescue, First Aid

**Education**
- Student: *Special rule:* learns skills faster. Starting skills depend on age.
- Teacher: Teaching, Leadership
- Professor: Research, Teaching
- Research Scientist: Research, Science
- Researcher: Research, Documentation

**Arts & Media**
- Artist: Drawing, Painting
- Graphic Designer: Design, Computers
- Writer: Writing, Research
- Musician: Performance, Music
- Photographer: Observation, Photography

**Agriculture**
- Farmer: Crop Cultivation, Livestock, Tractor Operation
- Rancher: Livestock, Animal Care

**Maritime**
- Commercial Fisherman: Offshore Fishing, Boat Operation, Sea Navigation
- Harbor Worker: Cargo Handling, Dock Operations
- Ferry Captain: Sea Navigation, Passenger Transport
- Tugboat Operator: Vessel Recovery, Harbor Operations
- Marine Mechanic: Marine Engines, Boat Repair

**Technology**
- Programmer: Programming, Computers
- IT Technician: Computers, Electronics
- Electronics Technician: Electronics, Repair

**Military**
- Soldier: Firearms, Land Navigation, Survival
- Veteran: *Special case:* can pull from multiple military skills.

**Unemployed & Special Cases**
- Homeless: Urban Survival, Scavenging, Resourcefulness
- Retired: *Special case:* uses former occupation plus age bonuses and knowledge bonuses.

### Hobbies / Interests

These grant **smaller starting bonuses than occupations.**

**Outdoor**
- Hunting: Firearms, Tracking
- Freshwater Fishing: Fishing
- Offshore Fishing: Offshore Fishing, Boat Handling
- Camping: Camping, Land Navigation
- Hiking: Endurance, Land Navigation
- Boating: Boat Operation
- Bird Watching: Observation
- Gardening: Gardening, Plant Knowledge

**Food**
- Cooking: Cooking
- Baking: Baking
- BBQ / Smoking: Food Preservation

**Technology**
- Gaming: Basic Technology, Reaction Skills
- Programming: Programming
- Electronics: Electronics
- Robotics: Technology, Electronics

**Creative**
- Drawing: Art
- Painting: Art
- Writing: Writing
- Photography: Observation
- Music: Music
- Crafts: Crafting
- Woodworking: Carpentry
- Sewing: Sewing

**Intellectual**
- Reading: Learning Bonus
- History: History Knowledge
- Science: Science Knowledge
- Astronomy: Observation, Navigation
- Trivia: General Knowledge

**Sports & Fitness**
- Running: Endurance
- Weightlifting: Strength
- Martial Arts: Unarmed Combat
- Boxing: Unarmed Combat
- Swimming: Swimming
- Team Sports: Teamwork

**Travel**
- Traveling: Navigation, Social Skills
- Road Trips: Driving, Navigation
- Sailing: Sea Navigation, Boat Operation

**Collection Hobbies**
- Comic Collecting: Pop Culture Knowledge, Trading
- Antique Collecting: Valuation, History
- Coin Collecting: Valuation

### Hidden skill philosophy

**Known Skills = Occupation Skills + Hobby Skills + Old World Skills.**
Everything else is **Hidden until first successful use.**

Example, Lucy:
- Known: Reading, Basic Technology, Cooking
- Hidden: Firearms, Fishing, Mechanics, Surgery, Sea Navigation

- First successful rifle shot: **NEW SKILL DISCOVERED: Rifles 1**
- First successful fish caught: **NEW SKILL DISCOVERED: Freshwater Fishing 1**
- First successful engine repair: **NEW SKILL DISCOVERED: Vehicle Repair 1**

Goal: an organic progression system where players feel like they're discovering who survivors become during the apocalypse, rather than reading a giant character sheet on Day 1.

---

## Part A2: Answers

1. **Merge near-duplicates: partially.** Merge what is mechanically identical, keep genuinely different knowledge apart.
   - Merge: Boat Handling + Boat Operation = **Small Craft Operation**. Drawing + Painting under the parent **Visual Arts** (later specializations Drawing, Painting, Digital Art).
   - Keep separate: **Land Navigation** (roads, maps, terrain, landmarks) vs **Sea Navigation** (channels, currents, buoys, charts, weather). Freshwater Fishing vs Offshore Fishing. Driving vs Boat Operation vs **Piloting**.
2. **Firearms structure: yes.** Combat > Firearms > Handguns, Rifles, Shotguns, Marksman Rifles, Heavy Weapons. Discovery is independent per sub-skill (a soldier can start Firearms 10 with Handguns / Rifles / Shotguns all hidden; first handgun use = "NEW SKILL DISCOVERED Handguns 1"). Parent Firearms gives recoil control, weapon familiarity, reload speed; the weapon-specific skill gives accuracy.
3. **Generations:** Old World Adult (20+ at the outbreak): Basic Technology, Driving, Modern Literacy almost universally. Transition Generation (young children at the collapse, e.g. 0-10): some technology, some driving awareness, mixed knowledge. Post-Collapse (born after): no driving, no computer or smartphone knowledge unless learned; advantages: adaptability, better survival learning.
4. **Endurance / Strength / Reactions are attributes, not skills.** Fitness hobbies raise stats: Weightlifting +Strength (+carry weight), Running +Endurance (+fatigue resistance), Gaming +learning speed, +reaction bonus, maybe +Basic Technology.
5. **Perks: big yes.** Milestones at **25 / 50 / 75 / 100** (Novice / Competent / Expert / Master). Examples: Driving 25: Smooth Driver or Fuel Efficient Driver. Mechanics 50: Field Repairs or Salvage Expert. Fishing 75: Master Angler or Commercial Fisherman.
6. **Ranks:** occupation skills **10-30** depending on career (a 20-year mechanic is way beyond a hobbyist): Mechanic Vehicle Repair 25 / Small Engines 20; Doctor Medicine 30 / Diagnosis 25; Commercial Fisherman Offshore Fishing 30 / Sea Navigation 20. Hobby skills **3-10**: Hunting Firearms 5 / Tracking 5; Camping 5 / Land Navigation 3; Programming 8.
7. **Known vs Rank** are separate: Mechanics Known = false, Rank = 0; first successful repair: Known = true, Rank = 1, now visible.

Occupation + Hobbies + Old World Knowledge + Hidden Skills + Discovery + Perks + Use-Based Progression gives real differences between a 35-year-old mechanic who likes camping, a 19-year-old student who likes gaming, a 62-year-old retired fisherman and a 14-year-old post-collapse scavenger, without hundreds of hardcoded traits.

---

## Part A3: Update - two occupations

Not everyone is defined by one job: people have a primary job, a secondary job or side hustle, a career plus a part-time job. **Former Occupation is replaced.**

Character history: **Age, Generation, Primary Occupation, Secondary Occupation (optional), 1-3 Hobbies, Traits, Talents, Known Skills, Hidden Skills, Skill XP.**

- **0-2 occupations**, never forced to two (a 45-year-old electrician can just be Electrician).
- **Weights:** primary occupation 100% of its skill value, secondary 50%.
- **Retired is a modifier, not a job:** Occupation = Teacher, Retired = true, so their life experience is kept.
- Examples: **Sab** = Delivery Driver (Driving +25, Navigation +15, Vehicle Care +5) + Bartender (Social +10, Conflict Resolution +5, Persuasion +5). **Lucy** (19) = Bartender + Stripper (Performance, Confidence, Fitness, Social Awareness): a people-focused build. **Fran** = Bartender + Dog Groomer (Animal Handling, Patience, Observation). **Bex** = Waitress + Bartender (Customer Service, Memory, Multitasking, Conflict Resolution, Persuasion): a strong social / support survivor.
- **New occupation: Dog Groomer** = Animal Handling, Observation, First Aid (minor), Patience; later helps with dogs, livestock, animal care.
- **Occupation categories:** Food Service (Chef, Line Cook, Baker, Butcher, Waiter, Waitress, Bartender, Barista); Transportation (Delivery, Rideshare, Truck, Bus, Taxi Driver); Trades (Handyman, Mechanic, Welder, Contractor, Electrician, Plumber, Painter, Landscaper, Pool Maintenance, Tailor); Animal Related (Dog Groomer, Veterinary Assistant, Farmer, Rancher); Medical (Nurse, Doctor, EMT, Pharmacist); Emergency Services (Firefighter, Police Officer, Security Guard, Lifeguard); Education (Student, Teacher, Professor); Research (Research Scientist, Researcher); Technology (Programmer, IT Technician, Electronics Technician, Graphic Designer); Business (Salesman, Retail Worker, Cashier, Manager); Creative (Artist, Writer, Photographer, Musician); Industry (Factory Worker, Warehouse Worker, Janitor); Maritime (Commercial Fisherman, Harbor Worker, Ferry Captain, Marine Mechanic, Tugboat Operator).

Built (2026-11-07, second pass): Character Skills has Primary Occupation (old Occupation field carries over), Secondary Occupation (+ years, 50%, stacks on top of the primary, max 15 from the second job), Retired tick (job x1.2 + age bonus, + General / History Knowledge). Old "Retired" + Former Occupation data converts automatically. New occupations: Barista, Taxi Driver, Dog Groomer, Veterinary Assistant, Manager, Stripper (+1 Agility for fitness), Waiter and Waitress (old "Waiter / Waitress" still works), Tailor (old "Sewer / Tailor" still works). New skills: Confidence, Patience, Social Awareness, Multitasking, Animal Handling. Bartender and Delivery Driver ranks set to the given numbers. Kept although not in the new list: Construction Worker (Trades), Hair Stylist (Business), Soldier / Veteran (Military), Homeless (Special Cases). Guesses: Fitness = +1 Agility (stat, not a skill); Stripper is under Creative; the ranks for the new jobs.

---

## Part A4: Update - categories, attributes, life experiences

- **Entertainment & Hospitality** (new category, not Creative): Bartender, Stripper, DJ, Performer, Actor, Musician. Outputs: Performance, Confidence, Social Awareness, Persuasion, Conflict Resolution. A stripper is mechanically closer to a bartender than to a painter; Lucy (Bartender + Stripper) = Customer Service, Persuasion, Confidence, Performance, Social Awareness, Conflict Resolution.
- **Creative** keeps Artist, Writer, Graphic Designer, Photographer (outputs: art, design, writing, knowledge).
- **Attributes, never skills:** Strength, Agility, Endurance, Perception, Intelligence, Charisma (in the game: Strength, Agility, Endurance, Awareness, Book Smarts, Influence). Hobbies / jobs can raise them: Weightlifting +1 Strength; Running +1 Endurance; Martial Arts +1 Agility + Unarmed Combat 5; Swimming +1 Endurance + Swimming 5; Stripper +1 Agility, Performance 10, Confidence 10.
- **Life Experiences** (third category, neither job nor hobby): Military Service (Firearms, Discipline, Land Navigation); Foster Care (Resilience, Adaptability); Parenthood (Caregiving, Patience); Volunteer Work (First Aid, Social Skills); Eagle Scout (Camping, Navigation, Fire Building); Grew Up On A Farm (Animal Care, Agriculture, Tractor Operation); Sailor Family (Boat Operation, Sea Navigation). Unique stories without more traits.
- **Rename Profession to Occupation everywhere** (Primary Occupation, Secondary Occupation, later Retired Occupation).
- **Character examples:** Sab (35, Old World Adult): Delivery Driver + Bartender, hobbies Camping, Traveling. Lucy (19): Bartender + Stripper, Gaming, Reading. Fran (25): Bartender + Dog Groomer, Cooking, Reading. Bex (27): Waitress + Bartender, Writing, Traveling.

Built (2026-11-07, third pass): Code renamed (OccupationDef, Occupation(), primaryOccupation, yearsInPrimary, formerOccupation; saved data carries over). Bartender, Stripper, Musician + new DJ, Performer, Actor under Entertainment & Hospitality; Graphic Designer moved to Creative. Martial Arts +1 Agility, Swimming +1 Endurance. Reading hobby now gives a Reading skill (plus +10% learning). Life Experiences: 0-3 per survivor, the 7 above, ranks 5-15 stacked on top (Agriculture = Crop Cultivation, Boat Operation = Small Craft Operation, Navigation = Land Navigation). New skills: Discipline, Resilience, Adaptability (group Personal, stat Resolve / Street Smarts), Caregiving, Fire Building, Reading. Skills Setup fills Sab, Lucy, Fran and Bex on prefabs named after them (only when empty). Guesses: years in each job, life experience ranks, DJ / Performer / Actor skills. Not changed: the convoy's CrewMember "profession" (the convoy role from the vehicle spec).

---

## Part B: Build plan (proposal)

### B1. Data

- **SkillDefinition** (ScriptableObject, one per skill, `Assets/-Data/Skills`): name, group, governing stat (speeds learning a little), optional parent skill (Rifles under Firearms), max level 10, XP curve.
- **OccupationDefinition** and **HobbyDefinition** (ScriptableObjects, `Assets/-Data/Occupations`, `Assets/-Data/Hobbies`): name, category, list of (skill, starting level), special rule flags (Student learns faster, Veteran picks from the military pool, Retired = former occupation + age bonus).
- **CharacterSkills** component (next to CharacterStats on every survivor): occupation (1), hobbies (1-3), generation, age, and a list of entries {skill, level, xp, known}. Events: OnSkillDiscovered, OnSkillLevelUp. `Check("skill:Firearms >= 3")` added to CharacterStats.Check so dialogue and action gates can use skills.
- Asset builder (one-time tool with the Run pop-up, then removes itself) builds every skill/occupation/hobby asset from this doc, and Full Setup adds CharacterSkills to every survivor prefab.

### B2. Starting levels (guess, tune later)

- Occupation skill: level 3 (a working occupational). Hobby skill: level 1 (hobbies are smaller). Occupation + hobby on the same skill stack (Chef who cooks for fun: Cooking 4).
- Age: years in the job adds +1 at 40+, +2 at 60+ (cap 6 at start). Student: occupation skills come from age (school subjects), learn rate x1.25. Retired: former occupation skills +1, and Knowledge skills +1.
- "Old World Skills" = everyday skills most adults had (Driving for anyone 16+ in their generation, Basic Technology for younger generations, Cooking basics). Generation decides which (see open question 3).
- Stats are not changed by hobbies. Hobby lines that name a stat (Hiking: Endurance, Weightlifting: Strength) give a small starting stat nudge instead (+1 to that stat, max 7). See open question 4.

### B3. Learn by use

- Each skill earns XP from its own successful actions only. Examples: Firearms from shots that hit, Melee from hits landed, Driving from distance driven, Vehicle Repair from repairs finished, First Aid from bandages applied, Fishing from fish caught, Cooking from meals cooked.
- XP per level grows (each level needs more), so going 1 to 3 is quick and 8 to 10 is slow. Governing stat on the StatCurve gives -25% .. +30% learn speed. Reading hobby = +10% to all skill XP. Student = x1.25.
- **Hidden skills:** the first successful use discovers the skill at level 1 with a "NEW SKILL DISCOVERED" popup (same HitFeel popup the kill XP uses). Failed attempts teach nothing while it is hidden.
- Kill XP, levels and stat points stay as they are now (nothing removed).

### B4. Fit with existing code

- **CrewMember** (convoy): its occupation enum (Driver, Mechanic, Medic, Engineer, Salvager, Security, Leader) becomes a *convoy role*, and its level reads the best matching skill (Mechanic role = Vehicle Repair / Small Engines). Its own level/experience fields stay but get filled from skills. Nothing removed.
- **Action gates**: Drive / Repair / Craft gates can add `| skill:Driving >= 1` style checks, so a hidden skill discovered in play opens the gate.
- **Talent traits**: stay as traits; a Talent can give a learn-speed bonus on its matching skill.

### B5. First test slice (optional, before the full build)

4 skills learnable in the Standard Test Scene: Firearms (Rifles/Handguns sub-skills), Melee, Driving, First Aid. Two test survivors: one Police Officer (Firearms known), one Writer (Firearms hidden, discovers it on the first hit).

### Open questions (ANSWERED in Part A2)

1. Skill names: his lists use near-duplicates (Boat Operation / Boat Handling, Navigation / Land Navigation / Sea Navigation, Drawing / Painting / Art, History / History Knowledge, Repair / Vehicle Repair). Merge them, or keep each separate?
2. Lucy's example has Firearms hidden but discovers "Rifles". Is Firearms the group with Rifles / Handguns / Shotguns as the skills, and does each sub-skill hide separately?
3. Generation: which generations (Boomer, Gen X, Millennial, Gen Z, Gen Alpha?) and what each gives as Old World Skills.
4. Hobbies that name a stat (Endurance, Strength, Reaction Skills): stat bonus, or a skill with that name?
5. Skill tree / perks: still want perk picks at skill levels (for example 3, 6, 9), or is discovery + levels the whole system?
6. Starting levels: occupation 3, hobby 1 OK?

---

## Part C: What was built (2026-11-07, first pass)

Code (Assets/-Scripts/Shared/Skills): `SkillCatalog.cs` (all data, editable asset `Assets/-Data/Resources/SkillCatalog.asset`), `CharacterSkills.cs` (on every survivor), `SkillsPanel.cs` (player: K / Start + X). Editor: `ZtopiaSkillsSetup.cs` (Honestly > Setup > Skills Setup, Honestly > Test > Skills Self Test, both in Full Setup).
- Skills rank 0-100, Known flag separate. Hidden until the first successful use -> Known, Rank 1, popup "NEW SKILL DISCOVERED". A child use discovers / trains its parent too (half XP).
- XP per rank: 10 x (1 + rank/20)^2. Learn speed: governing stat (x0.75 .. x1.3), Student x1.25, Post-Collapse x1.1 (x1.3 more on Outdoors skills), Reading +10%, Gaming +5%, learn perks.
- Occupation ranks scale with Years In Occupation: x0.4 + 0.06 per year (max x1.2), kept 10-30. Hobby ranks 3-10, stacked on top of the job. Fitness hobbies: +1 stat (max 10).
- Generation Auto from age and the catalog's Years Since Outbreak: 20+ at the outbreak = Old World Adult (Basic Technology 15, Driving 15, Modern Literacy 20), 0-19 = Transition (Basic Technology 5, Driving 2, Modern Literacy 8, General Knowledge 3), born after = Post-Collapse (none).
- Student: school skills by age, learns faster. Veteran: Firearms + Survival + 2 random from the military pool. Retired: Former Occupation x1.2 + age bonus, General / History Knowledge.
- Learn by use now: gun hits on hostiles (Handguns / Rifles / Shotguns / Marksman Rifles / Heavy Weapons / Archery by gun type, pellets share one shot's XP), melee hits (Bladed / Blunt / Polearms under Melee, Unarmed Combat), driving distance (Driving), remedies that treated something (First Aid).
- Effects (rank 0 = old behaviour, skills only help): Firearms recoil x1 -> x0.6 and fallback reload timer x1 -> x0.65; gun skill spread x1 -> x0.6; melee damage x1 -> x1.4.
- Perks: the 3 original examples + Firearms 25/50, Handguns, Rifles, Shotguns, Melee, Unarmed Combat, First Aid at 25. Effects recoil / reload / spread / meleeDamage / learn work; the rest are flags (HasPerk) for systems not built yet (fuel, repairs, fishing).
- Conditions: `skill:Handguns >= 10`, `skill:Firearms` (known), `perk:Steady Hands` in CharacterStats.Check (dialogue, action gates).
- CrewMember (convoy): level = 1 + best matching skill rank / 10, experience = that rank (never lowered).

Guesses to check: SMG trains Handguns; Archery skill for bows; Melee sub-skills Bladed / Blunt / Polearms; Painter's skill named House Painting; Navigation -> Land Navigation; Basic Plumbing -> Plumbing; the Old World ranks; 11-19-year-olds at the outbreak count as Transition; Fishing 75 perks on Freshwater Fishing; reload skill only shortens the fallback timer (the reload animation speed is unchanged).

Not built yet: perks for most skills, repair / cooking / fishing / navigation uses (those systems don't exist yet), saving skills across scene travel (PersistentSquad), filling occupation / hobbies / age on the 77 survivor prefabs, Gaming reaction bonus beyond +1 Reflexes.

---

## Part A5: Life Experiences, full list

Life Experiences are the 4th layer of a character. They are things you have done, groups you belonged to, training, activities. Small knowledge, "more than the average person". They give small skill bonuses, can reveal hidden skills, and open some dialogue and rare event options. Character = Generation + Age + Occupation(s) + Hobbies + 0-3 Life Experiences + Traits + Talents.

Built list (catalog data version 4; ranks +1..+5, stacked on job / hobby ranks, clamped 1-10; "reveals" = that hidden skill becomes Known at rank 1):
- **Background:** Military Service, Foster Care, Parenthood, Volunteer Work, Eagle Scout, Grew Up On A Farm, Sailor Family (scaled down to the small range).
- **Outdoor:** Former Boy Scout, Former Girl Scout, Family Camping Trips, Grew Up Hunting, Grew Up Fishing, Raised Dogs Growing Up, Played Paintball (reveals Rifles).
- **School Activities:** Boxing Team (+Agility), Wrestling Team (+Strength), Football Team (+Endurance), Baseball (+Dexterity), Track & Field (+Endurance, +Agility), Swim Team, Played Volleyball (+Reflexes), Played Basketball (+Agility).
- **Lessons:** Took Dance Lessons, Ballet, Karate Lessons (all +Agility), Took Guitar Lessons.
- **Knowledge:** Watched Survival Shows (reveals Survival), Watches Cooking Shows, Watches Documentaries, True Crime Fan, Weather Enthusiast, Random Facts, Watches Horror Movies (+Composure), Watches Crime Dramas.
- **Technical:** Built PCs, Amateur Radio Operator, Model Builder, Computer Savvy (Basic Technology 5, Computers 5, Programming 2, Electronics 2, Design 2).
- **Artistic:** Community Theater, Art Classes, Creative Writing.
- **Practical:** Gardening, Sewing, Home Remedies, Good Sense Of Direction, Knot Tying, Firestarting.

Conditions for dialogue / events: `life:Former Boy Scout`, `hobby:Camping`, `occupation:Bartender` in CharacterStats.Check.

Cast:
- **Sab** (male): Former Boy Scout, Played Basketball, Boxing Team (boxed in high school), Played Paintball, Watches Documentaries, Computer Savvy (many computer skills at a basic level).
- **Lucy:** Played Volleyball, Always Around People (new, the opposite of a loner: Social Skills 3, Social Awareness 3, Teamwork 2), Hung Around Older People (new: General Knowledge 3, History Knowledge 2, Patience 2), Watches Cooking Shows, Watches Crime Dramas. "Opposite of a loner" could also become a personality trait later.
- **Fran:** Raised Dogs Growing Up, Watches Cooking Shows, Watches Horror Movies, Creative Writing; Hiking added as her 3rd hobby.
- **Bex:** Watches Crime Dramas, Creative Writing; Camping added as her 3rd hobby.
- **Ed Hill** (Hills Farm farmer): Grew Up On A Farm, Raised Dogs Growing Up (always had a dog, around animals), Grew Up Hunting, Learned Trapping (new: Trapping 5, Tracking 2, Animal Processing 2), Never Used Computers (new). Job Farmer 40 years (from the Farm event lore), age 65 guess.
- **Kay Hill:** Grew Up On A Farm, Raised Dogs Growing Up, Gardening, Cooks From Scratch (new: Cooking 5, Food Knowledge 3, Food Preservation 2), Horseback Riding (new skill + life experience: Horseback Riding 5, Animal Handling 2), Never Used Computers. Age 63 guess, no job yet.
- **Negative life experiences:** a negative rank takes skill away. Never Used Computers = Basic Technology -10, Computers / Programming removed, so an Old World Adult keeps only Basic Technology 5 (phones, TV). A skill that drops to 0 is hidden again and can still be discovered by use.
- **Don** (new character, no model / prefab yet): Grew Up In The Country (new: Land Navigation 2, Animal Care 2, Firestarting 2, Driving 2), Grew Up Hunting (now also reveals Rifles). Age 45 and no occupation are placeholders for now.

Guesses to check:
- Cap raised from 3 to 6 life experiences, because Sab has 6. Say if 3 should stay the normal limit for random survivors.
- Skills given to: Played Basketball (Teamwork 3, Throwing 2, +Agility), Played Paintball (Firearms 2, Teamwork 2, Observation 2, reveals Rifles), Horror Movies (Survival Lore 3, Observation 2, +Composure), Crime Dramas (Observation 2, Investigation 3), Creative Writing (Writing 5, Persuasion 2), Computer Savvy (above).
- Hiking and Camping put as hobbies (they were on the hobby list), not life experiences.
- Fitness-type items give Agility; hand-eye items give Dexterity.
- Merges: Fire Building -> Firestarting, Knot Tying -> Knots, Fishing -> Freshwater Fishing (old names still work).
