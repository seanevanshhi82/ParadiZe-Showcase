# Trait Master List - Sorted

> **Rule:** being good at something doesn't mean being bad at something else. A strength never comes with an unrelated weakness. Trade-offs on the same activity are allowed (for example Heavy: carries more, moves slower).

Generated from the trait assets (`Assets/-Data/Traits`, the **Kind** field). **183 traits** in 6 categories, plus **5 Fears**.
**(?)** = my judgment call, open to change. The reasons are in [Trait Categories - Judgment Calls](Trait%20Categories%20-%20Judgment%20Calls.md).
To move a trait, set its Kind in the Inspector.
**Update:** Optimistic and Cautious retired (Outlook Expectation / Cautious-Bold Moral Compass cover them; old checks still work). Stat-in-disguise traits now carry stat modifiers (Keen Eyes, Sharp Hearing, Hardy, Lucky, Unlucky). The original numbered list with groups is `Docs/Survivor-Traits.md`.

**What traits do in the game now.** About 100 traits add to or take from a stat (for example Jumpy: Reflexes +1, Composure -1; Lucky: Luck +2). On top of that:
- **Mind and nerves** traits change how fast Stress builds and drains (Anxious builds it faster and lets it go slower; Calm the opposite) and which breaking point someone tends to have (Brave leans to Desperate Heroism, Cowardly to Panic, Hot-Headed to Aggression, Paranoid to Obsession).
- **Body** traits change health and stamina (Tough and Fragile change max health, Resilient heals faster, Hardy has more stamina, Weak Lungs recovers it slower).
- **Social** traits react to who is around: Team Players calm down near squad mates, Social Butterflies gain Hope with company and get uneasy alone, Loners relax alone and get tense in crowds, and leaders steady the squad mates near them.
- **Open Air** makes someone uneasy under a roof.

**Systems that came over from the earlier prototype** (camping, food and sleep, driving) bring their traits with them:
- **Food and sleep:** people get hungry, thirsty and tired over the day and eat from their own bag at mealtimes. Hunger never takes health; it costs Hope, then stamina, then adds Stress. Fast and Slow Metabolism change how fast they get hungry, Ration Master gets more from each meal, Picky Eaters skip food they don't like, Iron Stomach handles spoiled food, Insomniacs sleep badly, and Night Owls and Early Birds tire at different hours.
- **Stealth:** Silent, Agile and Light Step walk quieter; Clumsy and Heavy Footed louder (Clumsy also knocks things over). Camouflage is harder to spot and Stands Out easier. Loud Breathers can be heard when they run, and Chatty people talk.
- **Fighting:** Aggressive and Brawler hit harder (Brawler with fists and melee), Pacifists softer. Marksmen shoot tighter, Trigger Happy looser and longer, Ammo Savers in short bursts. Killer Instinct finishes downed enemies more often.
- **Camping:** Foragers, Bushcrafters and Trap Setters bring back more; City Kids less. Fire Starters can light a fire with no lighter, Fire Keepers burn half the wood, and Wet Wood can fail to catch. Quiet Campers draw less trouble; Messy Campers, Loud Cooks, Smoke Signals and loud snorers draw more. Light Sleepers wake the camp in time; Heavy Sleepers wake up last. Campfire Cooks make a better meal, and Sleeps Cold needs the fire.
- **Driving:** Hot Rodders get more power, Reckless Drivers go faster but wreck more, Cautious Drivers go slower and safer. Off-Road Pros handle fields and dirt, Stuck in Mud and City Drivers don't. Smooth Operators hold a slide, Driver's Instinct softens crashes, Road Rage hits harder, Headlight Blind is slow at night, and Night Drivers are quicker. Engine Whisperers run quieter, and a Grease Monkey can patch up a wrecked car.

- **Fuel:** Fuel Sippers burn less gas and Gas Guzzlers more. A Fuel Finder siphons gas from parked cars and turns up more gas cans when scavenging.

