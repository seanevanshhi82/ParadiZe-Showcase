# Living Wilderness - sound as a warning system

**Built:** wildlife calm, life sounds fading, survivors noticing the silence (and false alarms, and relief), infected sound tiers, ringing ears and Tinnitus. **Still to come:** the sound files themselves, the farm rooster, animals as warnings, dog training. **Order of awareness:** wildlife reacts → silence → survivor suspicion → visual → threat.
The world warns you before the infected do, but only if you are listening.

## 1. Ambient life vs. world sounds
| Layer | Examples | Near infected | After a gunshot |
|---|---|---|---|
| **Life** | birds (day), insects / frogs (night), roosters (sunrise, farms) | fades out | silent, then returns gradually |
| **World** | wind, water, rain, creaking trees | unchanged | unchanged |

- Built on the existing `AmbientZone` (tracks get a **Life** tick box). Life tracks fade with the local **Wildlife Calm** (0 = silent, 1 = normal).
- `WildlifeCalm` (new, one per scene, auto-added): for any point, calm = lowest of
  - infected nearby (fresh infected scare wildlife within ~35 m, old shamblers within ~20 m; dormant ones less),
  - recent loud noises (a gunshot silences ~80 m for 60-120 s, an explosion more; a yell or car alarm less),
  - each then recovers at a set speed (birds come back one by one).
- Roosters: a sunrise AmbientZone track around farms (05:30-06:00, about 30 minutes), as a Life track, so a farm full of infected has no rooster.
- **No sound files exist yet** (no birds, insects, roosters, gunshots, screams). Every slot is an empty clip list, and the logic runs anyway (captions and debug readouts), so it can be tested before audio arrives.

## 2. Survivors notice the silence
- Survivors (FearSensor) don't react the instant it goes quiet: there is a **notice delay** (Awareness-based, 4-12 s; Sharp Hearing shorter).
- After noticing, **Silence** stress applies (the locked fear: 0.5/s at first, 1/s after several minutes; talks, whistles, checks around, can break stealth).
- **Nervous / jumpy survivors raise false alarms**: a short "Did you hear that?" with no threat; the stress is real, but it doesn't spread.
- **Nature returning is a comfort**: when calm comes back above 0.7 after a silence, a small relief (stress down) and a bark ("Birds are back.").

## 3. Infected react to sounds in tiers
| Tier | Reaction | Typical sounds |
|---|---|---|
| 0 | ignore | ambient, wind, water, distant footsteps |
| 1 | glance (head turns) | animal, voices far off, rock impact far |
| 2 | investigate a few steps | footsteps close, a door, a rock impact, a whistle |
| 3 | walk over to it | yell, fire, a vehicle, car alarm, speaker |
| 4 | run to it and alert others | **gunshot, scream, screamer, explosion, fireworks** |

- Tier = sound kind's base tier, lowered by distance (past half the hearing range: -1 tier).
- **Fresh infected** (recently turned): +1 tier for human sounds (voices, yells, screams); quick to run.
- **Old shamblers**: -1 tier except tier 4; slow to commit; often only glance.
- Tier 4 calls a tier-3 alert onto infected within 15 m of the runner (the "domino").
- Hooks into the existing `Noise.Heard` / `InfectedAwareness` alert, so all current code keeps working. The tier picks the *behaviour*, and the alert meter still decides how alert they get.

## 4. Animals as warnings (later)
Crows lift off and caw, deer bolt, rabbits freeze then scatter, and dogs growl or bark. Each is a visible or audible warning before you see the infected.
**Dog training** later via the time skip (sit / quiet / alert-only). An untrained dog barks, which is a tier-3 sound.

## 5. Ears: ringing and Tinnitus
- **Ringing ears (everyone)**: firing or being near a gunshot within ~6 m (unsuppressed) gives 5-10 s of muffled world (low-pass on the mixer, an `EarRinging` slot for the ring). Hearing-based awareness is reduced while ringing.
- **Tinnitus** (a Condition trait): a permanent soft ring, a small Awareness penalty for hearing-based checks, and longer silence-notice delays. Can be caused by repeated ringing (a counter on the survivor).
- **Ear protection** (later item): no ringing, but you also hear the world less (the trade-off). **Comms headsets** later give protection plus radio.

## Build list (this pass)
1. `WildlifeCalm` (scene) plus AmbientZone **Life** tracks fading by calm; gunshots / explosions quiet wildlife; infected proximity quiets it (fresh vs. old).
2. Silence notice delay, false alarms (Nervous / Jumpy) and the nature-returns comfort in FearSensor.
3. `SoundTier` table plus infected reactions (glance / steps / walk / run plus alert), fresh vs. old shambler.
4. `EarRinging` on survivors (5-10 s near gunfire) plus the **Tinnitus** Condition trait.
5. Sunrise rooster tracks on the farm zones in Hills Farm.
6. All auto-wired in FullSetupSurvivor (EarRinging) and a scene step (WildlifeCalm plus AmbientZones), with clip slots left empty.
