# Ztopia: Life History System (Skills, Occupations, Hobbies, Life & Missing Experiences)

One clear spec, written 2026-11-07 from Sean's messages that day. It replaces reading the long build log in `Skills Occupations Hobbies Spec.md` (that file stays as the history of how we got here).

Status: **BUILT** = in the code. **PASS 5** = written 2026-11-07 evening, copied to the project, waiting for a compile + self test. **LATER** = waits for another system.

---

## 1. The idea

We are not building a character creator. We are building a **life simulator history system**.

A survivor should feel like **35 years of life**, not "occupation + trait". The background is about **life exposure**, not career bonuses.

- Backgrounds give a **slight head start** only.
- Most skills are easy to *start*, hard to get *capable*, and take far longer to get *expert* or *master*.
- The biggest way to learn is to **try it and actually do it**. Watching someone do it also teaches a little.
- So power creep is not a worry: everybody can learn anything by doing it.

### Final rule set

| Piece | Means |
|---|---|
| Life Experiences | Small head start |
| Missing Experiences | Small delay |
| Skills | Learned through use |
| First success | Reveals the skill |
| Repeated success | Gains levels |
| Expertise | Comes from doing the skill again and again, never from the background |

---

## 2. Layers of a character

| Layer | What it is |
|---|---|
| Age | Years old now |
| Generation | Old World Adult (16+ at the outbreak), Grew Up Fast (5-15), Born To The Fall (born after, or too young to remember). See 2b. |
| Primary Occupation | How they made money. Major skills (100%). |
| Secondary Occupation | Side job / part time (50%). Optional. |
| Retired | A tick on the job (Teacher + Retired), not a job of its own |
| Hobbies (1-3) | Current interests. Smaller skills or +1 attribute. |
| Life Experiences (0-3 usual, max 6) | Small knowledge packages: things they did, groups they were in, training, things they watched |
| Missing Experiences | Things they never got around to learning |
| Traits | Personality |
| Talents | Natural aptitude |
| Skills | Learned ability, rank 0-100 |
| Discovered Skills | Skills found through first use in the game |

**Attributes are not skills.** Strength, Agility, Endurance, Perception (Awareness), Intelligence (Book Smarts), Charisma (Influence), Reflexes, Dexterity are stats (1-10). Jobs, hobbies and some life experiences can give +1 (never above 10).

---

## 2b. Generations (each gives one background trait, PASS 5)

No generation is "best". Old World Adults = **knowledge**, Grew Up Fast = **adaptability**, Born To The Fall = **resilience**, Retired = **expertise**.

| | Old World Adult | Grew Up Fast | Born To The Fall |
|---|---|---|---|
| Who | 16+ at the outbreak. Grew up with schools, police, stores, hospitals, internet, government, stable food. | 5-15 at the outbreak. Remembers both worlds. | Born after the collapse (or too young to remember). Never knew normal society. |
| Benefits | Basic Technology, Driving, Modern Literacy (Old World skills), more starting skills, bigger life-history pool | +10% learning, +10% stress recovery, Adaptability 5, slightly less panic (fear resist 5%) | +15% learning, +15% stress recovery, Adaptability 15, violence fears (gunshots, hordes, corpses, dead faces, screams) 15% weaker |
| Drawbacks | **Comfortable Assumptions**: stress a bit faster in collapse events (settlement falls, mass casualties). **Established Thinking**: -10% learning on completely new skills (not slower overall, just set in their ways). **Nostalgia**: reminders of the old world can lower morale. | **Lost Childhood**: smaller starting skill pool, less Old World knowledge. **Self-Reliant**: solves things alone, slightly slower trust gain. | **No Old World Knowledge**: no Driving, computers, smartphones, consumer tech, infrastructure knowledge unless taught. **Uneducated gaps**: geography, history, technology, science. **Culture shock** around old-world systems. |
| Security Baseline (hidden) | High: expects safety and rules | Medium | Low: danger feels normal. Not better, just different. |
| Hidden flavour | Gives historical info, practical advice, stories. "I remember when..." | Adapts to changing situations. "I was a kid when everything fell apart." | Accepts harsh reality, questions old assumptions, challenges traditions. "What do you mean food used to just show up in stores?" |