Crafting and swimming traits wait on those systems. Parts Hoarder waits on car parts.

| Category | What it means | Count |
|---|---|---|
| Background | life before / where they come from (permanent) | 8 |
| Personality | who they are, with people | 28 |
| Habit | how they tend to do things (can change) | 49 |
| Talent | skills that grow with experience | 43 |
| Mental | the mind and nerves | 14 |
| Condition | the body, health, senses, or something they are stuck with | 43 |
| **Total** | | **185** |

## Background (8)

- **Book Smart** (?) - Strong medical/engineering knowledge.
- **Bushcrafter** - Crafts from natural materials better.
- **City Driver** (?) - Struggles off pavement.
- **City Kid** - Poor at wilderness crafting.
- **Fish Out of Water** (?) - Swims poorly.
- **Lost in Woods** (?) - Navigates forests poorly.
- **Street Smart** (?) - Reads situations fast.
- **Tech Illiterate** (?) - Struggles with complex repairs.

## Personality (28)

- **Addictive Personality** (?) - Forms habits faster.
- **Aggressive** (?) - Hits harder.
- **Aloof** - Slow to bond.
- **Chatty** - Talks more; can attract attention.
- **Cold-Blooded** (?) - Efficient in combat.
- **Follower** - Performs better under orders.
- **Generous** - Shares willingly; gains trust.
- **Greedy** - Hoards rare items; shares less.
- **Honest** - Never steals; gains trust faster.
- **Hot-Headed** (?) - Anger builds fast; damage rises, control drops.
- **Hyperactive** (?) - Acts faster.
- **Insubordinate** - Resists commands.
- **Lazy** (?) - Moves and works slower; less stamina drain.
- **Leader** - Boosts nearby ally morale.
- **Leader Material** - Allies follow more readily.
- **Loner** - Stronger alone; weaker in groups.
- **Methodical** (?) - Works carefully; slower but safer.
- **Oblivious** - Can't read the room: misses social cues and says the wrong thing with no bad intent. Strangers lose affinity; people who know them well learn "they don't mean it" (smaller hits). **With Chatty:** talks and makes noise at the wrong time; when someone whispers "shhh" near danger, there's a chance they answer even louder ("Don't tell me to shhh, that's rude, I was talking!"): a Voice noise that can pull nearby Infected. *(added 2026-12-13, no asset yet)*
- **Overconfident** (?) - Underestimates threats.
- **Pacifist** - Avoids combat; lower damage.
- **Perceptive** - Reads moods early, knows when to stay quiet, notices when someone is upset or lying. *(added 2026-12-13, no asset yet)*
- **Perfectionist** (?) - Crafts higher quality; takes longer.
- **Quiet** - Speaks rarely; harder to coordinate.
- **Reckless** (?) - Takes risks for speed; higher injury chance.
- **Social Butterfly** - Builds relationships faster.
- **Storm Chaser** (?) - Moves during bad weather.
- **Team Player** - Gains bonuses near allies; suffers alone.
- **Trusting** - Bonds faster; easier to deceive.

## Habit (49)

