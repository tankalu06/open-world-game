# The Last Wall: overnight build test checklist (5 Dec)

Everything compiles with zero errors. The game couldn't run live overnight (the Mac's screen was asleep),
so these need your eyes and hands. Press Play in Unity, then go through the list.
Note anything that feels off and tell Claude.

Backups: ClaudeBackups/ (scripts before each step, plus TitanGame-M3-overnight-*.zip)

## 1. The Outer Ward (new district)
- [ ] Timber houses, shanties, mud lanes, laundry lines, chimney smoke, market square with a bell tower
- [ ] 60 m pale-stone Ringwall with scaffolding on patched sections; the Sunder Bulwark cliff to the north
- [ ] Watchtowers (20-32 m) are good hook points; resupply crates sit on tower decks and warehouse roofs
- [ ] Performance OK? (about 2,600 objects). Tell me the FPS shown top-left

## 2. Looks: press V to switch style
- [ ] Bold Cel: thick clean outlines, strong contrast, bright highlights
- [ ] Gritty Hatch: rough lines, cross-hatched shadows, muted and grainy
- [ ] Which do you prefer? Anything too strong or too weak?

## 3. Titans: every one unique
- [ ] Different sizes, builds, heads, hair, eyes, mouths and teeth, skin marks
- [ ] Expressions: Grinner, Mourner, Blank, Child-face, Elder, Startled
- [ ] Quirks: slow blink, twitch, head tilt, sway, limp, knuckle-drag, crawl, humming or giggling
- [ ] Types: Wanderer (normal), Erratic (twitchy and fast), Brute (13-15 m, hits hard)
- [ ] Without playing: Titan Game menu > Preview Titan Line-up, then Frame Next Titan Face

## 4. Titan AI
- [ ] Wanders; "?" when it hears you (gas boost and hooks are loud); "!" and a roar when it sees you
- [ ] Swipe, grab, stomp, body-slam (it lies on the ground afterwards: nape exposed!)
- [ ] Walks through and crushes low houses
- [ ] Cuts: one leg = limp, both = kneel, arm = can't grab with it, eyes = hunts by sound
- [ ] Slower and sluggish at night

## 5. Being grabbed (Blood & Gore ON by default)
- [ ] Camera swings to a close-up of its face; mash F / right-click to cut free (it loses the hand)
- [ ] Fail: jaw bites, blood, chewing, then cut to black, "DEVOURED", mission over
- [ ] Gore toggle: GameFeel object > Blood And Gore (in Play mode)

## 6. Combat feel
- [ ] Screen shake (footsteps, stomps, hits), kill slow-mo, blood sprays and splats that steam away
- [ ] Glowing steaming wounds on cut limbs
- [ ] Sounds: hooks, gas hiss, slashes, cuts, footsteps, roars, wind with height and speed, distant bell

## 7. Mission
- [ ] "Ashmarch: Clear the District": kill 8 titans, 3 lives; R to retry on the end screen

## 8. Day/night
- [ ] Starts at golden late afternoon (16:30); press N to skip 3 hours; windows light up at night

## 9. Your character
- [ ] Hookwarden recruit: charcoal coat, crimson cloak that streams out with speed
- [ ] Running, swinging and slash poses

## 10. M4 groundwork (new)
- [ ] Mission select on Play: [1] Clear the District, [2] Hold the Line (survive 4 min), [3] Night Hunt (starts 22:00). Enter = 1
- [ ] Commander Ilse Marrow's briefing appears at the bottom at mission start
- [ ] End screen: rank (S/A/B/C), cut breakdown, salvage earned, new best time
- [ ] Upgrade shop on the end screen: keys 1-5 (gas, blades, cables, winch, thrusters). Applies next mission
- [ ] Progress is saved between sessions (salvage, best ranks and times, upgrades)

## Known limits / next steps
- Graphics are still procedural shapes with toon shading. Real anime models (VRoid characters, Blender titans) are the big next art step
- No live overnight playtest was possible: expect some tuning (AI distances, slam frequency, crush sizes, style strength)
- Next on the brief: story cutscenes/dialogue system, save slots and menus (rest of M4), then M5 Primal Titans