Life experiences override the default: Ed Hill is an Old World Adult, but Never Used Computers means no technology. That makes him feel real.

New life experience for kids born after: **Scavenged Since Childhood** (Scavenging 5, Urban Survival 3, Resourcefulness 3).

**Retired is separate from generation** (a modifier): job skills much higher, many life experiences, mentor bonus; but -15% learning, and lower flexibility (a retired farmer: Agriculture 75, Technology 0). Physical decline (lower Endurance / Strength / Agility) is possible but not automatic; set it per character.

Built as: the generation trait gives its skills and hidden modifiers like a life experience. `CollapseStress`, `Nostalgia` and `TrustGain` are stored for the event and relationship systems to read later. Condition: `generation:Born To The Fall`.

## 3. Occupations (BUILT)

- 0-2 occupations. Primary = 100% of its skills, secondary = 50% (stacks on top).
- Ranks scale with years in the job: 1 year about x0.5, 10 years x1, 20+ years x1.2. Primary ranks stay 10-30.
- **Retired = expertise, not more skills (PASS 5).** A retired person has done the same job for 30-40 years, so their JOB skills are near mastery. They do not know medicine, fishing, driving or cooking better than anyone else; a retired electrician knows Electrical Systems better than everyone. Formula: each job skill = listed rank x years / 16 (never below the old x1.2 + age bonus), up to 85. Retired mechanic, 42 years: Vehicle Repair 25 x 42 / 16 = about 65. Retired farmer, 45 years: Crop Cultivation about 70. A working mechanic with 6 years: about 25.
- Masters should be rare. Likely masters: retired teacher, farmer, mechanic, doctor, commercial fisherman, carpenter.
- The old Retired extra (General Knowledge 10+, History Knowledge 5+) is kept for now; say if it should go, since it is "more skills".
- **Teaching Ability (hidden, PASS 5).** Retirees and teachers can pass knowledge on. A mentor within about 12 m with rank 40+ (Skilled, "can teach others") in a skill makes others learn that skill faster: retired = +25% on their job skills, Teacher occupation = +25% on any skill they are Skilled in. So older survivors are not just workers, they are **knowledge preservation**: a 70-year-old retired electrician may learn new things slowly, but may be the only person alive who can teach five younger survivors to keep a power grid running.
- **Family Trade (Sean 2026-11-07, pass 6).** Generations of family knowledge in one trade. It is a life experience ("Family Of Farmers", "Family Of Ranchers", "Family Of Fishermen", "Family Of Mechanics", "Family Of Doctors", "Family Of Butchers", "Family Of Bakers"). It gives small childhood ranks (1-8 like any life experience), but the big part shows up in the matching job: inherited years (Farmer 30, Mechanic 25, Doctor 20...) are added to their own years in that job, using the same mastery formula as retired (listed x years / 16, max 85). Inherited years never exceed their own years, so a teen does not start as a master. Ed Hill: Farmer 34 years + Family Of Farmers = Crop Cultivation 85+ (Master) at 52, still working. A 28-year-old with 10 years: about 35 instead of 25. Family-trade people can also teach their job skills (+25%, like retirees). Other characters can get one by adding the life experience.
- Student learns faster. Veteran pulls Firearms + Survival + 2 random military skills.
- About 70 occupations in categories (Food Service, Transportation, Military, Entertainment & Hospitality, Technology, Creative, Animal Related, Special Cases...). Full list is in the Skill Catalog asset.

## 4. Hobbies (BUILT)

- 1-3 hobbies. Skill ranks 3-10, stacked on top of the job, or +1 attribute for fitness hobbies.
- Reading +10% learn speed on everything. Gaming: Basic Technology 3, Problem Solving 2, +1 Reflexes (PASS 5 numbers).
- New in PASS 5: **Creative Writing** (Writing 5, Storytelling 2).

---

## 5. Life Experiences

