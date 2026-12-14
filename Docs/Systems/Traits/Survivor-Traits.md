# Survivor Traits


> **Rule (Sean 2026-11-01):** being good at something doesn't mean being bad at something else. A strength never comes with an unrelated weakness. Trade-offs on the same activity are allowed (for example Heavy: carries more, moves slower).
> **Sorted by category (2026-11-01):** see `Docs/Trait Master List - Sorted.md`. This file stays the original numbered list.

> **REBUILT 2026-10-25 after the PC crash.** The original file was lost. Source: Sean's Grok chat "Zombie Apocalypse
> Game Character Traits List" (the combined 115-trait list + the extra 100 = 215). Names and descriptions are exactly
> as in that chat. **Duplicates removed 2026-10-25 at Sean's request: 215 -> 190 traits** (the cut ones are listed at
> the bottom with the trait that replaces each). Categories were redone for this rebuild.
> **2026-10-31 design lock:** Fear of Heights, Claustrophobic, Pyrophobic, Hydrophobic and Afraid of Depths are **Fears** now (Assets/-Data/Fears,
> FearDefinition), not traits - they stay listed below for reference but the trait builder skips them (185 trait assets). Every trait asset
> also has a design **Kind**: Background / Personality / Habit / Talent / Mental / Condition (judgment calls: Docs/Trait Categories - Judgment Calls.md).
> **#** = position in Sean's lists (1-115 = combined list, 116-215 = the extra 100), so gaps are the removed ones.

## Status

- Survivor traits are **not built yet**. Wiring them is step 7 of the build order in `Docs/Faction-Base-Camp-Design.md`.
- "Ties into" names the system that already exists for a trait to plug into (blank = needs a new system first).
- Systems these traits need that don't exist yet: stress / mental stability, illness and infection, bleeding, fractures,
  addiction / withdrawal, crafting, repairing, fuel, swimming, climbing, navigation / maps, weather, carry weight.
- Stats already in code that traits will set (now set by hand): Appetite, Conformity and Loyalty (`SurvivorRelax`),
  Reaction Speed (`SurvivorDefense`), body weight band (`CharacterBody`). See `Docs/Formulas and Percentages.md`.

## Counts

| Category | Traits |
|---|---|
| Food and needs | 19 |
| Sleep and rest | 9 |
| Body and health | 16 |
| Mind and nerves | 23 |
| Social and personality | 20 |
| Combat | 8 |
| Movement and stealth | 14 |
| Senses | 4 |
| Luck, items and memory | 13 |
| Camping and wilderness | 22 |
| Crafting and repair | 15 |
| Driving and vehicles | 17 |
| Swimming and climbing | 12 |
| **Total** | **192** |

## Food and needs (19)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 1 | Picky Eater | Refuses disliked food until near starvation. | SurvivorRelax meals |
| 2 | Constant Snacker | Randomly consumes food. | SurvivorRelax snack threshold |
| 3 | Bottomless Pit | Always hungry; never feels full. | SurvivorRelax Appetite / rations |
| 15 | Germaphobe | Avoids dirty food; higher illness resistance. |  |
| 16 | Addict | Craves substances; suffers withdrawal. |  |
| 39 | Iron Stomach | Handles spoiled food better. |  |
| 56 | Allergic | Reacts badly to certain foods or plants. |  |
| 62 | Clean Freak | Stress rises in dirty areas. |  |
| 63 | Dirty | Comfortable in filth; higher infection risk. |  |
| 95 | Food Sensitive | Certain foods cause sickness. |  |
| 97 | Slow Metabolism | Hunger rises slowly. | SurvivorRelax Appetite < 1 |
| 98 | Fast Metabolism | Hunger rises quickly. | SurvivorRelax Appetite > 1 |
| 99 | Addictive Personality | Forms habits faster. |  |
| 100 | Resistant | Harder to addict. |  |
| 116 | Campfire Cook | Meals made at camps restore more. | Camping meal morale |
| 159 | Forager | Finds edible plants easier. | Camping Forage rate |
| 160 | Poison Picker | Risks toxic plants. |  |
| 166 | Loud Cook | Cooking attracts attention. | Camping trouble |
| 167 | Ration Master | Stretches food supplies. | Settlement rationing |

