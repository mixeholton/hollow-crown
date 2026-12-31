# Hollow Crown: theme for art and sound

What every model, animation, effect and sound of Hollow Crown follows. The story it builds on is in
`docs/BLUEPRINT.md` §13. Lines marked **(new)** are proposals made here and not yet agreed by the owner; the rest was in
the game already. Tell us what to change before the second character is modelled: until then it is cheap.

## 1. The theme

**The king is dead, and it is the household that goes to war for his throne.**

The Hollow King ruled for three hundred years and was found dead on his throne, his crown cracked and empty. Look at
who claims it: a mason, a sworn knight, a turncloak, a headsman, a scribe, a lamplighter, a huntmistress, a siege
engineer, a gardener and an abbess. None of them is a prince. They are the people who kept the palace standing.

Three rules follow from that, and they decide most questions:

1. **Every weapon is a tool of the trade.** Brakka fights with a mason's maul, Vesper with a lamplighter's pole. If a
   weapon would suit any fantasy hero, it is wrong.
2. **Everything is hollow.** Things have a missing middle: rings, cages, arches, cracked shells with light inside.
   The crown is the first of them.
3. **Candlelight against ruin.** The world is muted and cold; what is alive, magical or dangerous glows from within.

Tone: dark court fantasy with a gothic edge and dry wit. Masks, banners, wax, soot, ledgers. Not gore, not horror.

## 2. Threads in the story

| Thread | In the game already | How it shows |
|---|---|---|
| The empty crown | Cracked and empty; waits on the dais until minute 20 | A broken ring of gold, lit inside, one point snapped off (`CrownView`). It hovers, turns and sways: over a ring on the dais, and small over its wearer's head. Only the crown is true gold |
| The household | Every Claimant's title is an office | A mark of office on each: key, seal, badge, ledger |
| The dead queen | Only in Sorrel's title and ultimate | **(new)** Her garden is the one place still growing: her pale rose is Sorrel's alone |
| Oaths and debts | Grael's oaths, Mordaunt's Sentence, Wren's vows | Anything binding is drawn as thread, wax or chain between two people |
| Conscripts | The Levies each house raises | Plain, patched, helmets too big. They did not ask to be here |
| The Gaoler | A giant in the dungeons | **(new)** Nobody told him the king is dead; he still guards empty cells. There were three, each with what he kept order with: the ram, the lash, the keys. When all three are gone the cells stand empty |
| The Empty Harness | A knight in the gate before each Throne | **(new)** The armour of the last captain of the gate, and nobody in it but a candle, seen at the visor and between the plates. It fights with the bar of the gate it guards, its shield bears the crown, and it gets up again: there was never anybody in it to die |
| The king's park | A hart beside each long road | **(new)** The deer were let out when nobody came to hunt them. Hollow behind the ribs; somebody has stood candles in the antlers, and they still burn |
| The servants' passage | A stair out of each base | **(new)** The household used it so as not to be seen by the guests. Its candles are still lit; when the Bulwark over its grate falls, somebody boards it up |
| The King's Hound | A great monster by the Orchard | **(new)** It waits for a master who does not come back. Ribs with nothing behind them but a candle, a collar with a snapped chain, a bed trodden round in dead grass and gnawed bones. Whoever puts it down is followed: loyalty, not a trophy. It has waited in five places, and wears where: embers, gravestones, thorns, the wind, a moor's reeds and lights |

## 3. Shape and colour

- **Style:** stylised low poly with flat, painted-looking colour. Big hands, big tools, small faces. About five heads
  tall. It must read from above at the game's camera, so shoulders, headgear and tool carry the character.
- **Silhouette test:** filled black at the default zoom, those with a model can be told apart.
- **Team colours are taken.** Blue (`#336BD9`) and red (`#D14038`) mean side, and only side. Every model has one
  `Team` material (cape lining, sash or banner, seen from above) that the game colours. No character's own colour
  may be blue or red, and gold (`#EDC75C`) belongs to the crown.

| World | Colour |
|---|---|
| Stone, lit / in shadow | `#8A857D` / `#3B3942` |
| Dead grass, hedge | `#5C6654` / `#2C4A30` |
| Old wood, iron | `#5A4433` / `#4A4C52` |
| Candlelight | `#FFB454` |
| Night of the Hollows | `#1C1A26` |