Small knowledge packages. Usually 0-3 per survivor (the cap is 6 because Sab has 6). Ranks +1 to +8 (Sean: life experiences usually grant 1-8). They stack on top of jobs and hobbies.

They can also open **dialogue and rare event options**: `life:Former Boy Scout` in any condition check.

### 5.1 Three kinds (PASS 5)

| Kind | What it is | What it gives |
|---|---|---|
| **Active** | Actually did it (Boy Scout, boxed, hunted, camped, volunteered) | Real skill ranks |
| **Knowledge** (passive) | Consumed it (cooking shows, crime shows, documentaries, survival books) | Knowledge skills, trivia, dialogue, rare insight options. At most rank 1 in the practical skill. |
| **Behavioral** | Changes how they react (horror movies, boxing, emergency work) | Small hidden modifiers: fear resistance, fear / stress recovery, pain tolerance, emergency calm |

Example: **Watches Cooking Shows** does NOT mean Cooking 25. It means Cooking 1, Food Knowledge 3, Cooking revealed. They understand the ideas, but they still have to cook.

Example: **Watched Survival Shows** = Survival Lore 5, Outdoor Lore 3. They know ABOUT survival ("you can collect rainwater", "that mushroom might be edible"), but they do NOT have the Survival skill until they practise it.

### 5.2 Hidden modifiers (PASS 5)

Not shown to the player. Small numbers.

| Modifier | Effect |
|---|---|
| Fear Resist % | Fear builds stress a little slower |
| Fear Recovery % | Stress drains a little faster after a fear |
| Pain Tolerance % | Small; for the pain / injury system |
| Emergency Calm % | Small; less stress in emergencies |
| Social Confidence % | Small; for social / dialogue checks |
| Clue Bonus % | Small; for observation / clue events |
| **Stress Conditioning** | Points from time spent outside the comfort zone. Each point = +3% fear recovery. |

Stress Conditioning comes from: Boxing, Wrestling, team sports, Military Service, Volunteer Firefighter, Lifeguard, Horror Movies. People with these recover faster after scary events because they spent more time outside their comfort zone than the average person.

### 5.3 The list

**Background**
| Name | Kind | Gives |
|---|---|---|
| Military Service | Active | Firearms 5, Discipline 5, Land Navigation 3; Stress Conditioning 2 |
| Foster Care | Active | Resilience 5, Adaptability 5 |
| Parenthood | Active | Caregiving 5, Patience 5 |
| Volunteer Work | Active | First Aid 3, Social Skills 3 |
| Eagle Scout | Active | Camping 5, Land Navigation 3, Firestarting 5, Knots 3 |
| Grew Up On A Farm | Active | Animal Care 5, Crop Cultivation 3, Tractor Operation 3, Repair 3 |
| Sailor Family | Active | Small Craft Operation 5, Sea Navigation 3 |
| Always Around People | Active | Social Skills 3, Social Awareness 3, Teamwork 2 (the opposite of a loner) |
| Hung Around Older People | Knowledge | General Knowledge 3, History Knowledge 2, Patience 2 |
| Grew Up In The Country | Active | Land Navigation 2, Animal Care 2, Firestarting 2, Camping 2, Plant Knowledge 2, Crop Cultivation 2 |
| Church Youth Group | Active | Public Speaking 3, Social Skills 2, Teamwork 2, Caregiving 1; Social Confidence 5 |

**Outdoor**
| Name | Kind | Gives |
|---|---|---|
| Former Boy Scout / Former Girl Scout | Active | Camping 5, Firestarting 5, Knots 5, Land Navigation 2 (Girl Scout: Camping 3, First Aid 2, Cooking 2, Crafting 3) |
| Family Camping Trips | Active | Camping 2, Firestarting 1, Land Navigation 1 |
| Camping | Active | Camping 3, Firestarting 1 |
| Hiking | Active | Land Navigation 3, Camping 1 |
| Grew Up Hunting | Active | Tracking 5, Firearms 5, Animal Processing 2; reveals Rifles |
| Learned Trapping | Active | Trapping 5, Tracking 2, Animal Processing 2 |
| Grew Up Fishing | Active | Freshwater Fishing 5, Patience 2, Water Safety 2 |
| Raised Dogs Growing Up | Active | Animal Handling 5, Animal Care 3 |
| Horseback Riding | Active | Horseback Riding 5, Animal Handling 2 |
| Played Paintball | Active | Tactical Awareness 5, Firearms 2 (cover, moving under pressure, flanking, threat awareness; not real gun experience) |

