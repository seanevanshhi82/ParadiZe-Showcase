# Replayability: How Every Playthrough Differs

The game claims that no two playthroughs are alike. This page sets out **how** that is achieved, so the claim isn't just talk.

## The core method: stacked variables

Many systems each carry their own variables. Each system alone has a modest number of outcomes, but they **multiply** together. With enough systems layered on top of each other, the number of possible combinations becomes so large that seeing the exact same world twice would be extremely rare.

---

## Phase 1: The outbreak (the world sorts itself)

### Step 1: Light randomization at game start
At the start of each game, **nearly every character** gets a layer of **limited randomization** and is run through the setup. It's limited on purpose: characters stay recognizably themselves, but the details shift.

### Step 2: The off-screen scramble
While you live through the outbreak as your starting character, the rest of the world plays out **off-screen**:

- About **4,000 survivors** and **500 infected** are placed at different starting points, in different randomized scenarios.
- Each survivor's main goal is simple: **reach safety and survive.**
- At this stage survivors are kept light: a **name**, the most **basic randomized stats**, and a few **traits** that decide behavior under pressure, such as how likely they are to:
  - help, fight or flee;
  - defend others or abandon them;
  - betray or help.

### What "safety" means
Safety is a **combined score** built from many factors. For example:

- how many infected are nearby, and how close;
- how many other survivors are nearby;
- **indoors or outdoors** (indoors counts as safer);
- whether any infected or other survivors **know where they are**.

### The base behavior
Put simply, survivors:
1. **avoid the infected** unless forced to fight;
2. try to **join other survivors** in a **secure position**.

Anyone caught by the infected **becomes infected**, and that randomly generated character is **removed from the world**.

The result: survivors **naturally form into different groups at different locations**, made of a different mix and number of people every game.

### Safehouses and routes
- Every possible **safehouse** gets scores that combine into **how safe it is**.
- **Outdoor areas** get a similar score for **how dangerous they are to cross**.
- Together these decide the **routes** survivors take, and so **where groups form** and **who ends up in them**.

### Local resources
Each group gets a **randomized amount of resources and tools** it can draw from in its immediate area. Two groups in similar buildings can end up in very different situations depending on what's on hand.

---

### Phase 1 complete: each survivor's record
All through Phase 1, every survivor keeps track of a few statistics that add up to a **score**:

1. **Did they lose anyone they cared for?** Mostly for survivors who start as families or similar groups; it also shows how many of the group made it.
2. **How many deaths did they witness?**
3. **Were they forced to kill any infected themselves?**
4. **Did they get help?**
5. **Did they help anyone?**
6. **Were they turned away?**
7. **Did they take big risks, or play it safe?**
8. **Did people follow them, or did they follow someone?**

...and more.

These values help **set each survivor's Moral Compass, outlook and some of their traits**. *(Still being worked out.)*

---

> **Status: a first working version of Phase 1 exists.** It builds the world from a seed and runs the first days hour by hour: 200 survivors and 600 infected in the Lowcountry, until about half are left (day 4 or 5). It forms the groups and turns each survivor's record into starting Moral Compass, outlook and trait nudges. Only about a hundred people are worked out this early; the rest of the world's people are made later, closer to when the player meets them, with more history behind them. Every number is still a first pass to tune. Not yet hooked into game start.

## Phase 2: Factions take shape... or don't

Groups of survivors now get new goals on top of "find safety and survive". They have **three basic needs**:

- **Food**
- **Fresh water**
- **Defense**, of two types:
  - **Passive:** walls and obstacles.
  - **Active:** weapons.

Each group takes stock of the resources it can draw on, then works out **how much it needs based on its population**. Sources come in two kinds:

- **Short term:** supplies on hand (food in the pantry), stockpiles at nearby stores or houses to loot, and sending out search parties.
- **Long term:** fishing, farming and trapping.
- **Water:** water already collected, plus water sources (see the water sources discussed in [Food & Survival Resources](Design%20-%20Food%20%26%20Survival%20Resources.md)).
- **Anything else useful** in the area they can draw supplies from.

Then they compare their **Defense score** against the **known threats**. Defense has many layers, and some leave **weak points a clever enemy could exploit**.

### Morale, surplus and deficit
**How well the three needs are met sets the group's Morale.** It also shows whether they can supply themselves, and what **surplus or deficit** they have. That is what sets their **goals**.

### Ways to get what they need
Groups have many options, including:

1. **Trade:** needs a surplus or other goods to offer, and someone to trade with. Some well-off survivors may help.
2. **Scavenging:** weapons are strongly recommended but may be scarce. Sending people and weapons out **lowers the safehouse's score until they return**.
3. **Theft and raiding:** how well it works depends on the raiders' weapons and tactics against the defenders' own.

