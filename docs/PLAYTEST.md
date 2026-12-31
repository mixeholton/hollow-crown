# Playing Hollow Crown on your own computer

## Start

Double-click **`play.cmd`** in this folder's root. The first time, and after every change, it builds the game first (two to
four minutes; close Unity if this project is open in it). Then you **choose your Claimant**: all sixty-three stand there by role. Type and the bar at
the top left searches (a name, "healer", "giant"), or click what to sort and ask by over the pictures; one to three squares on a picture say how hard they are.
Click one to read what only they do, what an enemy does about it, and what their four abilities are; the large button
starts the match with them, and bots (easy ones; beside the button it says how strong they are, and **`play-hard.cmd`** has hard ones), drawn from all of them, take the other nine seats.

| In a terminal in the root | What it does |
|---|---|
| `play.cmd` | choose in the game, whole screen, easy bots |
| `play.cmd --two` | two windows, one on each side; you choose in both before the match begins |
| `play.cmd vesper` | straight into the match as her, without choosing; the other nine are then always the same |
| `play.cmd ilse` | another Claimant: brakka, mordaunt, vesper, ilse, sorrel (one side); grael, kesh, quill, rook, wren (the other). Your own side is always blue |
| `play.cmd nell` | any of the sixty-three, by first name: the list is below. Who is not in the standard ten takes the seat of their role |
| `play-hard.cmd` | the same as a double-click on `play.cmd`, but with hard bots on both sides |
| `play.cmd --bots medium` | better bots: `easy`, `medium`, `hard` |
| `play.cmd vesper quill` | two windows, one in each seat; you steer the one in front |
| `play.cmd --practice` | alone against dummies, to try somebody: any level, gold and no cooldowns for the asking. `play.cmd --practice vesper` goes straight in |
| `play.cmd --learn` | the tutorial, for somebody who has never played: eight lessons, one after the other |
| `play.cmd --lobby` | the start page: open a match of your own (it gets a five-letter code), or join one by its code. The server is on this computer, so only windows here can join until there is one on the internet |
| `play.cmd --lobby --two` | the same with two windows: open a match in one, click its code to copy it, paste it in the other with Ctrl+V |
| `play.cmd --alone` | the game as somebody gets it who has nothing else: the start page, with matches against bots, practice and the tutorial on the server it brings along |
| `play.cmd --film` | look at the newest match again that was played here with `play.cmd` |
| `play.cmd --set Colours=1` | with this setting in place of your own, by its name in `settings.txt`; the choices count from 0. Also with any of the above |
| `play.cmd --bad` | over a bad connection: 60 to 110 ms each way and 5 of 100 messages lost. Also with any of the above |

**To give the game to somebody**: `tools/pack.sh` in Git Bash makes one zip file of it in `unity/Builds`. They unpack it and
double-click `HollowCrown.exe`; with a server's address after `tools/pack.sh` friends can also play together (docs/HOSTING.md).

**Alt+F4** leaves the game. The match goes on without you: in the black window, Enter takes you back to your seat, `q` and
Enter ends it.

**Practice.** `play.cmd --practice`, or **Practice** on the start page of `play.cmd --lobby`: three enemies and two of your own side stand
still in the middle of the map and do nothing. The panel at the left gives levels, gold and health, takes the cooldowns away, lets
the Levies come, and brings the dummies to you wherever you are; under it stands how much damage you did, in how long. The shop
is open everywhere. A dummy you leave alone for three seconds is whole again; those of your own side stay at half health, to be
healed. Nothing of it is kept.

**The tutorial** (`play.cmd --learn`, or the button at the foot of the start page) is a practice match with a panel at the top right:
what to do, with your own keys in it, and how far you are. The next lesson comes when you have done this one; **Skip** goes on
without. Best is to have somebody play it who does not know this kind of game, say nothing, and write down where they stop.

**Credits** on the start page of `play.cmd --lobby` has what others made and its licences; the same files lie beside the game in
`licences`. Whoever gives the game to somebody else gives that folder too, and never the one that ends in `DontShipItWithYourGame`.

**When there is no connection** the screen says why and what you can do; Escape leaves the game, or goes back to the start
page with `--lobby`. While a match runs, a lost connection comes back by itself.