**School activities / sports** (all give Stress Conditioning 1)
| Name | Gives |
|---|---|
| Boxing Team | Unarmed Combat 5, Confidence 2, +Agility; Pain Tolerance 5 |
| Wrestling Team | Grappling 5, Discipline 2, +Strength; Pain Tolerance 3 (used to physical contact) |
| Football Team | Tackling 4, Teamwork 2, +Endurance |
| Baseball | Throwing 5, +Dexterity |
| Track & Field | +Endurance, +Agility |
| Swim Team | Swimming 5, Water Confidence 3 |
| Played Volleyball | Teamwork 3, +Reflexes |
| Played Basketball | Teamwork 3, Throwing 2, +Agility |

**Lessons**: Took Dance Lessons (Dance 5, Performance 2, +Agility), Ballet (Dance 5, Discipline 3, +Agility), Karate Lessons (Unarmed Combat 5, Discipline 2, +Agility), Took Guitar Lessons (Music 5, Discipline 2).

**Knowledge** (passive)
| Name | Gives |
|---|---|
| Watched Survival Shows | Survival Lore 5, Outdoor Lore 3 (does NOT reveal Survival) |
| Read Survival Books | Survival Lore 3, Outdoor Lore 3, Plant Knowledge 1 |
| Watches Cooking Shows | Cooking 1, Food Knowledge 3 |
| Watches Documentaries | Random Facts 8, History Knowledge 2, Science 2. Line: "I watched a documentary on this once." (bonus info, other event solutions, lore finds) |
| True Crime Fan / Watches Crime Dramas | Observation 2, Investigation 3; Clue Bonus 5. Line: "Doesn't that seem a little suspicious?" |
| Weather Enthusiast | Weather Prediction 5 |
| Random Facts | Random Facts 5 |

**Behavioral**
| Name | Gives |
|---|---|
| Watches Horror Movies | Horror Knowledge 5; Fear Resist 5%, Fear Recovery 5%, Stress Conditioning 1; small chance of a joke when scared. Lines: "Oh great, this is exactly how every horror movie starts." / "Nope. Absolutely not. I've seen this movie before." No combat bonus. |
| Volunteer Firefighter | First Aid 3, Emergency Response 3; Emergency Calm 5, Stress Conditioning 2 |
| Lifeguard | Water Safety 5, Swimming 3, First Aid 2; Emergency Calm 10, Stress Conditioning 1 |
| Community Theater | Performance 5, Confidence 3; Social Confidence 5 |

**Technical**: Built PCs (Computers 5, Electronics 2), Computer Savvy (Basic Technology 5, Computers 5, Programming 2, Electronics 2, Design 2), Amateur Radio Operator (Radio Operation 5, Electronics 2), Model Builder (Crafting 3, Patience 3), Car Enthusiast (Vehicle Knowledge 5, Vehicle Care 2, Vehicle Repair 1: knows cars without being a mechanic).

**Hobby-like interests**: Amateur Photographer (Observation 3, Patience 2, Photography 3), Collector (Valuation 5, Organization 3), Board Game Enthusiast (Strategy 3, Problem Solving 3), Dungeons & Dragons Player (Storytelling 3, Creativity 3, Social Skills 2).

**Artistic**: Art Classes (Visual Arts 5), Creative Writing (Writing 5, Persuasion 2).

**Practical**: Gardening, Sewing, Home Remedies (Home Medicine 5), Good Sense Of Direction (Land Navigation 5), Knot Tying (Knots 5), Firestarting (Firestarting 5), Cooks From Scratch (Cooking 5, Food Knowledge 3, Food Preservation 2).