- **All Thumbs** (?) - Repair attempts fail more.
- **Broken Tools** (?) - Equipment wears out faster.
- **Butter Fingers** (?) - Crafting fails more often.
- **Campfire Cook** - Meals made at camps restore more.
- **Campsite Organizer** (?) - Sets up efficient camps.
- **Cautious Climber** (?) - Climbs safer but slower.
- **Cautious Driver** (?) - Slower but safer on roads.
- **Clean Freak** - Stress rises in dirty areas.
- **Compass Broken** (?) - Navigation tools fail more.
- **Constant Snacker** - Randomly consumes food.
- **Directionally Challenged** (?) - Gets lost easily.
- **Dirty** - Comfortable in filth; higher infection risk.
- **Early Bird** - Energized mornings; tires after dark.
- **Early Packer** (?) - Breaks camp faster.
- **Free Solo** (?) - Climbs without gear; higher fall risk.
- **Gas Guzzler** (?) - Burns more fuel.
- **Heavy Footed** (?) - Leaves clearer tracks.
- **Heavy Sleeper** - Sleeps through alarms; needs waking.
- **Hoarder** - Collects junk; reduced inventory space.
- **Jury Rigger** (?) - Repairs hold temporarily only.
- **Kleptomaniac** (?) - Steals small items.
- **Knot Mess** (?) - Ropes tangle often.
- **Leaky Roof** (?) - Shelters fail in rain.
- **Light Sleeper** - Wakes at any noise.
- **Loud Cook** - Cooking attracts attention.
- **Messy Camper** (?) - Leaves clutter that attracts pests.
- **Minimalist** - Travels lighter; less prepared.
- **Night Owl** - Stronger at night; weaker by day.
- **Organized** - Finds stored items faster.
- **Over-Engineer** (?) - Builds stronger but slower.
- **Overlooks Parts** - Misses useful scrap.
- **Overpacker** - Brings too much gear.
- **Parts Hoarder** (?) - Keeps spare vehicle parts.
- **Picky Eater** - Refuses disliked food until near starvation.
- **Poison Picker** - Risks toxic plants.
- **Quiet Camper** (?) - Makes less noise at camps.
- **Reckless Driver** (?) - Faster vehicle handling; higher crash chance.
- **Road Rage** (?) - Aggressive driving; draws attention.
- **Scrap Hoarder** - Gathers extra materials.
- **Smoke Signal** (?) - Fires produce more visible smoke.
- **Snore Loud** - Camp noise alerts nearby threats.
- **Stands Out** (?) - Easier for enemies to spot.
- **Stuck in Mud** (?) - Vehicles bog down easier.
- **Tent Tangle** (?) - Struggles setting up shelters.
- **Trap Trigger** (?) - Sets off traps more.
- **Trigger Happy** (?) - Wastes ammo.
- **Wasteful** - Uses more resources than needed.
- **Wasteful Builder** (?) - Uses more resources crafting.
- **Wet Wood** (?) - Campfires fail more often in rain.

## Talent (43)

- **Agile** - Quieter movement and better dodges.
- **Ammo Saver** - Conserves bullets.
- **Brawler** - Stronger melee.
- **Camouflage** - Blends into surroundings better.
- **Climber** - Scales walls and cliffs better.
- **Crafty Hands** - Builds items quicker.
- **Driver's Instinct** - Avoids road hazards better.
- **Engine Whisperer** - Diagnoses vehicle issues quickly.
- **Fire Keeper** - Maintains campfires longer.
- **Fire Starter** - Lights fires faster and hotter.
- **Forager** (?) - Finds edible plants easier.
- **Fuel Finder** - Locates gas easier.
- **Fuel Sipper** - Vehicles use less fuel.
- **Gadgeteer** - Builds useful small devices.
- **Grease Monkey** - Fixes vehicles faster.
- **Grip Strength** - Holds on longer while climbing.
- **Hot Rodder** - Boosts vehicle speed temporarily.
- **Iron Grip** - Rarely drops tools.
- **Light Step** - Harder to track.
- **Map Reader** - Navigates with maps accurately.
- **Marksman** - Better ranged accuracy.
- **Mechanic Mind** - Understands machines quickly.
- **Mountain Goat** - Moves well on steep slopes.
- **Night Driver** - Better vision while driving at night.
- **Off-Road Pro** - Handles rough terrain well.
- **Pack Mule** (?) - Carries camping gear easier.
- **Photographic Memory** (?) - Remembers locations and loot better.
- **Quick Patch** - Temporary fixes done fast.
- **Ration Master** (?) - Stretches food supplies.
- **Resourceful** (?) - Improvises tools from scrap.
- **Rope Expert** - Ties knots and rappels faster.
- **Scrappy Fix** - Repairs with less materials.
- **Shelter Builder** - Constructs stronger camps.
- **Silent** - Quieter actions.
- **Smooth Operator** - Better vehicle control.
- **Strong Swimmer** - Moves well in water.
- **Sure Footed** - Less chance of falling.
- **Swamp Walker** - Moves better in wetlands.
- **Tireless Repair** - Fixes things without rest penalty.
- **Tool Magnet** - Finds repair tools easier.
- **Trail Blazer** - Finds paths through rough terrain.
- **Trap Setter** - Builds better snares.
- **Weather Wise** - Predicts storms better.