**Settings.** Escape in a match, or **Settings** on the start page of `play.cmd --lobby`, where you choose your Claimant, and
under a match you look at again: volume, size of the HUD, music, frames per second,
resolution, camera, colours for the colour blind, and on the second side your own keys and how each ability is cast (key and
click, on letting go, at once). The match goes on behind it. Escape again goes back; **Leave the match** is there too. If
it runs slowly, lower the world resolution first. They are kept in `%USERPROFILE%\AppData\LocalLow`, in the game's
folder, as `settings.txt`: delete it and all is as at the start.

**When a key does nothing** a few words over your panel say why, and its button shakes: still on cooldown, not enough mana, not
learned yet. If a key does nothing and nothing is said, write down which, and the time.

**When you die** the left side says who killed you, with what, how much damage it was and of which kind. Open the shop and it makes
room; close it and it is back, until you are.

**When the match is over** a page comes up after a few seconds: what everybody did, yours in the gold frame, the most of the match
in gold. Started with `play.cmd --lobby`, **Back to the start** and **Watch it again** are under it; else **Leave the game**.

**Look at a match again.** Every match you play to its end is kept. `play.cmd --lobby`, then **Your matches**, then click
one. The buttons are over your own panel, and these keys do the same:

| Key | |
|---|---|
| Enter | stop, go on |
| Left, Right | ten seconds back, ten on; or click the line for any moment |
| Down, Up | slower, faster: half to eight times |
| 1 to 5, 6 to 0 | whom to follow: the first side, the other side. You see what they saw |
| Escape | back to the list |

A match from before a change to the Claimants' or the map's numbers stays in the list but can no longer be shown.

## The sixty-three

| Role | Names |
|---|---|
| Solo lane | brakka, grael, tobias, bram, wat, hob, osric, cuthbert, godwin, hugh, odo, ingram, florian |
| Hunter | kesh, mordaunt, linnet, maud, corvin, rolf, wilmot, dunstan, hedda, nell, tibb, duke |
| Middle | quill, vesper, ysolt, aldous, lambert, emeric, isolde, cecily, griselda, pell, ursel, gerta, mags |
| Carry | ilse, rook, gawen, lenore, piers, rafe, fulk, tamsin, ambrose, osmund, sidony, alard, fitch |
| Support | sorrel, wren, blaise, perrin, edith, joan, agnes, beatrice, gisela, mabel, barnaby, capel |

No time for all? These nine use most of the words you asked for:

| | What to try |
|---|---|
| `play.cmd odo` | **two bodies**: a giant and a dwarf at the two ends of a saw. Clicks move both at first. **C** gives them to the other alone, C again to the first, **X** to both: a pale ring lies round the one you lead, and his name is lit under your keys. Walk one to the far side of an enemy, then Q: the saw cuts whoever stands between them. W is the dwarf's, thrown from where he stands; E changes their places; R lets the tree fall along the line. They are never more than 13 m apart: who strays comes back, and while you lead both the camera looks at the middle between them. Each has a health of his own, Fen less than Odo; the mana is one, and **if one falls, both do** |
| `play.cmd sidony` | **illusions**: Q sets a likeness of you beside you that walks, shoots and casts as you do. Your enemies cannot tell which is you, and neither can their game. **C** sends one of you another way, **X** calls all together again: you see your own by the smaller bar. E is the trick: you *are* the likeness, and it is you, and nobody sees it. So send it off as if you fled, or flee as if you were it. R paints all round you and sets two at once. A slow or a burn stays on you alone, so that gives you away |
| `play.cmd ursel` | two keys in turn: Q is fire, W fat, E salt. Q and Q, or Q and W, or W and E: six dishes from three keys. The first press only begins: the picture of what you took stands in a gold frame beside the bar over her head until the second, and the keys show what each would finish. Escape drops it |
| `play.cmd aldous` | acid (Q) and fire (W): the longer somebody stands in the acid, the harder the fire burns them |
| `play.cmd emeric` | lightning: set two or three rods (Q), then let it run (W) along the lines between them |
| `play.cmd maud` | rats and poison: she lets them out and they run at whom she strikes |
| `play.cmd corvin` | darkness: a cloud of soot nobody outside sees into |
| `play.cmd nell` | wires the enemy does not see; whoever is caught is hit harder |
| `play.cmd hedda` | kill a beast, put its skin on (W): wolf, golem, raven and boar each do something else |