...and more.

### Range
Each group has a **range** it can search for supplies.
- Range grows with **fuel supply and transport**.
- Long trips can still be made **on foot**, with no fuel, but with **more risk and time**.

### Relations between groups
- **Successful trade and friendly contact raise relations.** Theft and raids breed resentment.
- **Morale affects relations too.** A **starving** group may start to see everyone else as a threat eating food that could have been theirs. Two groups whose needs are met have **less reason to find things to fight over**.

### Planning and voting
Members of each group **discuss how to reach their goals** and put forward different plans. Each plan is judged on:
- how likely it is to **succeed**;
- how **risky** it is;
- **what they're willing to do** to reach the goal;
- how **desperate** the need is.

**The more desperate they are, the more lines they may cross.** Some people struggle to cross certain lines because of their Moral Compass, but **desperate need can force people to act outside it. Each time they do, it gets easier.**

> **Designer's note:** Don't think of it as "he's a good, honest man who hates violence and would never harm an innocent person." Ask instead: that same good man is watching his child slowly starve, and you have food you won't share. What is he capable of then? Just about anything. That one act doesn't instantly make him violent or evil. But being forced to do it **one too many times** can change his core principles. The real question is: **when the hard times are over, does he keep acting that way when he doesn't have to?** The answer shows what his true nature always was, deep down.

**Each survivor weighs each plan** (its chance of success against their own desperation and morals) and **approves or rejects it. That is their vote.**

If the group picks a plan someone voted against, that person decides whether to **accept the result or leave the group**.

This voting is part of what decides **who leads the group**, and the **agenda and methods** that leader uses.

### Who really decides: honesty and influence
- **Public vote vs private action.** Where someone sits on the **Deceitful–Honest** scale decides whether their public vote matches what they actually do. A deceitful member can agree out loud and then secretly take extra food, which is a natural source of betrayals.
- **Not every vote counts the same.** A member's **Influence** stat weighs their vote and sways others. Influence can come from opposite ends:
  - an **imposing presence** that intimidates people into going along;
  - the ability to **inspire or convince** with words.

  Two different routes to the same effect, like the rest of the game. This is how a strong personality, or a Jason, can end up running a group without winning it fairly. *(Influence already exists as one of the 13 stats, "will others follow me?", so this extends it rather than adding a new one.)*

### Breaking the cycle of war
Starving groups raid, raids breed resentment, resentment brings more raids. Left alone, every world would end with everyone at war, which would hurt replayability. These things break the cycle:

- **People inside each group look for a way out.** Two groups stuck in constant war will have members looking for options.
- **A change of leader,** by force or peacefully, gives the other side an excuse to **de-escalate without losing face**, because the new leader vows to change things.
- **The infected keep everyone busy.** The same fear that keeps the regions at peace in 2051 is even stronger in the early days. People are confused and scared, and some think the human race is already doomed. They don't yet have 25 years of experience in tricking, distracting, rerouting and trapping hordes.
- **Not every raid ends in a wipe-out,** or even a death.
- **Not every loss means war,** especially when nobody died, or when both sides lost people and decide that makes things even.
- **Food is easy early on.** People left full pantries when they locked up to evacuate, expecting to return within a week. Grocery stores and gas stations aren't picked bare yet.
- **Cruelty takes time to grow.** Even the bad people of the early days are far less brazen and ruthless than they become years later. Nobody goes from a suit and tie at work one day to scrap-metal armor and a necklace of infected ears the next.
- **So early war is rare.** Desperate people see little point in dodging hordes to fight a group that's barely surviving itself. It's far more likely they **join forces**, or that **half the group leaves** to find another group. Maybe they make it, maybe they die, but the group of 10 that's now 5 needs half the food, and its luck may start to turn.

*(More ideas to come.)*

### Leadership: why it usually starts with one person
When there's no clear choice or agreement, a group may decide **a single leader isn't the answer**. At the end of the day that's a dictatorship.

**Designer's note:** in the **most dangerous times**, a decent leader who **acts quickly with a clear plan**, even a flawed one where some parts fail, is often far better than a council of the ten best leaders in history who miss chances and lose the initiative while they weigh every point of view. You don't send an army into battle with two commanders who confer before every order. The ranking officer is given an overall strategy and goal, then gives orders to those below him, making small tactical changes to carry out the original orders. It's a clear, straight line that gets things done without getting stuck second-guessing. **Once things are stable** and danger isn't immediate, other forms of leadership are usually better.

So groups **often start with a single leader in charge**, which lasts until either:
- **things stabilize and slow down**, or
- the leader makes **one mistake too many, or one big one** that people can't forgive.

### Forms of leadership
These can and do **change as the group grows**.