---

## 6. Missing Experiences (PASS 5)

The mirror image of Life Experiences. **Not flaws, not traits, not disabilities.** Just things a person never got around to learning.

### Rules

1. **A Missing Experience never stops learning.** Bad: "Cannot learn Driving." Good: "Can learn Driving, learns slower until the first success."
2. **It hides the skill and blocks Old World defaults.** (Ed is an Old World Adult but gets no Basic Technology.)
3. **First success removes it, for good.** Once you can ride a bike, you can ride a bike.
4. **Failure teaches.** A meaningful failure (falling in water) still reveals the skill at rank 1.
5. **It is a story moment.** The popup on the first success:
   > NEW SKILL DISCOVERED
   > Driving 1
   > You never learned to drive before the collapse, but everyone starts somewhere.

How "slower" works: with a missing experience, the first success needs about **2 successful tries** instead of 1 (each try counts half). Fran stalls the engine twice, hits a mailbox, and finally drives ten feet.

### List

| Group | Name | Hides | Removed by |
|---|---|---|---|
| Transportation | Never Learned To Ride A Bike | Cycling | A successful bike ride |
| Transportation | Never Learned To Drive | Driving | A successful drive |
| Transportation | Never Operated A Boat | Small Craft Operation | Driving a boat |
| Survival | Never Been Camping | Camping, Firestarting | Camping or lighting a fire |
| Survival | Never Used Tools | Repair, Crafting | A repair or a craft |
| Survival | Never Handled Animals | Animal Handling | Handling an animal |
| Technology | Never Used Computers | Computers, Basic Technology, Programming | Using a computer |
| Technology | Never Used A Smartphone | (nothing hidden) Basic Technology learns slower | Basic Technology rank 5 |
| Water | Never Learned To Swim | Swimming. Fear of water events more likely. | A successful swim |
| Combat | Never Fired A Gun | All firearms | The first shot (Handguns 1 or Rifles 1) |
| Combat | Never Been In A Fight | Unarmed Combat | The first melee hit that lands |

---

## 7. Skills

### 7.1 Discovery is separate from Mastery

The mistake many RPGs make is treating Discovered = Skilled. Here, discovering a skill only puts you at rank 1. The real journey is pushing it from 1 to 50 to 75 to 100. That is where expertise is earned.

Unknown > first meaningful use > revealed at rank 1 > rank 10 first perk > 25 professional > 50 skilled professional > 75 expert > 80+ master.

### 7.2 The ladder (the Skills panel shows these names)

| Rank | Stage | Means | Examples |
|---|---|---|---|
| 0 | Unknown | Hidden. Never tried it, or not aware of it. Not shown in the UI. | Mechanics, Trapping, Swimming, Boxing |
| 1-4 | Beginner | "I have done this before." Many mistakes, very fast XP. | Start a small fire, cast a rod, drive around a parking lot, basic first aid |
| 5-9 | Novice | "I understand the basics." Follows instructions, needs supervision. | Where Former Boy Scout or Watched Cooking Shows might start |
| 10-19 | Amateur | Can do it alone. **Most adults are here.** | Drives regularly, catches fish reliably, cooks simple meals |
| 20-39 | Competent | Trusted to do the job. Many occupations start here. | Delivery Driver: Driving 25 |
| 40-59 | Skilled | Professional quality. Can teach others. | Experienced nurse, mechanic, fisherman |
| 60-79 | Expert | Years of experience. Very hard to reach. | Master carpenter, experienced surgeon, fishing captain |
| 80-94 | Master | Recognised authority. A tiny share of people. | Master chef, master gunsmith, master farmer |
| 95-100 | Legendary | Once in a generation. Most survivors never see it. | World-class surgeon, engineer, Olympic coach |

### 7.3 Discovery (BUILT, the most important rule)

A skill is revealed at rank 1 by its **first successful use**, or by a **meaningful failure** for skills where failing still teaches:
- First fish caught: Fishing 1.
- First time driving a car: Driving 1.
- Falls into water: Swimming 1, even though they weren't good at it.
- Never fired a gun, shoots once and hits: **NEW SKILL DISCOVERED  Handguns 1**.