**The newest five** each ask for something nobody before did:

| | What to try |
|---|---|
| `play.cmd florian` | **a beat**: a ring closes round his feet, once each second and a half, and a soft tap goes with it when an enemy is near. Press an ability as it closes and it hurts more, mends you and is ready sooner; three on the beat in a row and the third is a flourish. R is music: for its time everything is on the beat |
| `play.cmd duke` | **three bodies**: three goblins, led as Odo and Fen are (C the next one, X all). They hit hardest with the enemy between them; W runs them through the enemy's legs, and R puts the coat back on: one large body for a while. One health for all three, so mind the circles |
| `play.cmd mags` | **an echo**: E sends the magpie to a place, and a second later it says each of your abilities again from there, weaker. So every throw is aimed twice. The enemy sees the bird and can chase it off |
| `play.cmd fitch` | **loading**: four rockets, and the fourth bursts on everyone round it; then he must load. W loads at once. The marks over him show both sides how many are left |
| `play.cmd capel` | **taking on**: W takes what holds a friend, a slow, a root, a silence, a burn, and Q gives it all to whoever you butt next |

**The five before them**: `ingram`, a giant who gets harder to hurt the longer he holds his ground; `tibb`, a hare whose abilities come
back sooner when he strikes one after the other; `gerta`, a dwarf who mixes three metals with two keys, as Ursel does her dishes; `alard`,
a heron who by turns reaches further and strikes quicker, and can turn it himself (W); `barnaby`, an otter who takes a friend along when he crosses (W).

The rest of the match is bots of the first ten. All of them have their finished models and moves of their own.

## Keys

| Key | |
|---|---|
| Right mouse button | walk, or attack what you point at |
| Q W E R | aim an ability, then the **left mouse button** casts it there; right button calls it off. Drawn on the ground while you aim: the thin ring is how far it reaches, the filled shape what it hits. White: it goes off. Orange: too far, you walk there first. Grey: not now |
| D, F | set down a Watch Candle (sight) or a Rusty Shackle (a hidden trap); buy them in the shop first |
| 1, 2 | the two **spells** you chose in the shop, aimed and cast like an ability. The Servant's Door reaches the whole map: press its key, then click on the **minimap** |
| mouse on a picture of your panel | what it does, in words. The small one on your level's ring is what your Claimant can **by nature**, without a key: 33 of the 63 have such a thing |
| Ctrl + ability | spend a point on it at a new level (or click its +): do this first, nothing is learned at the start |
| A, then left button | walk there and attack what you meet |
| Right button on a Levy of **your own** whose bar has a white rim | deny it: the enemy gets no gold for it and half the experience, you a quarter of the gold. A, then left button, does it from half its health down |
| S | stop |
| C, X | only for whoever has two bodies: C the clicks are for the other one, X for both |
| Alt + ability | on yourself |
| B | go home (eight seconds, standing still) |
| G, V | point a place out to your team, on the ground or on the minimap: G "come here", V "danger". **The bots listen:** on G the three nearest come and strike what is there, on V they leave. Four in ten seconds at the most |
| P | shop, at home or dead |
| over a health bar | the character's name, and over it the player's, for people. The number on an enemy's bar is their level: **bright with +2** beside it when they are two levels ahead of you, dull with -2 when they are behind. You type your own name on the start page |
| Tab | scoreboard, while held, with everybody's level, name and what they carry; the mouse on a piece says what it is. An enemy's are those your team last saw |
| Space / Y | hold Space: the camera is on you. Y: it stays on you, on and off. Otherwise it is free: the pointer at the screen's edge moves it, and it comes along when you go home or return from the dead |
| F9, F10, F11 | the music off and on; everything quieter; everything louder. Remembered for the next game. Only the window in front is heard |

## What you see on the ground and in the air

Blue is your side, red the other, always round the edge; the colour inside says whose spell it is. A circle with **teeth**
hurts, one with a **double ring** heals its side, a dashed one is how far a lantern sees. One that fills up from the middle
does nothing until it is full. The small ring under a flying spell is where it really is, and as wide as it hits.