**Letters:** Hollow Crown Sans, a humanist sans drawn with a broad pen: Alegreya Sans Medium with its upright digits of one width, so
that a 0 is no o and a clock does not wobble (`art/fonts/make.py`, SIL Open Font License). The panel's theme names it; never leave a
panel without a font of the game's own (docs/PROGRESS.md, 2026-12-22).

## 4. The ten Claimants

| Claimant | Tool and mark of office | Silhouette from above | Own colours | Moves like |
|---|---|---|---|---|
| Brakka, the Royal Mason | Mason's maul; plumb line at the belt | Widest; square slab shoulders | Limestone `#C9BC9F`, clay `#A8703F` | Lifts with the legs, sets things down with care |
| Sir Grael, the Oathbound | Door-sized shield with vows nailed to it | Shield as a half moon | Tarnished steel `#9AA0A0`, parchment `#E6DAB8` | Stiff, straight, never turns his back |
| Kesh, the Turncloak | Pair of tailor's blades; coat worn inside out | Small, ragged diamond | Moth grey `#7C7466`, sour green `#8C9A3C` | Low, sideways, stops dead |
| Mordaunt, the Headsman | Broad square-tipped sword; hood | Tall wedge, sword behind | Black leather `#2A2628`, bone `#D9CFB4` | Slow, tidy, no wasted step |
| Quill, the Court Scribe | Pen as long as a staff; ledger on a chain | Thin with a round hat brim | Ink violet `#4B3A78`, paper `#EFE6CC` | Writes in the air, dips, blots |
| Lady Vesper, the Lamplighter | Lamp pole with a caged flame | Pole and glowing cage in front, wide hem | Soot `#33303A`, amber `#FFA63D` | Glides; the flame lags behind |
| Ilse, the Huntmistress | Bow strung with trap wire; reel at the hip | Long bow across, antler collar | Bark `#6B4E35`, moss `#6F8248` | Springy, always sighting |
| Rook, the Siege Engineer | Folding ballista on her back | Square frame that opens to a cross | Oak `#8A6238`, verdigris `#4F9A86` | Cranks, braces, kicks it shut |
| Sorrel, the Dead Queen's Gardener | Long hoe and seed satchel | Broad straw hat, a perfect circle | Dead rose `#C98A94`, leaf `#7FA05A` | Kneels, pats, straightens a sore back |
| Mother Wren, the Abbess | Bell on a crook; candles on her shoulders | Bell-shaped habit, ring of candles | Wax `#F2EAD6`, plum `#6A4058` | Barely moves; the bell swings |

The forty who came after (`docs/BLUEPRINT.md` §13):

