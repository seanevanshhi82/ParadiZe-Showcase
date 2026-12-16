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

*(More to come.)*

---

## Notes and proposals

- **Ties to existing systems:** this is the outbreak version of the off-screen group simulation already planned in [Emergent Factions & Grudges](Design%20-%20Emergent%20Factions%20%26%20Grudges.md), where groups choose destinations and encounters only happen when choices overlap. The groups that form here are the seeds of emergent factions.
- **(proposal) Show the math.** A short worked example would make the claim concrete, for example: if 10 systems each had only 5 possible outcomes, that's 5^10, about **9.7 million** combinations. The real numbers are far larger once each of the 4,000 survivors is counted.
- **(proposal) A survivor's Phase 1 record becomes their story.** The same eight statistics could later feed flashbacks and dialogue: a survivor who was turned away remembers it, and may hold a grudge against the group that did it.
- **(proposal) Cheap to run.** Because Phase 1 survivors are light (name, basic stats, a few traits), the scramble can run as simple off-screen math, not full characters walking around, so 4,000 survivors cost little. Characters only get fully built when they matter.
- **(proposal) Keep a seed.** Recording the random seed for each game would allow a player to share or replay a specific world, and would make bugs reproducible.