A circle that fills outwards is a **warning**: the blow falls when it is full, so leave it. A flash in the spell's own
colour is where one just went off. Whoever is hurt turns white for a moment. The numbers are what *you* hit for, big ones
larger; `+21` under one is the gold you got for a kill. A Levy or monster with a **white rim round its bar** dies of your
next blow: strike now and the gold is yours. Who is killed falls over and lies there a few seconds. Stone with a coloured top is a wall that Brakka raised: nobody walks
or shoots through it, whoever raised it, for four seconds.

A ring that fills **round like a clock**, with a stand of candlelight on it, is somebody about to be elsewhere: going home, taking
a stair or a Servant's Door. When it is full he is gone; one blow breaks it off. Where the ring is **broken** and the light
sinks, and something knocks three times, somebody is about to **come out**: of your side, or of theirs.

## The palace

The middle road is the King's, of worn slabs; the northern one is the Moat, planks over mud; the southern one the Orchard,
under the dead queen's petals. What stops you is stone, and only stone: whatever else lies about is lower than your knee,
and you walk through it. Tall grass hides whoever stands in it. The towers with a fire in a crown are the **Bulwarks**, in
their side's colour. As you come near one, a faint ring shows how far it shoots; a beating line from it to your feet, and
the words under the clock, mean that it shoots at **you**: go. It does so when nothing else is in reach, and at once when
you hurt somebody of its side under it. When one falls it sinks and leaves a heap you can walk over. The empty chair is the **Throne**.

## What comes in a match

The strip under the clock counts down to all three, and a message says when one comes and who took it.

| When | What | What it gives |
|---|---|---|
| 5:00, then 2.5 minutes after it falls | **The King's Hound**, in the pit by the Orchard (the lower road): Ember, Barrow, Thorn, Gale or Moor | something for the whole team for the rest of the match: power, health, armor, speed of attack or healing. Five make a pack, which gives more on top. From 25:00 an old one comes: harder, and it counts for two |
| 10:00, then 3.5 minutes after he falls | **The Gaoler**, in the pit by the Moat (the upper road): of Rams, of Lashes or of Keys | for 3 minutes battering rams for your Levies, power, or speed. Your third gives all of it at once. From 30:00 an old one: harder, and his gift lasts 4.5 minutes |
| 20:00 | **The Hollow Crown**, on the dais in the middle | 10 % power for the whole team and faster Levies while one of you wears it; the wearer walks slower and everybody sees them. Right click on it, then stand still for 3 seconds |

Bots go for them with three or four and leave the rest in the lanes. Two **guards** stand before each Throne: they and the
Throne cannot be hurt until one road has lost all its Bulwarks. In the gate between them stands the **Empty Harness**, a knight: the Throne
cannot be hurt until both guards and the knight are down, and the knight gets up again after five minutes. An enemy's fountain burns: do not chase anybody into it.
Beside the Moat and the Orchard, a little off the road, a **hart** gives whoever strikes it down some health and mana back.

## The next round: what to look at

1. **The lanes' creatures and gold:** three and three again, a mangonel in every third wave, each as easy to finish as in the last match. Kills,
   last hits and camps pay more. Were you full before 25 minutes? Did you go home more often with something worth buying? Are three and three too many to see through?
   And the **times on the minimap**: did you go to a camp, the Hound or the Gaoler because of one? An open mark is a camp of the enemy's nobody of you knows about.
2. **Ursel:** do you see what you have in hand without looking down?
3. **Odo and Fen:** can you still see both when they are 13 m apart? How often did you fall because of Fen, and did it feel fair?
4. **Sidony:** do you always know which one is you? When a bot of the other side has her: do you hit the wrong one, and is that funny or only annoying?
5. **On the way:** run after somebody and strike: does the blow land now, and does it feel as if you keep going? Cast Q, W or E while you
   walk: do you still feel stopped? And the other way round: can you still get away from anybody?

## The second round: what to look at