| Claimant | Tool and mark of office | Silhouette from above | Own colours | Moves like |
|---|---|---|---|---|
| Tobias, the Bellringer | A bell's clapper bound in rags; the cracked bell itself on his back | Yoke across the shoulders, a dome behind the head | Sackcloth `#7D6A55`, bronze `#A07A42` | Bent under it; the bell answers late |
| Linnet, the Whisperer | Hatpin and candle snuffer; ear trumpet at the hip | Small, a hood that runs out behind, a cloak like a drop | Dusk `#57506A`, silver `#C6CAD0` | On her toes, listening; all her length in a stab |
| Ysolt, the Stargazer | Spyglass; a brass ring round her with five caged stars | A ring with somebody in it | Night violet `#4A3F66`, brass `#C3AC78`, star `#F1E9C6` | Upright; the ring never stands still |
| Gawen, the Longbowman | Yew bow taller than he is; a sheaf of goose feathers | Broad hat with a feather, bow along one side | Russet `#8A5A3A`, yew `#B8A06A`, goose `#E4DFD0` | Side on; draws to the ear and lets the hand fall back |
| Blaise, the Herald | Long trumpet; the standard of his side; an office's chain | Rolled hat, a banner streaming behind | Cream `#E7D9B0`, rust `#A85F38`, brass `#B59A5E` | Chest out; every gesture is meant to be seen |
| Bram, the Tanner | Two-handled fleshing knife; a raw hide with the beast's head on | Horns, a bar held across before him | Tan `#A67B4E`, bark `#5F452E`, bone `#D9CFB4` | Both fists always; pushes with all his weight |
| Lenore, the Bloodletter | Crossbow that throws lancets; cupping glasses, a barber's bowl | Broad hat with a beak ahead, swallow's tails behind | Wine `#5E2C3E`, linen `#D9CFC4` | Upright and exact; takes aim, waits for it to run |
| Aldous, the Alchemist | Pot of fire in tongs, flask of acid; his workshop on his back | Two lights held out, a copper still behind the head | Plum `#5C4358`, copper `#B0683C`, acid `#A9BC3C` | Belly first; holds everything well away from himself |
| Maud, the Ratcatcher | Curved knife; a cage with a candle for bait; the sack | Lopsided flat hat with a rat on it, a round sack | Moss `#5E6242`, sacking `#9A8672` | Bent, looking about; the sack moves by itself |
| Perrin, the Glazier | Lens on a staff; leaded panes | A pair of wings that open when he works | Smock `#8FA59A`, lead `#4E5254`, dead rose `#C98A94` | Light on his feet; opens himself to the sun |
| Wat, the Miller | A small millstone on a haft; a full sack on his shoulder | Broad; a grey wheel on the one side, a sack on the other | Flour `#CFC4A6`, stone `#9A9283` | Heavy, legs apart; swings from the hips and lets it run |
| Piers, the Fletcher | A short bow held flat, three heads on its string; a barrel of arrows | Small; a fan of feathers behind the head | Jerkin `#7C6A44`, goose `#E4DECE`, fox `#A05A42` | Quick, side on; hops as he looses |
| Lambert, the Clockmaker | A clock's pendulum, and the key; the clock itself on his back | A little house with a man under its eaves | Coat `#4F5A4C`, brass `#A8854A`, dial `#E9E0C6` | Bent and even; the long hand goes round as he breathes |
| Corvin, the Chimney Sweep | Round brush on a long rod; a hat like a flue | Thin and black, a black sun beside him, two ends of a scarf | Soot `#3F3A3E`, ash `#6E6763` | Lanky; lunges full length, goes straight up |
| Edith, the Draper | A pin as long as a sword; a bolt of cloth across her back | A roll slantwise behind her, its end trailing | Plum `#6B4C68`, cream `#DACBB2`, dusk `#40364C` | Tall and unhurried; throws from behind the ear |
| Hob, the Potter | The last pot off the wheel, held by its neck; tiles for armour | A jug with a face, wide as a door; a fire behind bars in his belly | Clay `#B06E48`, raw clay `#7C6656`, glaze `#E2D6BC` | Slow and level; his plates lift when he fires one, and fly when they go |
| Rolf, the Butcher | A cleaver as broad as a shield; a hook on a chain | All neck and forearms, flat on top; a long pale apron | Hide `#B79F7C`, linen `#BDB09E`, liver `#7C4834` | Planted; chops from the shoulder, throws the hook underhand and hauls |
| Emeric, the Steeplejack | A lightning rod, two more on his back | Long and thin; three points and a weathercock over a wide hat | Slate `#4B5560`, rope `#C2A870`, old copper `#7FB09A` | Light on his feet; the cock looks about before he does |
| Rafe, the Knife-grinder | A blade with its edge still hot; a row more across his chest | A grey wheel upright behind a kerchief | Vest `#7A6644`, stone `#A9A396`, brick `#A85E3C` | Loose and sideways; the wheel goes round as he goes |
| Joan, the Laundress | A ribbed paddle, two-handed; the full tub on her back | A white cap over a bell of skirts, foam behind it, a sheet hanging | Dress `#7E9490`, linen `#EDE9DC`, oak `#8A6844` | Square and brisk; bows, and the tub goes over her head |
| Osric, the Smith | A sledgehammer, two-handed, hot on the side it strikes with | An iron mask like a pot, a furnace door in his chest, a bellows on his back | Hide `#7A5638`, soot `#3A3836`, iron `#5A5C64` | Heavy and even; the bellows breathe for him |
| Wilmot, the Gravedigger | A spade worn bright | A broad wet hat, a beard, a headstone behind, a lantern on a crook over it | Coat `#5E574A`, earth `#6E5A46`, stone `#98948A` | Stooped, in no hurry; goes into the ground and comes out of it |
| Isolde, the Weaver | A shuttle longer than her arm, its thread alight | Narrow under a tall comb, a roll across the shoulders, a striped cloth out of it down her back | Gown `#7E6480`, linen `#E0D2B0`, madder `#A85048` | Upright and exact; the roll turns as she works |
| Fulk, the Falconer | A crossbow; in the other hand a lure, two wings on a cord | A hood with a beak and a plume, one great glove held out, a cape of feathers | Coat `#626B4C`, feather `#A07C50`, glove `#8A5C3A` | Light, looks about; the lure goes round his head |
| Agnes, the Beekeeper | A smoker, puffing | A hive for a hood and a hive on her back, bees round her | Smock `#94906E`, straw `#CFA445`, linen `#EAE2CC` | Calm and broad; the bees go round her, and faster when it matters |
| Cuthbert, the Cooper | A mallet with a cask for a head | A cask for a coat, leaking light at the bung, two loose hoops round it; a tub for a cap, a keg on his back | Oak `#A87C4C`, iron `#5A5C64`, rust `#A4562E` | Rolling, on short legs; the hoops reel round him and never fall |
| Dunstan, the Ploughman | A plough, carried like a pole | An ox yoke across the shoulders, horns and lanterns at its ends; a straw hat as wide as a gate | Smock `#93886A`, straw `#CDB068`, earth `#5E4630` | Leans into it; the lanterns swing |
| Cecily, the Organist | Three pipes on a foot, played out of her hand | Nine organ pipes in a fan behind her head, light in their mouths; a keyboard down her gown | Gown `#4A4458`, tin `#C8BE9C`, ivory `#F0E8D4` | Upright; the pipes open like a tail as she plays |
| Tamsin, the Tinker | A nail gun with a spring and a box of nails | Small under her pack, a pan for a hat, goggles alight, striped hose, pans and a kettle hanging | Coat `#7E6478`, copper `#C27C4A`, brass `#C8A854` | Quick; everything that hangs on her clatters |
| Beatrice, the Baker | A peel with a loaf on it | Round, an oven alight in her middle with an iron door, a tall soft cap, long loaves on her back | Dress `#A07A5E`, flour `#ECE4D0`, brick `#A86248` | Broad and busy; the door opens when she works, the cap flops |
| Godwin, the Turnkey | A brass key as long as a staff | A cage with a candle in it for a head, a cell door for a breastplate, light behind its bars; an open shackle on a chain from his wrist | Coat `#62626E`, iron `#8E8880`, brass `#BCA468` | Slow and wide; the keys and the shackle swing |
| Hedda, the Furrier | A flensing knife | A wolf's head over her own, pulled down when she puts a skin on; tails at both hips, a torn cape | Hide `#8A6446`, wolf `#96928E`, fox `#B8622E` | Low, ready to go on all fours; the tails fly |
| Griselda, the Dollmaker | A marionette on its cross | A china doll herself, cracked, a button for one eye; pins in her hair, a bow as wide as her back | Dress `#7A5C7C`, china `#F0E6DC`, lace `#EDE4DA` | Quite still, then all at once elsewhere; the doll dances |
| Ambrose, the Moneylender | A hand cannon with a mouth like a purse, fed by a pillar of coins | Thin under a hat like a chimney, a balance across his shoulders, a strongbox on his back that does not quite shut | Coat `#5E5C48`, waistcoat `#9A7E54`, brass `#C8A864` | Stooped; the pans swing and tip as he is paid |
| Gisela, the Alewife | A tankard as big as her head | Broad and red-cheeked, a jug running over with froth for a bonnet, a cask at her side with light at its tap | Dress `#8E6440`, froth `#FBF5E4`, oak `#A67C4C` | Bouncing; the lid claps, the cask swings |
| Hugh, the Wheelwright | A long mallet with a head like a keg | A cart wheel upright behind him, a wheel's nave with light in its mortises for a helmet; half a rim over each shoulder | Shirt `#5C5A4E`, ash `#B0885A`, leather `#8A5C38` | Planted; the wheel goes round as he goes, and runs away with him when it is greased |
| Nell, the Poacher | A billhook; in the other hand a loop of wire | A slouched hat with a hare's ears through it, one of them bent; a kerchief to the eyes, a hare at her back | Coat `#5A5E3E`, hare `#A8845C`, wire `#C8B078` | Low and quick; the ears turn before she does |
| Pell, the Jester | Himself on a stick, with a worse temper | Three horns with a light in every bell, a ruff of points, three pins going round before him | Plum `#6E3F66`, straw `#D8A848`, white `#F2EAE0` | Never still; he juggles through everything |
| Osmund, the Drover | A whip as long as he is tall, a light at its end | An ox's horns through a broad hat, a piebald hide, a great bell at his breast | Coat `#6A4A32`, hide `#E0CDB0`, brass `#B8924E` | Broad and easy; the end of the lash comes last |
| Ursel, the Cook | A ladle as long as a halberd, with fire in it | A giant; a black pot as wide as she is on her back, on three feet, with nothing in it; a kerchief knotted over the brow | Dress `#8A4A34`, linen `#E8DCC4`, copper `#C07A48` | Heavy and sure; the pot swings after her, and she still tastes what is not there |
| Odo and Fen, the Sawyers | One long saw; each keeps an end of it, and the rest is between them | Two models. Odo, a giant: a red beard to his belt with sawdust in it, four lengths of oak roped on his back. Fen, a dwarf: a tall pointed cap, glasses against the dust, a moustache wider than his face, iron wedges across his chest and a mallet | Odo moss `#5E6E4A`, hide `#7A5638`, beard `#8A4A2C`; Fen ochre `#B07A3C`, beard `#D8D2C6`, brass `#B89448`; steel `#868C92` | Odo pulls, Fen gives, and the other way round: what one does the other does too, a stroke apart |
| Ingram, the Night Watchman | A staff taller than he is with an iron fork on it that takes a man round the middle | A giant with the wicket of the south gate on his back, five oak boards with a barred window and the city's colours nailed across; a candle end on the brim of his hat | Watch coat `#4A5260`, oak `#7A5C3C`, brass `#A88848` | Feet apart, slow, looks both ways; the gate gives a little at every step, and the lantern swings |
| Tibb, the Letter Carrier | A short staff to knock with, a brass knob on it and the last letter tied to it | A hare from a book's margin. Ears as long as his head, each going its own way; a post bag as big as he is round, letters standing out at the top; a post horn | Fur `#A8845C`, jacket `#7C4634`, paper `#EAE0C8` | Sprung, never quite standing; the ears lie flat when he runs |
| Gerta, the Founder | A crucible in an iron ring on a long shank; one drop always runs | A dwarf with her furnace on her back, a chimney that leans, fire behind bars; two plaits with copper rings; three bars at her side, red, white and grey | Dress `#5A4650`, hide `#8C6A48`, clay `#A8745A` | Short and sure; everything she throws, she throws while it runs |
| Alard, the Fisherman | A rod bowed by a weight that is not there, with a float and a hook | A heron from a psalter's margin. A long neck laid back, two black plumes, a straw hat with corks on it; a net over one shoulder; quills down his arms, bare shanks | Feather `#7E8A92`, white `#E2E0D6`, smock `#8C7C5E` | Stands on one leg for as long as it takes; long steps, as through water |
| Barnaby, the Ferryman | A pole with an iron shoe and a hook | An otter from the ferry's toll roll. The boat on his back, bottom out, its stem over his head with a lantern on it; an oilskin hat; a thick tail | Fur `#6E4E38`, oilskin `#B8924A`, planks `#80664A` | Low and broad, pushes off with the pole; the tail steers |
| Florian, the Dancing Master | A tall cane to beat time with, a brass knob on it and two ribbons | A clockwork dancer of limewood out of the ballroom's musical clock: ball joints, a slotted jaw, painted cheeks, a wig with three rolls, and a brass key in his back that never stops turning | Limewood `#E4D8BE`, silk `#8E7A94`, brass `#A88848` | On his toes, hips first; spins on one foot and never quite rests |
| The Duke, Lord of Nowhere | A duke's cane, much too long | Three goblins in one stolen coat, and three models. The Duke: a tall hat he has to hold up, the ermine and the train. Belly: a kettle for a helmet, a ladle, a napkin. Boots: the great boots, and a boot-hook to pull them on | Velvet `#5C2F4E`, skin `#7F9468`, ermine `#E6DEC8` | Bent and scuttling, ears going; the Duke tries to walk like one |
| Mags, the Bird-catcher | A forked stick smeared with lime; a rattle in the other hand | A goblin under a wide straw hat with a nest on it, wicker cages on her back, a magpie on the topmost | Skirt `#5A6048`, straw `#B49A5C`, wicker `#A07C48` | Stooped and listening; the cages swing after her |
| Fitch, the Firework-maker | A rocket on a forked stick, a match in the other hand | A goblin with glasses pushed up on a leather cap, singed hair, a barrel of rockets on his back, squibs along his apron | Apron `#6E4A2C`, skin `#A08A52`, paper `#B09468` | Jumpy; leans away from whatever he lights |
| Capel, the Scapegoat | A shepherd's crook, a prayer tied to it | A goat out of a margin with everybody's sins on its back: sacks, a rolled carpet, somebody's candlestick, the ledger; slips of paper pinned all over, a bell, ribbons on the horns | Fur `#A89C8C`, sackcloth `#7C6A4C`, paper `#E8DEC4` | Patient under the load; it goes down head first and everything comes after |
| Sidony, the Court Painter | A brush as long as she is to the shoulder, never quite clean; a palette on her other hand | The great frame on her back that her own portrait hung in, empty, with threads of canvas along its edge and the cloth thrown over its corner; a wide soft cap; red hair with a brush through it; half her face bare canvas with the lines she meant to go by. Her likenesses are drawn as she is, and come apart in scraps when they break | Smock `#D8CBB2`, gown `#4A5648`, hair `#7E3E26`, old gilt `#8A6844` | Easy, a hand always at work; the cloth swings after her |
| Mabel, the Chandler | A snuffer on a long pole; a rod of tapers in the other hand | A burning candle for a hat, its wax run down for hair and a collar | Dress `#6A5A74`, wax `#EFDDAC`, honey `#DDA83E` | Soft and upright; the flame leans where she goes |

