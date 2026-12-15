# Farm Event: Branches & Outcomes

> The full branch map for the Day 2 visit to Hill's Farm, as Sean laid it out on 2026-12-14. This is the working spec the
> [Flow Charts](../Flow%20Charts.md) are drawn from. The older built prototype is in
> Farm Event Prototype - Implementation Script (not in this repo).
> (Sean + Claude, 2026-12-14.)
>
> Every ending told by an eyewitness: [Lucy's Journal: the Farm Event](Story%20-%20Lucy's%20Journal%20-%20Farm%20Event.md).

## Words used in this doc

| Word | Means |
|---|---|
| **Event** | Something that happens: a sound or an action (circles on the chart). |
| **Choice** | What the player picks. Shown in game as a short label in brackets, like **[Offer comfort]**, not the full line. Sab then says the full line out loud. |
| **Stat changes** | Moral Compass pushes from a choice. **Only choices change Moral Compass.** |
| **Outcome** | Where a branch ends: items, relationships, the farm's state. Outcomes give resources and can change **reputation** (how people who only hear about it judge you), but never Moral Compass. |

Values marked \* are placeholders Claude filled in. Sean to confirm.

---

## Part 1: The approach

**Start: the tree line.** Sab and the follower reach the edge of the woods. Hill's Farm comes into view: a few bags of supplies
beside an empty wagon, no one around.

| Choice | Category | Stat changes | Leads to |
|---|---|---|---|
| [Find the owner] | Bold | +5 Bold\* | Heads for the house → **CRASH** |
| [Grab the bags] | Cautious | +5 Cautious\* | Heads for the bags → **CRASH** |

**Event: CRASH!** A loud crash from the farmhouse. *First chance to change course.*

| Choice | Category | Leads to |
|---|---|---|
| [Investigate] | Bold | **The door swings open** |
| [We should hurry] | Cautious | You grab a sack → **Two shotgun blasts** |

### The Bold path

**Event: the door swings open.** Mr Hill backs out slowly, shotgun aimed at the doorway. Kay rushes out after him in a crying
panic and trips. Sally, their infected granddaughter, comes out slowly behind them, locked on them.

| Choice | Category | Leads to |
|---|---|---|
| [Shoot her] | Bold | **Outcome: Kay lives** |
| [Tell him to shoot] | Cautious | **Outcome: Kay's farewell** |

**Outcome: Kay lives** (the best ending). Kay survives. Mr Hill tearfully admits he couldn't do it and promises that as long as he
is around, they will never go hungry. He gives Sab his old hunting shotgun, fills his pickup with supplies free of charge, and he
and Kay drive you home.

**Outcome: Kay's farewell.** He can't do it. By the time you pull Sally off Kay, it's clear Kay was bitten. She hugs her husband
without a word, takes the shotgun from his hands, lays a hand on Sally's cheek: *"I will see you soon, Angel."* She walks around the
side of the house, looks back once, and a few moments later a single shotgun blast marks her passing. Mr Hill, stoic through his
grief: *"Help yourselves to what you need. I would like some time, if you'd excuse me."* He sits in his rocking chair and stares
across the farm in silence. You and the follower quietly gather supplies and walk home. Next thing you remember is your apartment
door.

### The Cautious path

**Event: two shotgun blasts.** You pick up a sack, and the silence is shattered by two blasts in quick succession (Kay and Sally).
*Last chance to change course.*