## Sleep and rest (9)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 4 | Heavy Sleeper | Sleeps through alarms; needs waking. | Watch alarm wake (30 m) |
| 5 | Light Sleeper | Wakes at any noise. | Watch alarm wake |
| 6 | Night Owl | Stronger at night; weaker by day. | TimeManager period |
| 7 | Early Bird | Energized mornings; tires after dark. | TimeManager period |
| 11 | Insomniac | Poor rest; mental stability drains faster. | SurvivorRelax Rest |
| 12 | Lazy | Moves and works slower; less stamina drain. | stamina / work speed |
| 13 | Hyperactive | Acts faster. | stamina, footstep noise |
| 120 | Sleeps Cold | Needs extra blankets or loses rest. | Camping rest quality |
| 122 | Snore Loud | Camp noise alerts nearby threats. | Noise.Emit at camp |

## Body and health (16)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 30 | Slow | Reduced speed; lower stamina use. | SurvivorMovement speed |
| 31 | Fast | Quicker movement. | SurvivorMovement speed |
| 32 | Heavy | Carries more; moves slower. | CharacterBody weight band |
| 33 | Light | Moves faster; less carry capacity. | CharacterBody weight band |
| 34 | Fragile | Takes more damage. | CharacterHealth max |
| 35 | Tough | Resists damage. | CharacterHealth / Impact Resistance |
| 36 | Bleeder | Wounds cause more blood loss. |  |
| 37 | Clotter | Bleeds less. |  |
| 38 | Sickly | Higher illness chance. |  |
| 40 | Weak Lungs | Shorter sprints; tires faster. | stamina (sprint drain 8/s) |
| 41 | Hardy | Runs longer before fatigue. (+1 Endurance; was "Endurance", renamed 2026-11-01 so it does not share the stat's name) | stamina |
| 57 | Resilient | Recovers from injuries faster. | health regen |
| 59 | Thick Skin | Resists minor cuts. |  |
| 91 | Brittle Bones | Higher break chance. |  |
| 92 | Dense Bones | Resists breaks; heavier. |  |
| 94 | Iron Constitution | Resists disease better. |  |

## Mind and nerves (23)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 14 | Claustrophobic | Stress rises in tight spaces. | RoofHider indoors |
| 18 | Reckless | Takes risks for speed; higher injury chance. |  |
| 19 | Cautious | Moves safer and slower; avoids more danger. **RETIRED 2026-11-01: use the Cautious-Bold Moral Compass** |  |
| 21 | Paranoid | Spots threats early; trusts slowly. |  |
| 46 | Anxious | Stress builds faster. |  |
| 47 | Calm | Stress rises slowly. |  |
| 48 | Cowardly | Flees combat more often. | SurvivorSurrender, AI fall back |
| 49 | Brave | Stands ground longer. | SurvivorSurrender, AI fall back |
| 60 | Jumpy | Startles easily at noise. | SurvivorDefense Reaction Speed |
| 61 | Steady Nerves | Rarely panics. | surrender / flee |
| 71 | Overconfident | Underestimates threats. |  |
| 72 | Hot-Headed | Anger builds fast; damage rises, control drops. |  |
| 73 | Level-Headed | Stays composed. |  |
| 77 | Open Air | Prefers outdoors; stress rises indoors. | RoofHider indoors |
| 79 | Pyrophobic | Fears fire; weaker with flames. |  |
| 81 | Hydrophobic | Avoids water. |  |
| 108 | Methodical | Works carefully; slower but safer. |  |
| 110 | Cold-Blooded | Efficient in combat. |  |
| 111 | Optimistic | Boosts morale; resists despair. **RETIRED 2026-11-01: use Outlook Expectation Optimistic** |  |
| 115 | Trauma-Hardened | Resists mental breakdowns. |  |
| 148 | Afraid of Depths | Panics in deep water. |  |
| 152 | Fear of Heights | Stress rises while climbing. |  |
| 202 | Frustrated Fixer | Stress rises during repairs. |  |

## Social and personality (20)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 22 | Trusting | Bonds faster; easier to deceive. |  |
| 23 | Loner | Stronger alone; weaker in groups. | Never Alone rule |
| 24 | Team Player | Gains bonuses near allies; suffers alone. | Never Alone rule |
| 26 | Pacifist | Avoids combat; lower damage. |  |
| 50 | Greedy | Hoards rare items; shares less. |  |
| 51 | Generous | Shares willingly; gains trust. |  |
| 64 | Chatty | Talks more; can attract attention. | Social need, noise |
| 65 | Quiet | Speaks rarely; harder to coordinate. |  |
| 66 | Leader | Boosts nearby ally morale. | morale near allies |
| 67 | Follower | Performs better under orders. | Conformity high |
| 74 | Kleptomaniac | Steals small items. | No Stealing rule |
| 75 | Honest | Never steals; gains trust faster. | No Stealing rule |
| 101 | Social Butterfly | Builds relationships faster. | Social need |
| 102 | Aloof | Slow to bond. | Social need |
| 103 | Leader Material | Allies follow more readily. | Loyalty / leader opinion |
| 104 | Insubordinate | Resists commands. | SurvivorRelax Conformity low |
| 112 | Street Smart | Reads situations fast. |  |
| 113 | Book Smart | Strong medical/engineering knowledge. |  |
| new | Oblivious | Can't read the room: misses social cues, says the wrong thing with no bad intent. Strangers lose affinity; close friends learn "they don't mean it". With Chatty: talks at the wrong time, and a "shhh" near danger may get a louder reply ("Don't tell me to shhh, that's rude, I was talking!"), making a Voice noise that can pull Infected. | Love/Hate affinity (smaller hit if the listener already likes them) |
| new | Perceptive | Reads moods early, knows when to stay quiet, notices when someone is upset or lying. | Love/Hate, dialogue checks |

## Combat (11)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 20 | Pyromaniac | Better with fire; risks accidents. |  |
| 25 | Aggressive | Hits harder. |  |
| 27 | Marksman | Better ranged accuracy. | SurvivorShooting spread |
| 28 | Brawler | Stronger melee. | SurvivorCombat damage |
| 69 | Trigger Happy | Wastes ammo. | AI burst size |
| 70 | Ammo Saver | Conserves bullets. | AI burst size |
| 83 | Weak Grip | Drops items under stress. | weapon drop / SurvivorGrab |
| 84 | Iron Grip | Rarely drops tools. | weapon drop / SurvivorGrab |
| 216 | Fighter's Timing | Longer combo window (+0.2 s after a swing ends). | SurvivorCombat combo window |
| 217 | Fighter's Instinct | Combos continue even if the previous swing missed or was blocked. | SurvivorCombat combo |
| 218 | Killer Instinct | Finisher health threshold 25% -> 35%. | SurvivorCombat finisher |

## Movement and stealth (14)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 8 | Clumsy | Drops items and makes noise more often. Even simple tasks ("hand me a cup") can fumble (~1 in 4 for a bad case); the failed catch smacks it away to bounce across the floor. | footstep noise, Impact noise on drops, fragile items break |
| 29 | Agile | Quieter movement and better dodges. | SurvivorDefense dodge, footsteps |
| 85 | Loud Breather | Makes more noise while moving. | Noise |
| 86 | Silent | Quieter actions. | footstep noise, awareness visibility |
| 87 | Heavy Footed | Leaves clearer tracks. |  |
| 88 | Light Step | Harder to track. |  |
| 125 | Trail Blazer | Finds paths through rough terrain. |  |
| 153 | Sure Footed | Less chance of falling. |  |
| 155 | Mountain Goat | Moves well on steep slopes. | slopes |
| 156 | Flat Footed | Struggles on uneven ground. |  |
| 163 | Camouflage | Blends into surroundings better. | awareness visibility |
| 164 | Stands Out | Easier for enemies to spot. | awareness visibility |
| 208 | Swamp Walker | Moves better in wetlands. | Zone slow (mud / water) |
| 209 | Bogged Down | Slows in mud or water. | Zone slow (mud / water) |

## Senses (4)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 42 | Night Blind | Poor vision in darkness. | CharacterAwareness sight in dark |
| 43 | Keen Eyes | Sharp eyesight. (+1 Awareness) | Sight Range |
| 44 | Deaf | Misses sounds; less startled. | hearing |
| 45 | Sharp Hearing | Sharp hearing. (+1 Awareness) | hearing |

## Luck, items and memory (13)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 9 | Hoarder | Collects junk; reduced inventory space. |  |
| 10 | Wasteful | Uses more resources than needed. |  |
| 52 | Forgetful | Misplaces items occasionally. |  |
| 53 | Organized | Finds stored items faster. |  |
| 54 | Unlucky | Worse random event outcomes. (-1 Luck) |  |
| 55 | Lucky | Better scavenging and risk odds. (+1 Luck) |  |
| 105 | Photographic Memory | Remembers locations and loot better. |  |
| 109 | Resourceful | Improvises tools from scrap. |  |
| 128 | Scrap Hoarder | Gathers extra materials. |  |
| 196 | Pack Mule | Carries camping gear easier. |  |
| 197 | Overpacker | Brings too much gear. |  |
| 198 | Minimalist | Travels lighter; less prepared. |  |
| 213 | Overlooks Parts | Misses useful scrap. |  |

## Camping and wilderness (22)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 117 | Tent Tangle | Struggles setting up shelters. |  |
| 118 | Fire Starter | Lights fires faster and hotter. | Camping fire |
| 119 | Wet Wood | Campfires fail more often in rain. |  |
| 121 | Bug Magnet | Attracts insects at camps. |  |
| 123 | Early Packer | Breaks camp faster. | Camping break |
| 124 | Lost in Woods | Navigates forests poorly. |  |
| 161 | Trap Setter | Builds better snares. | Trap.cs |
| 162 | Trap Trigger | Sets off traps more. | Trap.cs |
| 165 | Quiet Camper | Makes less noise at camps. | Camping trouble |
| 169 | Weather Wise | Predicts storms better. |  |
| 170 | Storm Chaser | Moves during bad weather. |  |
| 171 | Shelter Builder | Constructs stronger camps. | Camping Fortify |
| 172 | Leaky Roof | Shelters fail in rain. |  |
| 173 | Map Reader | Navigates with maps accurately. |  |
| 174 | Directionally Challenged | Gets lost easily. |  |
| 175 | Compass Broken | Navigation tools fail more. |  |
| 192 | Bushcrafter | Crafts from natural materials better. |  |
| 193 | City Kid | Poor at wilderness crafting. |  |
| 194 | Fire Keeper | Maintains campfires longer. | Camping fire |
| 195 | Smoke Signal | Fires produce more visible smoke. | Camping trouble |
| 210 | Campsite Organizer | Sets up efficient camps. |  |
| 211 | Messy Camper | Leaves clutter that attracts pests. | Camping trouble |

## Crafting and repair (15)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 126 | Crafty Hands | Builds items quicker. |  |
| 127 | Butter Fingers | Crafting fails more often. |  |
| 129 | Wasteful Builder | Uses more resources crafting. |  |
| 131 | Perfectionist | Crafts higher quality; takes longer. |  |
| 132 | Jury Rigger | Repairs hold temporarily only. |  |
| 133 | Tool Magnet | Finds repair tools easier. |  |
| 135 | All Thumbs | Repair attempts fail more. |  |
| 176 | Mechanic Mind | Understands machines quickly. |  |
| 177 | Tech Illiterate | Struggles with complex repairs. |  |
| 179 | Scrappy Fix | Repairs with less materials. |  |
| 180 | Over-Engineer | Builds stronger but slower. |  |
| 181 | Quick Patch | Temporary fixes done fast. |  |
| 199 | Gadgeteer | Builds useful small devices. |  |
| 200 | Broken Tools | Equipment wears out faster. |  |
| 201 | Tireless Repair | Fixes things without rest penalty. |  |

## Driving and vehicles (17)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 68 | Reckless Driver | Faster vehicle handling; higher crash chance. | Vehicle crash |
| 134 | Grease Monkey | Fixes vehicles faster. |  |
| 136 | Engine Whisperer | Diagnoses vehicle issues quickly. |  |
| 138 | Cautious Driver | Slower but safer on roads. |  |
| 139 | Road Rage | Aggressive driving; draws attention. | engine noise |
| 140 | Smooth Operator | Better vehicle control. |  |
| 141 | Off-Road Pro | Handles rough terrain well. | Vehicle Off Road rating |
| 142 | City Driver | Struggles off pavement. | Vehicle Off Road rating |
| 143 | Fuel Sipper | Vehicles use less fuel. |  |
| 144 | Gas Guzzler | Burns more fuel. |  |
| 145 | Hot Rodder | Boosts vehicle speed temporarily. | Vehicle nitro |
| 178 | Parts Hoarder | Keeps spare vehicle parts. |  |
| 182 | Fuel Finder | Locates gas easier. |  |
| 184 | Night Driver | Better vision while driving at night. |  |
| 185 | Headlight Blind | Struggles with oncoming lights. |  |
| 204 | Stuck in Mud | Vehicles bog down easier. | Vehicle Off Road rating |
| 214 | Driver’s Instinct | Avoids road hazards better. |  |

## Swimming and climbing (12)

| # | Trait | What it does | Ties into (existing code) |
|---|---|---|---|
| 82 | Strong Swimmer | Moves well in water. |  |
| 146 | Fish Out of Water | Swims poorly. |  |
| 149 | Buoyant | Floats easier; less stamina swimming. |  |
| 150 | Heavy in Water | Sinks faster; tires quickly. |  |
| 151 | Climber | Scales walls and cliffs better. |  |
| 154 | Slippery Hands | Drops while climbing. |  |
| 157 | Rope Expert | Ties knots and rappels faster. |  |
| 158 | Knot Mess | Ropes tangle often. |  |
| 187 | Cramp Prone | Muscle cramps while swimming. |  |
| 190 | Grip Strength | Holds on longer while climbing. |  |
| 206 | Cautious Climber | Climbs safer but slower. |  |
| 207 | Free Solo | Climbs without gear; higher fall risk. |  |

## Removed duplicates (2026-10-25, Sean: "remove all duplicates")

25 traits removed; each one's effect lives on in the trait kept.

| # | Removed | Its description | Kept instead |
|---|---|---|---|
| 147 | Strong Swimmer | Crosses water faster. | Strong Swimmer (exact repeat (#82 kept)) |
| 203 | Off-Road Expert | Vehicles handle mud and rocks better. | Off-Road Pro (same effect) |
| 205 | Speed Racer | Temporary vehicle boosts. | Hot Rodder (same effect) |
| 130 | MacGyver | Improvises tools from junk. | Resourceful (same effect) |
| 137 | Lead Foot | Drives faster; higher crash risk. | Reckless Driver (same effect) |
| 215 | Accident Prone | More vehicle mishaps. | Reckless Driver (same effect) |
| 76 | Deep Sleeper | Hard to wake; misses warnings. | Heavy Sleeper (same effect) |
| 58 | Brittle | Higher fracture chance. | Brittle Bones (same effect) |
| 89 | Bleeds Easily | Faster blood loss. | Bleeder (same effect) |
| 90 | Clots Fast | Bleeding stops quicker. | Clotter (same effect) |
| 17 | Pack Rat | Refuses to discard useless items. | Hoarder (same effect) |
| 107 | Nerves of Steel | Rarely panics. | Steady Nerves (same effect) |
| 106 | Fortunate | Slightly better outcomes. | Lucky (same effect) |
| 80 | Firebug | Drawn to fire; better with it but starts accidents. | Pyromaniac (same effect) |
| 78 | Filthy | Ignores hygiene; higher infection chance. | Dirty (same effect) |
| 93 | Weak Immune | Catches illness more. | Sickly (same effect) |
| 188 | Rock Climber | Excels on vertical surfaces. | Climber (same effect) |
| 186 | Water Baby | Swims longer without fatigue. | Buoyant (same effect (less tiring swims)) |
| 96 | Bottomless Appetite | Eats more without weight gain. | Bottomless Pit (same effect) |
| 168 | Overeater | Consumes rations faster. | Bottomless Pit (same effect) |
| 183 | Empty Tank | Vehicles run out sooner. | Gas Guzzler (same effect) |
| 191 | Sweaty Palms | Slips more on holds. | Slippery Hands (same effect) |
| 189 | Vertigo | Dizzy at heights. | Fear of Heights (same effect) |
| 114 | Stealthy | Excels at quiet avoidance. | Silent (same effect) |
| 212 | Resourceful Scavenger | Finds crafting parts in ruins. | Scrap Hoarder (same effect) |

Kept on purpose (similar, but they do different things): Addict / Addictive Personality (withdrawal vs gets hooked faster),
Leader / Leader Material (morale vs following orders), Jury Rigger / Quick Patch (fixes don't last vs fixes are fast),
Grease Monkey / Engine Whisperer / Mechanic Mind (repair speed vs diagnosing vs machines in general), Lost in Woods /
Directionally Challenged (forests only vs everywhere), Germaphobe / Clean Freak (food vs stress), Hoarder / Scrap Hoarder /
Parts Hoarder (junk vs crafting materials vs vehicle parts), Cautious / Methodical (moving vs working). Say if any of these should go too.

## To do

1. Sean: pick how many traits each survivor rolls (and whether some pairs are exclusive, e.g. Night Owl / Early Bird).
2. Make a `SurvivorTrait` data type (like `InfectedTrait`: enum + modifiers) and a Traits list on survivors.
3. Wire the traits that plug into existing systems first (the "Ties into" column), then the ones that need new systems.