## 5. Models and animation

- **Made in Blender, by script** (`art/blender/`), so that a model can be made again and changed by a number. The
  scripts are the source; the `.fbx` files are what Unity reads. What people share is in `people.py` (legs, arms, face,
  cape, mantle, coat), `moves.py` (idle, run, stunned, claim, recall, death) and `reach.py` (hands that find what they
  hold); a Claimant's own file adds the tool, the hat and the attack and four abilities. Pictures: `docs/art/the_nine.jpg`,
  `vesper.jpg`, `group_1.jpg`, `group_2.jpg`, `group_3.jpg` and `group_4.jpg`; all of them together, each at its own size, `roster.jpg`.
- **How big** is not in the model but in the content (`"size"` in `claimants.json`, 1 as modelled): all are made about 1.9 m tall,
  and the smallest is drawn at 0.7 of that, the largest at 1.22. Whoever is drawn at 1.1 or more is at least
  0.55 m in radius to hit, and nobody at 0.9 or less is over 0.5.
- **Whose side** is seen from wherever the camera stands: the mantle, the back of the cape, and something in front. A test
  measures it standing and running, turned four ways: never less than 12 % of what shows. The two hoods (Mordaunt, Kesh) are
  sewn flat or close to the head, never a tall point.
- **Into the game:** copy the script's `.fbx` to `unity/Assets/HollowCrown/Resources/Models/<content id>.fbx`
  (`claimant.vesper.fbx`) and give its clips' lengths and blows to `ClipSet` (`sim/HollowCrown.Client/UnitClips.cs`). Its
  surfaces are named `Body`, `Team` and `Glow`; `ModelImport` and the shader `HollowCrown/Painted` do the rest.
  `UnitModelsTests` checks budget, facing, clips and poses; `tools/unity.sh shot` draws `model-<name>.png`, every clip once.