1. **Dictatorship**
   - **What he says goes**, no questions asked.
   - **Listens to advice if time allows**, but once he makes the final call, the discussion is over.
   - **One ruler plus a 3-person elected council** that can overrule a decision with a **unanimous** vote.
   - **One ruler sets the agenda**, and a small council carries out his orders.
2. **Co-leaders**
   - **A:** two people with **different views**. Both must agree; if they don't, a **public vote** or a **council** settles it.
   - **B:** two rulers. One handles **long-term strategy**, the other **day-to-day rule**.
3. **Triad**
   - **Three leaders with defined roles**, each the final word in their area: **Security**, **Community**, and **Logistics & Resources**.
   - **Voting triad:** three people vote on each issue and **2 votes carry**. They can be **elected, selected or appointed**.
4. **Single ruler plus the people:** one ruler handles day-to-day issues. **Major issues** go to a **public vote** or a **randomly selected jury**.
5. **Elected council:** an **odd number** of members, majority rule.
6. **Representative council:** each member is elected to fill **a specific role**, but can be **overruled by a majority** of the other members.
7. **War leader** *(optional)*: in wartime a council can choose one leader with **absolute power until the war ends**, when power returns to the council.

### Forms of security
Some of these are only practical for a large group, but they're all options.

1. **Town watch:** everyone takes turns on guard. Fair, but not the best use of everyone's skills.
2. **Militia:** mainly a defense force of volunteers, or people called up from their regular jobs. Training varies widely.
3. **Elected sheriff:** can **deputize** people to handle security and enforce laws. Only as good as the sheriff.
4. **Trained local security:** highly trained and organized, drawn from the local population. Effective but **expensive**: they eat resources and take workers away from other jobs.
5. **Ranger corps:** patrols **outside the walls** and spots threats at the borders, on patrols that often last **days or weeks**.
6. **Outside security:** like mercenaries, but **not paid as well**. Quality depends on **who trained them**.
7. **Mercenaries:** highly trained ex-soldiers, **loyal as long as you can pay**.
8. **A hired biker or road gang:** can be effective, but they're dangerous and **may not want to leave**. They can easily become **worse than the problem you hired them for**, and start **acting like they own the town**. This matches the Ridgeland prison bikers, who by 2051 may be working as hired security.

**These are faction-level options.** Once Hilton Head becomes a settlement that many factions call home, **each faction brings its own force** to bear against threats to the whole settlement.

### Tabled: credit and blame
*(Set aside for now; it needs more work.)* The idea is to track **who or what people credit or blame for big events**. For example: the camp wakes to find the food stockpile broken into. Whose fault is it? The leader's? The guard who was watching outward instead of in?

### How these become variables
Each group's **leadership form** and **security form** comes out of the Phase 2 vote, based on its members' Moral Compass, Influence and how much danger they're in. A frightened group picks a dictator; a stable one drifts toward a council. Those changes **over time** give each playthrough a different political history, and each one leaves its own **weak points**: a dictator who can be toppled by one big mistake, a council too slow in a crisis, mercenaries who leave when the pay stops.

---

## Hunger and thirst: a slow decline, not a quick death

**The problem:** in most survival games people starve or die of thirst in minutes. Even allowing for sped-up game time, that's very unrealistic. A person can take **two to three months** to die of starvation, and around **two to three days without water**, depending on how much they sweat. In this game, **death by starvation or thirst should be almost impossible.** Hunger should be a long decline with real stakes, not a timer and not just an annoyance.

### Everyone's appetite is different
Some people eat once a day; others aren't happy without three meals. Each person has their **own expected meals**, and only those count as missed. Being unhappy about a missed meal **doesn't mean losing health.**

**No health-point loss at all.** Hunger and thirst never take HP directly. Their damage comes through **stamina and exhaustion** and a **weaker immune system**. A starving person who dies is killed by sickness, cold or heat they could no longer fight off, not by a hunger bar ticking down their health.

### The hunger scale (100 = can't eat another bite, 0 = dead)

| Hunger | How it feels |
|---|---|
| 90–100 | Stuffed. |
| 80–90 | Comfortable. Would probably turn food down. |
| 70–80 | A slight feeling of hunger, barely noticeable. |
| 60–70 | Notices they want to eat. |
| 50–60 | First negative effects, mild. One randomly picked effect: slight headache, rumbling stomach, slower stamina regen or more stamina used running, or slightly moody. |
| 40–50 | Constantly thinking about food, worse at most tasks. Up to **2** effects at once, **twice as severe**. |
| 30–40 | Trouble sleeping, wakes tired and sluggish. Up to **3** effects, more severe. |
| 20–30 | Weaker immune system, more likely to get sick. All the effects can come and go, more severe. Less resistance to heat and cold, which also ties into sickness. |
| 20 and below | **The danger zone.** Less and less able to do anything; even moving hurts. Mostly bedridden, slowly wasting away until sickness or death takes them over roughly **another month**. |