## Mental (14)

- **Anxious** - Stress builds faster.
- **Brave** - Stands ground longer.
- **Calm** - Stress rises slowly.
- **Cowardly** - Flees combat more often.
- **Forgetful** (?) - Misplaces items occasionally.
- **Frustrated Fixer** (?) - Stress rises during repairs.
- **Germaphobe** (?) - Avoids dirty food; higher illness resistance.
- **Jumpy** - Startles easily at noise.
- **Level-Headed** - Stays composed.
- **Open Air** (?) - Prefers outdoors; stress rises indoors.
- **Paranoid** - Spots threats early; trusts slowly.
- **Pyromaniac** (?) - Better with fire; risks accidents.
- **Steady Nerves** - Rarely panics.
- **Trauma-Hardened** - Resists mental breakdowns.

## Condition (43)

- **Addict** - Craves substances; suffers withdrawal.
- **Allergic** - Reacts badly to certain foods or plants.
- **Bleeder** - Wounds cause more blood loss.
- **Bogged Down** (?) - Slows in mud or water.
- **Bottomless Pit** (?) - Always hungry; never feels full.
- **Brittle Bones** - Higher break chance.
- **Bug Magnet** (?) - Attracts insects at camps.
- **Buoyant** (?) - Floats easier; less stamina swimming.
- **Clotter** - Bleeds less.
- **Clumsy** (?) - Drops items and makes noise more often. *Detail (2026-12-13):* even simple tasks ("hand me a cup") can fumble, about 1 in 4 for a bad case. The failed catch makes it worse: the item gets smacked with the other hand, flies a few feet and bounces across the floor. A dropped item makes an Impact noise (bad near Infected); fragile items can break.
- **Cramp Prone** (?) - Muscle cramps while swimming.
- **Deaf** (?) - Misses sounds; less startled.
- **Dense Bones** - Resists breaks; heavier.
- **Hardy** (?) - Runs longer before fatigue. **+1 Endurance** (was "Endurance")
- **Fast** (?) - Quicker movement.
- **Fast Metabolism** (?) - Hunger rises quickly.
- **Flat Footed** (?) - Struggles on uneven ground.
- **Food Sensitive** (?) - Certain foods cause sickness.
- **Fragile** (?) - Takes more damage.
- **Headlight Blind** (?) - Struggles with oncoming lights.
- **Heavy** (?) - Carries more; moves slower.
- **Heavy in Water** (?) - Sinks faster; tires quickly.
- **Insomniac** - Poor rest; mental stability drains faster.
- **Iron Constitution** - Resists disease better.
- **Iron Stomach** (?) - Handles spoiled food better.
- **Keen Eyes** (?) - Sharp eyesight. **+1 Awareness**
- **Light** (?) - Moves faster; less carry capacity.
- **Loud Breather** (?) - Makes more noise while moving.
- **Lucky** (?) - Better scavenging and risk odds. **+1 Luck**
- **Night Blind** (?) - Poor vision in darkness.
- **Resilient** - Recovers from injuries faster.
- **Resistant** (?) - Harder to addict.
- **Sharp Hearing** (?) - Sharp hearing. **+1 Awareness**
- **Sickly** - Higher illness chance.
- **Sleeps Cold** (?) - Needs extra blankets or loses rest.
- **Slippery Hands** (?) - Drops while climbing.
- **Slow** (?) - Reduced speed; lower stamina use.
- **Slow Metabolism** (?) - Hunger rises slowly.
- **Thick Skin** - Resists minor cuts.
- **Tough** (?) - Resists damage.
- **Unlucky** (?) - Worse random event outcomes. **-1 Luck**
- **Weak Grip** (?) - Drops items under stress.
- **Weak Lungs** - Shorter sprints; tires faster.