- **Size:** the body fits the sim's radius (0.45 to 0.60 m, `content/claimants/claimants.json`); about 1.9 m tall.
  Origin on the ground, facing Unity's +Z, one unit is one metre.
- **Budget:** Claimant up to 8,000 triangles, Levy 1,000, Bulwark 5,000, Gaoler 10,000. At most four materials: body
  (vertex colours), `Team`, glow and one spare.
- **One skeleton for all** (up to 30 bones), so that clips can be shared and only what is special is made new.
- **Clips:** idle, run, attack, Q, W, E, R, stunned, claim, recall, death. The sim decides *when*; the animation
  follows: the blow of `attack` lands exactly at the wind-up's end, whatever the attack speed.
- **Nothing the sim does not know:** a model never suggests a reach or width that the hit does not have.

## 6. Sound

**The hollow chord (new).** An open fifth, a chord with its third left out, is what musicians call *hollow*. The
game's music is built on D and A and leaves the third out. When someone wears the crown, it sounds at last: F, minor,
if the enemy has it; F sharp, major, if your side does. The player hears who holds the crown without looking.

- **Instruments:** a lute, softly bowed gut strings, a cracked bell, a small choir on closed mouths, and the household's tools as
  the drums: chisel, broom, shears, keys, a stamp on wax. No big brass, no electric sounds.