Parents and children: Firearms is the parent of Handguns, Rifles, Shotguns, Marksman Rifles, Heavy Weapons. Each child is discovered on its own; using a child trains the parent at half XP.

### 7.4 Learning curve (PASS 5)

Very front-loaded. The hardest part of learning is trying it the first time.

| Ranks | Speed |
|---|---|
| 0 - 10 | Very fast |
| 10 - 25 | Fast |
| 25 - 50 | Moderate |
| 50 - 75 | Slow |
| 75 - 100 | Very slow |

Learn speed also depends a little on the skill's stat (x0.75 to x1.3), Student, Post-Collapse generation, the Reading hobby, and learn perks.

**Age (PASS 5).** Not "young = bad at everything, old = good at everything". Instead: **older = more starting knowledge, younger = more growth potential.** Not huge, just enough to matter. Older people are still fully capable of learning, just slower.

| Age | Learning rate | Starting skills |
|---|---|---|
| 12-17 | +30% | Lower (fewer years, fewer life experiences) |
| 18-29 | +15% | Moderate. Peak learning years. |
| 30-49 | Normal | High. Most survivors are here. |
| 50-64 | -10% | Very high |
| 65+ | -20% | Extremely high |

### 7.5 What backgrounds give (PASS 5 limits)

| Source | Usually grants |
|---|---|
| Hobby | 1-5 |
| Life Experience | 1-8 |
| Secondary Occupation | 5-15 |
| Primary Occupation | 10-30 |

Examples: Sab Driving 25, Navigation 15, Boxing 5, Camping 5, Computers 8 (competent at driving, not an expert). Fran Cooking 7, Animal Handling 10, Driving hidden, Writing 5. Ed Hill (52, working farmer) Agriculture 15, Animal Handling 15, Hunting 10, Computers hidden; a retired farmer would be much higher (section 3).

### 7.6 Learning by watching (PASS 5)

When a squadmate within about 12 m does a skill successfully:
- If the watcher has never done it: after watching it about 3 times they pick it up at rank 1 ("picked it up by watching").
- If they know it: they get a small share of the XP (20%), but only up to rank 10. Watching gets you started; only doing it makes you capable.

### 7.7 Perks (PASS 5: moved to 10 / 25 / 50 / 75)

A choice of 2 at each threshold (player picks in the Skills panel, K or Start + X; AI picks by itself).

| Rank | Choice | Examples |
|---|---|---|
| 10 | Basic Specialty | Cooking: Campfire Cooking or Kitchen Cooking. Driving: Careful Driver or Aggressive Driver. |
| 25 | Professional Specialty | Fishing: Freshwater Specialist or Offshore Specialist |
| 50 | Advanced Specialty | Medicine: Trauma Care or Long-Term Care |
| 75 | Expert Specialty | Mechanics: Field Repairs or Heavy Equipment |

---

## 8. The cast

| | Sab (male) | Lucy | Fran | Bex |
|---|---|---|---|---|
| Age | 35 | 19 | 25 | 27 |
| Occupations | Delivery Driver + Bartender | Bartender + Stripper | Bartender + Dog Groomer | Waitress + Bartender |
| Hobbies | Camping, Traveling | Gaming, Reading | Cooking, Reading, Creative Writing | Creative Writing, Traveling |
| Life Experiences | Former Boy Scout, Played Basketball, Boxing Team, Played Paintball, Watches Documentaries, Computer Savvy | Always Around People, Hung Around Older People, Watches Crime Dramas, Watches Cooking Shows, Played Volleyball | Raised Dogs Growing Up, Hiking, Watches Cooking Shows, Watches Horror Movies | Camping, Watches Crime Dramas |
| Missing | Never Learned To Ride A Bike | | Never Learned To Drive | |
| Comes out as | Navigation, Driving, Social Skills, Camping, Knots, basic survival, basic firearms, basic boxing, team sports, basic technology, random facts | Somebody who understands people: confidence, performance, social awareness, conflict resolution, teamwork, general knowledge, decent cooking knowledge, slightly better under stress | Animal handling, patience, cooking, writing, observation, camping, food knowledge, horror trivia | Customer service, memory, multitasking, storytelling, observation, navigation, camping |