## Fears (40) - confirmed 2026-11-01

Fears are their own type (`Assets/-Data/Fears`), not traits.
- **Severity is per survivor and per fear:** Uneasy x0.5 / Distressed x0.75 / Fearful x1 / Panicked x1.5 / Traumatized x2.
- **FearSensor (on every survivor) turns them into Stress:**
  - the first hit, then a per-second amount while it lasts
  - overlapping fears: the strongest counts full, the others at 50%
  - comfort present halves the gain
  - calm for 3 s: stress drains
- **Live** = detected by itself. **Zone** = fires from a Fear Trigger Zone placed in the level, or from a script.
- (watch) = flagged to watch in testing.

### Environmental (15)

| Fear | | Trigger | Stress | Behaviour | Comfort |
|---|---|---|---|---|---|
| **Afraid of Depths** | Live | Water too deep to stand in, diving, being underwater. | 15 + 3/s | Panics in deep water (flails, burns stamina). | A companion holding on to them. |
| **Being Cornered** | Live | Enemies close and the ways out blocked. | 15 + 3/s | Panics: lashes out or tries to break out. | Allies nearby, a weapon in hand. |
| **Claustrophobic** | Live | Tight rooms, vents, crawlspaces, crowds pressing in. | 5 + 2/s | Hesitates at the way in; wants out as stress builds. | Getting out, company, time. |
| **Cold / Deep Snow** | Zone | Freezing cold, deep snow (zone). | 3 + 1/s | Huddles, wants fire. | Fire, shelter. |
| **Darkness** | Live | Standing in the dark (low light where they are). | 3 + 1/s | Hesitates, moves slower, wants a light. | A flashlight, a campfire, any light source; company. |
| **Falling** | Live | Falling / dropping a long way. | 15 once | Panics on landing (flinches, slow to act). | A companion nearby, time. |
| **Fear of Heights** | Live | Climbing ladders, ledges, roofs, looking down a drop. | 10 + 2/s | Freezes at the ladder - won't climb unless calm (Composure 5) or determined (Resolve 6). | A trusted companion nearby, a safety rope, time. |
| **Fog** | Live | Thick fog (scene fog density). | 3 + 1/s | Slows down, stays close to others. | Company, a light. |
| **Hydrophobic** | Live | Wading, swimming, heavy rain. | 5 + 1/s | Avoids going into water; hesitates at crossings. | A companion, getting out of the water. |
| **Nightfall** | Live | Night falling (game clock), and the night itself. | 10 + 0.5/s | Wants to be inside before dark; uneasy all night. | Shelter, light, company. |
| **Open Spaces** (watch) | Live | Wide open ground with no cover or roof nearby. | 3 + 1/s | Hugs cover, moves quickly between shelter. | Cover / shelter nearby, company. |
| **Pyrophobic** | Live | Open flame, burning buildings, fire weapons. | 10 + 1/s | Keeps away from fire; worse with fire weapons. | Distance, water / an extinguisher nearby. |
| **Ruins** (watch) | Live | Ruined / collapsing structures (zone). | 5 + 1/s | Avoids going in, rushes through. | Company, distance. |
| **Storms** | Zone | Thunder, lightning, heavy wind (zone / weather hook - no weather system yet). | 5 + 1/s | Seeks shelter, flinches at thunder. | Shelter, company. |
| **Underground Areas** (watch) | Live | Tunnels, basements, sewers (zone). | 5 + 1/s | Wants to go back up. | Light, company. |

### Infected (9)