- **By time:** laning is mostly quiet: a drone that breathes twice a minute, and one of three tunes on a lute in every third round
  of 58 s, so that each comes back after nine minutes; a fight that goes on brings a slow drum and no tune; from minute
  20 the bell, far off. Nothing buzzes and nothing is sharp: the first music, one tune round and round over a hurdy-gurdy
  that never stopped, was "a bit annoying" (the owner, 2026-12-29).

| Claimant | Material | Signature |
|---|---|---|
| Brakka | Stone on stone | A wall going up is one long scrape and a thud |
| Grael | Plate, nails | An oath sworn is a nail driven in; a broken one, wood splitting |
| Kesh | Cloth, thin steel | Shears closing |
| Mordaunt | Leather, a heavy blade | The Sentence: a slow drum that quickens as it fills |
| Quill | Nib, paper, wax | Two glyphs meeting: a seal stamped |
| Vesper | Flame, glass, iron | Her darkness is the room's sound sucked out, never a boom |
| Ilse | Taut wire | Each tether plucks one note higher |
| Rook | Ratchet, oak | Three clicks and a clunk: deployed |
| Sorrel | Earth, leaves | A seed blooming is a held breath let go |
| Wren | Bell, humming | A vow is two notes; if it holds, they meet |

- **Voices (2026-12-30):** every Claimant has one and no words: an effort (three of them), a hurt (two), a fall, and one of being
  pleased, which is a laugh, a hum, a roar or a short breath by their temper (`art/sound/voices.py`: folds that open and
  shut at a pitch, and a mouth that is longer in a giant than in a goblin; beasts flutter, made ones ring like a case).
  Seldom heard: with a blow at most every seven seconds, with every ultimate, when 15 % of the health one has goes at once
  (at most every three seconds), at the fall, and 0.7 s after a kill or one's own level (`SoundVoices.cs`).