### How fast it drops
- About **−10 for each expected meal missed**, down to 50. Someone who eats three meals a day starts near 90 after breakfast, is around 80 by lunch and 70 by dinner. Skip dinner and they wake up hungry, but still only around 60.
- **Below 50 the drop slows to a crawl,** but the **effects speed up**.

### Recovery from starvation
- A starving person **can't just be handed a pile of food** to recover instantly. In real life that's dangerous, and recovery can take months.
- **In game, after reaching the danger zone:** max stamina and stamina regen are **halved**, and recovery takes **about two weeks**:
  - **Week 1:** resting; sleeps more.
  - **After week 1:** can move and work again but tires easily.
  - **End of week 2:** about **90%** of previous max stamina.
  - **The last 10%** returns over **one more in-game week**.
- **The hungrier you are, the more each bite helps.** After going without for so long, scraps feel like a feast.

### Thirst
- Works like hunger, but the effects are **dizziness, loss of focus and lower stamina**.
- Recovery is **nearly instant, with no long-term effects**.
- In the Lowcountry, where the game starts, **water is easy to find**, so people should never get this far, even off-screen, unless they're **trapped** with no way out to get water.

### People are resourceful
Off-screen, people find their own ways to stay out of the danger zone, and **the game doesn't need to explain how**. Someone hungry enough will eat bugs, a rat, a lizard, a snake: whatever they find.

### Compared with the current code
*(Note.)* The current survivor hunger (Formulas and Percentages, section 11) already has some of this: drain slows near empty, personal meal times, and appetite per person. But it differs in three ways:
- it drains **by the hour** instead of **by missed meals**;
- **health starts dropping after 3 days** at 0 food and 2 days at 0 water. This design removes HP loss from hunger and thirst entirely;
- there's **no starvation recovery period**.

These are changes for the code later.

---

## Signature factions always appear, in a new form

Some faction ideas are too good to lose to a random roll. So many factions get **several alternate versions**:
- each version **keeps the core of the idea**;
- but has **different names, goals and alignments**, and other variables tweaked enough to feel new.

**Example:** the **floating river city** is too good to lose. If chance removes the May River flotilla, a **different version of a floating river city** appears instead, with its own goals and alignment.

So the idea is always in the world, but **who fills that role** changes each game.

---

## End of Phase 2: where things stand

**Characters:** by now each character has **a lot of experiences** to draw on, which fleshes them out and makes them unique.

**Factions:** more established.
- **People who wanted to leave have mostly left,** and some have joined other groups. That sets up **twists later on**.
  - *Example:* Kathy is kicked out of her group, or leaves. Years later her old faction threatens her new one, with no idea she's there. She gives her new boss their base location, and he sends a secret force around to take their base and force a surrender.
- **Leaders have emerged** or been chosen.
- Groups have **assessed their situation** and **made plans** as best they can.
- The last piece: each **settlement's doctrines** (how it lives and defends its home) and each **faction's strategy** (how it fights). Those are on their own page: [Settlement Doctrines & Faction Strategies](Design%20-%20Faction%20Doctrines.md).

> **Status: a first working version of Phase 2 exists.** It runs straight after Phase 1, one day at a time for about three months: food and water, the infected, plans and votes, people walking out, groups hiding from each other, leaders rising and falling. At the end, signature factions are filled (by the original or a new version) and every faction picks its strategy, with an experience level earned from the fights it actually saw. Seasons matter: rain, the sun on the stills, fishing and gardens follow the time of year. Settlement doctrines come later, once settlements exist.

*(More to come.)*

---

## Notes

- **Ties to existing systems:** this is the outbreak version of the off-screen group simulation already planned in [Emergent Factions & Grudges](Design%20-%20Emergent%20Factions%20%26%20Grudges.md), where groups choose destinations and encounters only happen when choices overlap. The groups that form here are the seeds of emergent factions.
- **Show the math.** A short worked example makes the claim concrete: if 10 systems each had only 5 possible outcomes, that's 5^10, about **9.7 million** combinations. The real numbers are far larger once each of the 4,000 survivors is counted.
- **A survivor's Phase 1 record becomes their story.** The same eight statistics later feed flashbacks and dialogue: a survivor who was turned away remembers it, and may hold a grudge against the group that did it.
- **Cheap to run.** Phase 1 survivors are light (name, basic stats, a few traits), so the scramble runs as simple off-screen math, not full characters walking around. Characters only get fully built when they matter.
- **Keep a seed.** Recording the random seed for each game lets a player share or replay a specific world, and makes bugs reproducible.