| Fear | | Trigger | Stress | Behaviour | Comfort |
|---|---|---|---|---|---|
| **Being Watched** | Live | Hypervigilance: long sight lines with an enemy seen at range, or a story zone. | 5 + 1/s | Keeps scanning, slower to settle. | Company, cover. |
| **Corpses** | Live | Bodies nearby. | 5 + 1/s | Avoids the bodies, won't search them. | Company, distance. |
| **Dead Faces** | Live | Seeing a dead person's face up close. | 10 once | Looks away, hesitates. | Company, time. |
| **Distant Screams** | Live | Screams / deaths heard from far away. | 8 once | Stops and listens. | A companion. |
| **Hordes** | Live | Many infected nearby (8+ within 20 m). | 10 + 2/s | Wants to run; hesitates to engage. | The squad nearby, a barricade between. |
| **Infection** | Live | Being bitten / infected. | 20 once | Panics, checks the wound. | A companion, treatment. |
| **Recently Turned** | Live | Seeing someone who just turned. | 20 once | Freezes, may refuse to fight them. | A companion. |
| **Silence** | Live | Nothing heard for a minute or more (0.5/s, rising to 1/s after a few minutes). | 0 + 0.5/s | Talks, whistles, checks around - can break stealth (makes noise). | A companion, radio contact. |
| **Specific Infected Type** | Live | One kind of infected (set Trigger Param to its type name). | 10 + 2/s | Freezes when it sees that kind. | Allies, a weapon. |

### Social (4)

| Fear | | Trigger | Stress | Behaviour | Comfort |
|---|---|---|---|---|---|
| **Abandonment** | Live | Alone: no friendly survivor within 30 m. | 5 + 1/s | Calls out, goes looking for the others. | A companion nearby, radio contact. |
| **Captivity** | Live | Grabbed / held / pinned. | 15 + 2/s | Panics, struggles. | Rescue. |
| **Crowds** | Live | Many people close (8+ within 6 m). | 3 + 1/s | Moves to the edge of the group. | Space, distance. |
| **Outsiders** | Live | Strangers / other factions (zone / script). | 5 once | Distrusts, keeps distance. | Allies, a weapon. |

### Trigger (PTSD) (12)

| Fear | | Trigger | Stress | Behaviour | Comfort |
|---|---|---|---|---|---|
| **Animals** | Live | Animals close by (within 10 m). | 8 + 1/s | Backs away. | A companion, a weapon. |
| **Children's Voices** | Live | Children's voices (zone / script). | 10 once | Freezes, may go looking. | A companion. |
| **Gunshots** | Live | Gunshots heard (first full, then x0.5 each within 5 s, min 1). | 8 once | Flinches, ducks. | A companion, a weapon. |
| **Hospitals** | Live | Hospitals, clinics (zone). | 5 + 1/s | Avoids going in. | A companion. |
| **Mirrors** | Live | Mirrors, reflections (zone). | 5 once | Looks away. | A companion. |
| **Needles** | Zone | Needles, injections (script). | 10 once | Refuses injections. | A trusted companion. |
| **Phones** | Live | Phones ringing (zone / script). | 8 once | Freezes. | A companion. |
| **Radios** | Live | Radio static / broadcasts (zone / script). | 8 once | Freezes, listens. | A companion. |
| **Sacred Places** | Live | Churches, graveyards, shrines (zone). | 5 + 1/s | Avoids, uneasy inside. | A companion. |
| **Sirens** | Live | Sirens, alarms, loudspeakers (car alarms, speakers). | 15 once | Freezes, flashbacks. | A companion. |
| **Specific Dates** | Live | An anniversary (Trigger Param month-day, e.g. 10-17): 15 at the start of the day, raised all day. | 15 + 0.2/s | Withdrawn all day. | A companion. |
| **Vehicles** | Live | Riding in, or near a moving, vehicle. | 5 + 1/s | Tense, hesitates to get in. | A companion. |