- **What must be heard, first to last:** danger to me, my own actions, enemy ultimates, allies, Levies, ambience.
  The lower ones make room for the higher.
- **Every ability:** cast, travel, impact, and a cue for enemies off screen. The same event never sounds exactly the
  same twice (at least three variants, or small changes of pitch).
- **Where they come from:** made for the game, or licensed for it with the licence kept in `licences/`, which goes out with the game
  (docs/BLUEPRINT.md §3, Credits). Nothing taken from another game. **As built:** every sound and the whole music are worked out by
  the scripts in `art/sound` (`python art/sound/make.py`, with numpy and ffmpeg), so none has a licence to keep. A file's name is its sound's name
  (`SoundBook`): an ability's own id, `cast.<claimant>` while one winds up, `attack.<claimant>` as their own attack
  lands or leaves the hand, `music.<layer>`; `_1`, `_2` are variants. The attack is the sound heard most, so it is the
  tool of the trade, short, three times over, and strays in pitch: `art/sound/attacks.py`.

## 7. Not ours to use

No name, character, map, sound, icon or layout from League of Legends or any other game; no "in the style of" a named
game or a living artist. If something reminds a tester of one, change it.

## 8. Order of work

1. **Lady Vesper alone**, modelled, rigged, animated and in the game. She shows all three rules at once: a work tool,
   a hollow cage and a light inside.
2. **The owner says yes, or what to change.** Nothing else is modelled before that.
3. Levies (they are most of what is on screen), then the Bulwark and the Throne.
4. The other nine, then the Hollows and the Gaoler, then the palace grounds. *(The owner asked for the grounds first,
   2026-12-22: they, the Bulwarks and the Thrones are in; pictures in docs/art/grounds-*.png.)*
5. Sound beside each: a Claimant is done when it looks, moves and sounds like itself.
