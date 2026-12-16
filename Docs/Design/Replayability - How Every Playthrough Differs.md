# Replayability: How Every Playthrough Differs

*Started 2026-12-15 from Sean's notes. Sean's own plans are written as his; anything marked **(proposal)** is Claude's suggestion, not yet agreed.*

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

> **Sean's take:** Don't think of it as "he's a good, honest man who hates violence and would never harm an innocent person." Ask instead: that same good man is watching his child slowly starve, and you have food you won't share. What is he capable of then? Just about anything. That one act doesn't instantly make him violent or evil. But being forced to do it **one too many times** can change his core principles. The real question is: **when the hard times are over, does he keep acting that way when he doesn't have to?** The answer shows what his true nature always was, deep down.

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

*(Sean: more ideas to add here.)*

---

## Hunger and thirst: a slow decline, not a quick death

**The problem:** in most survival games people starve or die of thirst in minutes. Even allowing for sped-up game time, that's very unrealistic. A person can take **two to three months** to die of starvation, and around **two to three days without water**, depending on how much they sweat. In this game, **death by starvation or thirst should be almost impossible.** Hunger should be a long decline with real stakes, not a timer and not just an annoyance.

### Everyone's appetite is different
Some people eat once a day; others aren't happy without three meals. Each person has their **own expected meals**, and only those count as missed. Being unhappy about a missed meal **doesn't mean losing health.**

**No health-point loss at all (Sean, confirmed).** Hunger and thirst never take HP directly. Their damage comes through **stamina and exhaustion** and a **weaker immune system**. A starving person who dies is killed by sickness, cold or heat they could no longer fight off, not by a hunger bar ticking down their health.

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
*(Claude's note.)* The current survivor hunger (Formulas and Percentages, section 11) already has some of this: drain slows near empty, personal meal times, and appetite per person. But it differs in three ways:
- it drains **by the hour** instead of **by missed meals**;
- **health starts dropping after 3 days** at 0 food and 2 days at 0 water. This design removes HP loss from hunger and thirst entirely;
- there's **no starvation recovery period**.

These are changes for the code later.

---

## Signature factions always appear, in a new form

Some of Sean's faction ideas are too good to lose to a random roll. So many factions get **several alternate versions**:
- each version **keeps the core of the idea**;
- but has **different names, goals and alignments**, and other variables tweaked enough to feel new.

**Example:** the **floating river city** is too good to lose. If chance removes the May River flotilla, a **different version of a floating river city** appears instead, with its own goals and alignment.

So the idea is always in the world, but **who fills that role** changes each game.

*(More to come.)*

---

## Notes and proposals

- **Ties to existing systems:** this is the outbreak version of the off-screen group simulation already planned in [Emergent Factions & Grudges](Design%20-%20Emergent%20Factions%20%26%20Grudges.md), where groups choose destinations and encounters only happen when choices overlap. The groups that form here are the seeds of emergent factions.
- **(proposal) Show the math.** A short worked example would make the claim concrete, for example: if 10 systems each had only 5 possible outcomes, that's 5^10, about **9.7 million** combinations. The real numbers are far larger once each of the 4,000 survivors is counted.
- **(proposal) A survivor's Phase 1 record becomes their story.** The same eight statistics could later feed flashbacks and dialogue: a survivor who was turned away remembers it, and may hold a grudge against the group that did it.
- **(proposal) Cheap to run.** Because Phase 1 survivors are light (name, basic stats, a few traits), the scramble can run as simple off-screen math, not full characters walking around, so 4,000 survivors cost little. Characters only get fully built when they matter.
- **(proposal) Keep a seed.** Recording the random seed for each game would allow a player to share or replay a specific world, and would make bugs reproducible.