| | Don | Ed Hill | Kay Hill |
|---|---|---|---|
| Age | 45 (placeholder) | 52 | 40 |
| Occupation | Unknown for now | Farmer (about 34 years, still working; Family Of Farmers = Master) | not given |
| Life Experiences | Grew Up In The Country, Grew Up Hunting | Grew Up On A Farm, Family Of Farmers, Raised Dogs Growing Up, Grew Up Hunting, Learned Trapping | Grew Up On A Farm, Raised Dogs Growing Up, Gardening, Cooks From Scratch, Horseback Riding |
| Missing | | Never Used Computers | Never Used Computers |
| Comes out as | Tracking, animal processing, firearms, camping, plant knowledge, basic agriculture, without being a professional hunter | A Master farmer from generations of family knowledge: Crop Cultivation ~89, Livestock ~84, Tractor Operation ~80, animal handling, tractor operation, hunting, trapping, repair, some cooking. Technology hidden. Not stupid, just knowledgeable in different areas. | Crop cultivation, cooking, food preservation, horseback riding, animal care |

Don has prefabs Don Older and Don Younger. Lucy and Bex have no survivor prefab yet; Skills Setup fills them when one exists.

---

## 8b. Timeline

- The outbreak happened on **August 20, 2026**.
- The story (the Farm event) starts the next day, **August 21, 2026**. So everyone in the cast was an adult or teen before the fall: all of them are Old World Adults, and nobody is Born To The Fall yet.
- In the catalog: `outbreakDate`, `storyStartDate`, and `yearsSinceOutbreak = 0`.

---

## 9. Where it lives in the project

- Data: `Assets/-Data/Resources/SkillCatalog.asset` (all skills, occupations, hobbies, life and missing experiences, numbers). Code defaults: `Assets/-Scripts/Shared/Skills/SkillCatalog.cs`.
- On each survivor: `CharacterSkills` (background, skills, learning) and `SkillsPanel` (player: K / Start + X).
- Setup: Honestly > Setup > Skills Setup and Honestly > Test > Skills Self Test (both in Full Setup). The cast backgrounds are in `Editor/ZtopiaSkillsSetup.cs`.
- Conditions for dialogue and events: `skill:Handguns >= 10`, `skill:Firearms`, `perk:Steady Hands`, `life:Watches Horror Movies`, `missing:Never Learned To Drive`, `hobby:Camping`, `occupation:Bartender`.

## 10. Guesses to check (Sean)

- All the numbers in section 5.3 and the hidden modifier sizes are guesses based on Sean's examples.
- Don's age. Family trade inherited years (Farmer 30 etc.) and which other characters get one. Ed farming 34 years (since 18). Kay also Never Used Computers ("similar" to Ed).
- Missing experience slowdown = 2 tries for the first success.
- Generation ages: 16+ at the outbreak = Old World Adult (was 20+), 5-15 = Grew Up Fast, under 5 = Born To The Fall. Generation trait numbers as Sean gave them.
- Retired -15% learning stacks with the age table (a 67-year-old retired Old World Adult learns a brand-new skill at about x0.6). Nobody in the cast is retired now.
- Watching: 12 m, 20% XP, only up to rank 10.
- Hiking and Camping exist as both hobbies and life experiences (Sean listed them both ways).

## 11. LATER (needs other systems)

- Cycling, Swimming, boats, computers, trapping and repairs have no use hooks yet (no bikes, no swimming, no repair system). The skills and missing experiences are ready for them.
- Dialogue lines and rare event options need Ink wired up (the `life:` condition is ready).
- Pain Tolerance, Emergency Calm, Social Confidence and Clue Bonus are stored; they need the injury, emergency, dialogue and clue systems to read them.
- Saving skills across scene travel.