| Choice | Category | Leads to |
|---|---|---|
| [Hurry, let's go] | Cautious | Back to the tree line → **Outcome: The thief** |
| [Investigate] | Bold | **Spotted by Mr Hill** (Part 2) |

**Outcome: The thief.** Mr Hill noticed the missing supplies moments before he pressed the shotgun to his own chin. Stealing them
may have saved his life. He vows to track down the thieves, and pours all his guilt and anger into that hunt as he grieves.

---

## Part 2: Spotted by Mr Hill

**Event: spotted.** You've barely gone five steps toward the house when the door bursts open. Mr Hill comes out in a mix of tears,
anger and shock, about to end his own life, and for a moment looks straight through you. Then he snaps out of it: *"You were
here? Didn't you hear us?"*

The four choices escalate in severity.

| # | Choice | Category | Stat changes |
|---|---|---|---|
| 1 | [Accept responsibility] *"Everything happened so fast and I froze. I am truly sorry."* | Kind | +5 Merciful, +5 Honest |
| 2 | [Drop the bag and run] | Cautious | +10 Cautious, +5 Deceitful (dishonorable: running when caught instead of facing it) |
| 3 | [Deflect blame] *"I tried to help. Then I heard the shot, there just wasn't enough time."* | Harsh | +5 Deceitful, +5 Selfish |
| 4 | [Throw the sack and draw] | Bold | +5 Bold |

### 1. Accept responsibility

His anger softens and he lowers the gun: *"I... I should have shot her earlier. But how could I?"*

| Choice | Category | Leads to |
|---|---|---|
| [Offer comfort] *"It was an impossible choice to make. I am sorry for your loss."* | Kind | **Outcome: The oak tree** |
| [Hard truth] (was "Offer advice") *"I fear we will face impossible choices, and if we aren't willing to make them, we won't survive."* | Harsh | Silence. *"Leave me be."* → **Outcome: Left to his grief** |

**Outcome: The oak tree.** Mr Hill nods: *"I need to see them buried."* He turns to the large oak beside the house: his
grandfather planted it as a boy, and he and Kay carved their initials in it almost 50 years ago, before they were ten. *"I think
she would like it there."* Walking away, without looking back: *"Go on now, get back to whoever is waiting on you. You can have the
supplies."*
- The happy memory eases his depression. Give him space; in a few days he'll trade fairly.
- Relationship improves slightly (shared trauma).
- You return with **2 sacks**. Farm production stays at **90%** for years.

**Outcome: Left to his grief** (rolled):
- **25%:** a gunshot as you reach the Vista parking lot. Returning later, you find two shallow graves with small markers by the
  tree, and Mr Hill dead against it. You recover the shotgun → **Take Over Farm**.
- **50%:** severe depression. He buries them, then is barely seen; when he is, he looks like he's barely eaten. Production halts
  until he recovers, and the harvest slowly rots, unwatered and unpicked.
- **25%:** a quicker recovery.

### 2. Drop the bag and run

He fires two shots after you as you run. You can't tell if he meant to kill you or scare you off. As you reach the tree line:
*"If you step on my property again, I'll put a bullet in you!"*

**Outcome: Banned.**
- You return with only the single bag your follower carried into the woods.
- Sab is banned from the farm: no entry, no trade, until relations are restored. Sab thinks: *"I don't think he saw
  [Follower]. I bet he'll trade with them."*
- Sab gains a **negative trait** for fleeing. Not something bland like Cowardice; something like *Runner* (an insult: ran from
  a fight) or *Cracks Under Pressure*. *(Possible add later.)*
- He failed the supply run, so the people back home lose some trust in Sab. How much is decided by the planned **mission report**
  (objective, expected difficulty, resources, casualties, circumstances outside your control), to be designed next.
- Mr Hill's depression (rolled): **25%** extreme, **50%** middle, **25%** lessened.

### 3. Deflect blame

*"You found time to grab my supplies though, didn't you?"* He turns away: *"Take the bag and go. I need to be alone."*

| Choice | Category | Stat changes |
|---|---|---|
| [Apologize and leave] *"I am sorry for your loss."* | Kind | +5 Merciful |
| [Quietly leave] | Cautious | +5 Cautious, +5 Selfish |

**Outcome:** either way, you return with **2 bags**.

### 4. Throw the sack and draw

Everything slows down. You throw the sack toward him with one hand and draw with the other.

**Headshot roll:** 50%, **+5% for each Bold choice Sab has made**.
- **Headshot:** he dies instantly → **Take Over Farm**.
- **Otherwise:** the shot hits his leg. He goes down and his shotgun lands just out of reach. Four choices:

| Choice | Category | Stat changes | Leads to |
|---|---|---|---|
| [Offer help] *"I'm sorry, but you didn't leave me a choice. [Follower], find something to stop the bleeding. Hurry!"* | Kind | +10 Merciful, +5 Honest, +5 Trusting | **Outcome: He limps, but lives** |
| [Claim the farm] *"This was your choice, not mine. From now on you work for us. Now we need to fix that leg."* | Harsh | +10 Selfish\*, +5 Ruthless\* | **Outcome: Hostile farmhand** |
| [Leave him] Sab grabs the bag and walks away. | Harsh | +10 Ruthless, +10 Selfish, +10 Deceitful (dishonorable) | **Outcome: Left to bleed** |
| [End it] | Bold | (see below) | **End it** |

For [Offer help] and [Claim the farm]: Mr Hill shouts that there's a first aid kit in the barn, and the follower comes back with it
and an old rag.

**Outcome: He limps, but lives.** He walks with a limp. He does business with you after a few days and eventually forgives you.
You return with **2 bags**.

**Outcome: Hostile farmhand.** He keeps running the farm, but badly, until relations are restored or people with the skills to
help are found. Three causes, each fixable its own way:
1. **He hates you** and isn't trying his best. *Could improve* if he bonds with others in your group and starts seeing the farm as
   feeding everyone, not just Sab.
2. **He's depressed** and has lost his purpose. *Could improve* through new anchors, or anything that makes him feel things matter.
3. **He's slower** with the limp. *Could improve* with a doctor or an herbal remedy for the pain, or experienced new hands who
   pick up the tasks he missed (or half-did on purpose) before much harm is done.

**Outcome: Left to bleed.** **50%** he dies → **Take Over Farm** (when the body is found). **50%** he survives → **Outcome: Banned**
(the same as running).

### End it

Sab walks over, picks up the shotgun and aims it at him. Mr Hill: *"I should have shot you on sight, you bastard..."*

| Choice | Category | Stat changes | Leads to |
|---|---|---|---|
| [Any last words?] | Bold | — | Mr Hill: *"My wife..."* → choose again (below) |
| [Finish it] *"Maybe. Or maybe you shouldn't have aimed this shotgun at me in the first place. I guess it doesn't really matter anymore, does it?"* | Harsh | +5 Bold, +10 Ruthless, +5 Suspicious, +5 Deceitful | He says *"My wife..."*; you fire before he finishes → **Take Over Farm** |

After [Any last words?]:

| Choice | Category | Stat changes | Leads to |
|---|---|---|---|
| [Promise to bury them] *"I will see them buried, you have my word. Are you ready?"* *"Thank you..."* Sab fires. | Kind | +5 Bold, +5 Merciful, +5 Honest | **Take Over Farm** (the promise is remembered) |
| [Finish it] | Harsh | as above | **Take Over Farm** |

---

## Shared outcome: Take Over Farm

**Reached whenever Mr Hill dies, by any path** (or when you find his body). You claim the farm with no idea how to run it.
Thankfully it's near harvest, so the loss won't really be felt until next growing season, and there are big grain and food
stockpiles on site.

- **Yield:** 80% this season. Next year officially unknown; without help it drops **under 25%** as crops fail and livestock
  isn't cared for properly.
- **Acquire:** 2 tons of stored grain · 5 dairy cows · 2 head of cattle · 30 chickens and 3 roosters · 10 sheep · 8 goats ·
  4 horses.
- **Next day:** a message that searching the house and the on-site restaurant / country store turns up a large stockpile of canned
  and jarred food, plus a lot of perishables that won't last unless power and refrigeration are restored.
- **Important:** you own these supplies, but they aren't safe at the apartment, and there's no practical storage there anyway.
- **Reputation:** people who only hear about it judge you as someone who killed a farmer and took his land. They don't know the
  conversation or the choices that got you there.

The stat changes Sean first listed here (+10 Bold, +10 Selfish, +10 Ruthless, +10 Suspicious, and toward Deceitful) now live on
the choices that lead here instead, so a kept promise or his suicide doesn't make Sab more Ruthless.

---

## After the event

Actions outside the event change stats too:

- **Burying the bodies** pushes toward **Honest** (honorable), even if you never promised to; it's the right thing to do.
- **Other ways to dispose of a body** (it has to be done for health reasons). If you **promised** to bury them, any of these
  instead gives **+20 Deceitful and +20 Ruthless**, in place of the normal effect:
  - **Burning:** quickest but disrespectful. +5 Ruthless.
  - **Feeding them to the pigs** (map-specific): +10 Ruthless; +30 if they aren't already dead.
  - **Other map-specific options**, like an alligator: +10 Ruthless; +30 if they aren't already dead.
- **Acts of compassion** rebuild the relationship, slowly at first:
  - Visiting Kay's and Sally's graves.
  - Leaving small trinkets at the graves.
  - Visiting and talking to Mr Hill.
  - Bringing a prepared plate of food, or leaving a note of condolence at the door if he doesn't answer.

There's lots more to explore here for other events like this.

---

## Moral Compass changes from this event

The Moral Compass is now **six scales**, the more negative end on the left (locked 2026-12-14):

| Scale | Covers |
|---|---|
| Cautious – Bold | Taking risks or avoiding them |
| Ruthless – Merciful | What you do to people at your mercy |
| Selfish – Selfless | Who you put first |
| Suspicious – Trusting | How readily you believe and rely on others |
| Deceitful – Honest | Lying, keeping or breaking your word, and honorable vs dishonorable conduct (running when caught, leaving a wounded man) |
| Cold – Compassionate | The tone and intent of what you say (Cold / Blunt ↔ Understanding / Empathetic) |

**Short choice labels.** In conversation, the boxes under the message show a short label like **[Offer condolences]** or **[Answer
bluntly]**, not the full line, and Sab says the full line out loud, so the player doesn't read it twice. Each label carries a hidden
intent that tells the Moral Compass and other systems what the reply meant.

**Choice colours on the charts:** Red = Bold, Yellow = Cautious, Green = Kind (Merciful, Honest, Compassionate), Purple = Harsh
(Ruthless, Selfish, Deceitful, Cold).

## Open questions

1. Placeholder values (\*) on the first choice and [Claim the farm].
2. The mission report: how trust changes when a run fails or succeeds.