1. **Events:** did you know when to go, and where? Did the bots come along, and was the Hound worth the walk?
2. **The end:** are two guards, the walls and the knight enough, or was the Throne still too easy to take? Or too hard?
3. **Levies:** do they still stand in one another anywhere?
4. **Candles and traps:** did you use D and F, and did a trap ever catch somebody?
5. **Shop:** open it with a little gold: do you see at once the one thing to buy next? Read the two "Or go another way": did you ever take one, and was
   the sentence why true for that match? Press "Life steal" or "Anti-healing" in the row over the shelves: does it find what you look for?
   **Life steal** (Butcher's Cleaver, Crimson Chalice) and **against it** (Rusted Saw, Wormwood Censer, Briar Mail): does a fight ever refuse to end? Do you notice when your healing is cut?
   **Much health** (King's Portion, Quarryman's Yoke) and **against it** (Flensing Knife, Rendering Cauldron, Steelyard): does a Tank with a Portion feel big
   enough late, and do you feel the difference when you buy what is against it? Did the picture beside your six slots ("next", with the gold
   still wanting) tell you when to go home? Was there something worth buying with six slots full?
   **What heals:** buy a Traveller's Cloak (900 gold) early, or a Last Ember when you keep dying. Is it enough? Did it ever feel
   unfair when an enemy got up again from nearly nothing?
6. **Vesper:** weaker than last time on purpose (Q and R). Still fun?
7. **Accidents:** did she ever attack when you only meant to walk past? Is the ring round a Bulwark too faint, or too strong?

8. **Last hits:** does the white rim come early enough to strike? Is it easy enough now?
9. **The fallen:** do they lie about too long, or in the way of your eyes in a fight?

10. **Sound:** nobody has heard it before you: it was made by script and measured, not listened to. Which sound annoyed you first?
    Which did you not understand? In a big fight, could you still hear that you were in danger? Is the music too loud, too dull?

11. **Spells:** press P at the start and choose two in the middle window (free; "for your role" marks the two advised). Which did you
    take, which was never worth it? Four minutes is long: too long? Changing them later wins no time back, on purpose.

12. **The hunter:** press P, take the role "Hunter" in the middle window, buy the Skinning Knife (450) and live in the camps between
    the roads from 1:30 on. A bot on your team hunts too: two may. Is it fun, or lonely? Were you as strong as the lanes at ten minutes?
    When you play a road yourself: did your hunter come to help, or theirs from behind? Too often, or never?

13. **The kinds of Hound and Gaoler:** the strip under the clock says which comes next. Did you ever go for one because of its kind, or
    leave one? Could you tell them apart by their looks? Did either team get five Hounds or three Gaolers, and did you feel it?

14. **The new Claimants:** which one did you understand without reading? Which did you not understand at all? Small pictures over a
    head show what was left on somebody (acid, a chain, a count of blows): did they help, or were there too many?

15. **Choosing:** did the page tell you enough to pick somebody you had never played? Did they then play as it said? Which two or
    three of the new ones bored you, and which one do you want to play again?

Not in yet, so no need to write them down: more effects.

## The first round: what to look at

Play one whole match, then write down what comes to mind; one line each is plenty.

1. **Hands:** does she go where and when you click? Does a spell come out when you press?
2. **Eyes:** do you see who hits whom, and why you died? Can you find yourself in a fight?
3. **Camera:** too near, too far, too fast? How often did you lose sight of yourself?
4. **Fun:** the best moment, the most annoying one, and whether you wanted another match.
5. **Bugs:** what happened, and the time on the clock at the top.

Then, with two windows: leave with one of them in the middle of the match, come back, and see whether everything is as it
should be.

**When the game goes wrong** it writes down what happened in `reports`, in its own folder on that computer:
`%USERPROFILE%\AppData\LocalLow\DefaultCompany\unity\reports`. The next time, the start page of `play.cmd --lobby` tells of it, and
**Show the report** opens the folder. Nothing is sent: whoever plays sends you the newest file, if they like. It names the computer's
kind and Windows' version, but not the player. A match that failed on the server is in `playtests/failed`.

Each match leaves a replay and logs in `playtests/`, by date and time. With the clock's time, what you saw can be played
again exactly.

## Known, no need to write down

A bush or a tower can hide the
ground behind it. **Click the search bar** at the top of the shop and type a name or what a piece does ("life steal", "anti-healing",
"cooldown"): the rest goes dark; no key casts anything meanwhile, Enter goes back to playing, Escape clears it. A wrong click in the shop can be undone by the button at the top of the shop, until you cast, fight or walk out.
