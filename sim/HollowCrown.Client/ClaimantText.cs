using System;
using System.Collections.Generic;

namespace HollowCrown.Client
{
    /// <summary>Each Claimant in two sentences (docs/BLUEPRINT.md §13): what is theirs alone, and what an enemy does about it.</summary>
    public static class ClaimantText
    {
        private static readonly Dictionary<string, (string Craft, string Against)> Texts = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["claimant.brakka"] = ("Raises walls of stone that nobody walks or shoots through for 4 s, friend or enemy.", "They fall by themselves: wait, or walk round them."),
            ["claimant.grael"] = ("Swears an oath as a fight begins; as long as he keeps it he grows stronger.", "Make him break it: that stuns him."),
            ["claimant.kesh"] = ("Hides in a Levy of his own side and bursts out of it.", "Strike down the wave before he is out of it."),
            ["claimant.mordaunt"] = ("What he strikes gathers a Sentence; once it is greater than the health that is left, he may carry it out.", "Get away from him: the Sentence fades outside a fight."),
            ["claimant.quill"] = ("Writes glyphs on the ground; where two lie over each other they become a third, stronger one.", "Do not stand where glyphs meet."),
            ["claimant.vesper"] = ("Lights lanterns and snuffs them out: whoever stands in her darkness sees hardly anything.", "Walk out of the dark, and do not follow her into it."),
            ["claimant.ilse"] = ("Each attack ties a tether to its target; with three she reels them in, or herself out.", "Break off before the third."),
            ["claimant.rook"] = ("Sets himself up as a ballista: far and hard while he stands, nothing while he packs up.", "Come at him from the side, or while he packs up."),
            ["claimant.sorrel"] = ("Plants seeds that bloom after 2 s and heal who stands by.", "Tread on the seeds before they bloom."),
            ["claimant.wren"] = ("Binds two friends with a vow: they share what hurts them, and if it holds for 4 s both are healed.", "Pull the two apart, or strike both at once."),
            ["claimant.tobias"] = ("Every blow he takes rings up in the cracked bell on his back; he lets it all out at once, and a full bell stuns.", "Strike him little and leave before he lets it out."),
            ["claimant.linnet"] = ("Hits far harder when the enemy does not see her, or has only just seen her.", "Set candles down: seen, she is weak."),
            ["claimant.ysolt"] = ("Foretells that an enemy will lose 15% of its health within 4 s. If anyone makes it come true, the stars strike too.", "Walk away and mend; what is not lost in time does not come true."),
            ["claimant.gawen"] = ("The further away he looses, the harder the arrow hits.", "Get close to him."),
            ["claimant.blaise"] = ("Plants a standard that serves whoever holds the ground: outnumbered it is dumb, enemies alone tear it down.", "Stand round it with more than he has, or tear it down once he is alone."),
            ["claimant.bram"] = ("Every blow loses the same few points in his hide: many small ones hardly mark him, one great one goes through.", "Strike heavily, or with magic, which his hide does nothing against."),
            ["claimant.lenore"] = ("Has no mana: her cuts are paid for in her own health, and won back from what she strikes.", "Strike when she has just paid."),
            ["claimant.aldous"] = ("His acid eats armor and resist a little more for every moment one stands in it, and what is eaten burns harder.", "Walk out of it at once."),
            ["claimant.maud"] = ("Lets rats out of a sack; they run at what she strikes and gnaw it.", "They are weak: strike the whole place they stand in."),
            ["claimant.perrin"] = ("Stands a looking glass on the ground; a beam that meets it leaps on to the nearest enemy and mends the friend it passes. Whom he blinds misses.", "Break the glass."),
            ["claimant.wat"] = ("Every third blow on the same enemy is heavy and stuns.", "Leave before the third, or send another in."),
            ["claimant.piers"] = ("Shoots three arrowheads in turn: one eats armor, one leaves a bleeding wound, one slows; for a few seconds all three on one shaft.", "Watch which comes next, and stay away from him while all three do."),
            ["claimant.lambert"] = ("Marks where an enemy stands; when the hour strikes, they are thrown back there.", "Be somewhere harmless when marked, or put a wall between."),
            ["claimant.corvin"] = ("Lays soot that nobody outside sees into, as if he carried a bush with him.", "It is short, and whoever steps in sees him."),
            ["claimant.edith"] = ("Hangs a curtain one can walk through but not see through, and which stops the enemy's shots.", "Walk round it, or through."),
            ["claimant.hob"] = ("Wears plates of fired clay; each swallows one enemy ability whole, great or small, and is gone; a new one is fired every 14 s.", "Spend something small on it first."),
            ["claimant.rolf"] = ("The wounds he leaves open with every step: they hurt by the metre walked, not by the second.", "Stand and fight."),
            ["claimant.emeric"] = ("Sets up to three rods; the lightning runs along the lines between them.", "Break a rod, and do not stand between two."),
            ["claimant.rafe"] = ("His edge dulls with every blow and is ground sharp again while he does not strike.", "Come when he is blunt."),
            ["claimant.joan"] = ("Washes what ails a friend off into her tub, and empties the tub over the enemy: what was in it, they have.", "Give her nothing to wash."),
            ["claimant.osric"] = ("Every blow heats his iron; at five it is white hot, and the next hammer or apron does far more and quenches it.", "Break off before it glows."),
            ["claimant.wilmot"] = ("Where somebody dies near him a grave lies open; the first enemy Claimant to set foot in one falls in, and he comes up out of any of his own.", "Walk round them, or fill them in with two blows."),
            ["claimant.isolde"] = ("Ties two enemies with one thread: what hurts one hurts the other a little, and drawn tight they are thrown together.", "Walk apart until the thread snaps."),
            ["claimant.fulk"] = ("His hawk sits on whom he loosed it at, sees for him there and strikes with each of his attacks.", "Strike the hawk down: two blows."),
            ["claimant.agnes"] = ("Her bees go with the friend she names and sting whoever hurts that friend.", "Change the target."),
            ["claimant.cuthbert"] = ("Three tenths of every enemy blow run into his cask and drip out over five seconds; staved in, nine tenths of what is in it go over the enemy instead.", "Do not feed the cask with small blows, and stand off once it is full."),
            ["claimant.dunstan"] = ("His plough leaves furrows: friends run along them faster, enemies stumble in them, and his harrow holds whoever stands in one.", "Fight him where there is no furrow."),
            ["claimant.cecily"] = ("Each of her abilities is a note, and the last three make the chord that her great organ plays: low ones hurt, middle ones stun, high ones shield.", "Watch which notes she has played."),
            ["claimant.tamsin"] = ("Her nails spring on from the one she strikes to the nearest other enemy, with less than half the damage.", "Stand apart, and away from the Levies."),
            ["claimant.beatrice"] = ("Sets loaves down that mend the first hurt friend to come by.", "Tread on them: an enemy who gets there first spoils them."),
            ["claimant.godwin"] = ("Chains an enemy to himself: whoever gets further from him than the chain is long is jerked back.", "Stay within it, or dash: that breaks it."),
            ["claimant.hedda"] = ("Skins the last beast she killed and puts the skin on: a wolf's, a golem's, a raven's or a boar's, and each does something else.", "See which she wears, and take her camps."),
            ["claimant.griselda"] = ("Makes a doll after an enemy; what strikes the doll, that enemy feels, wherever they are.", "Tread on the doll, or go far from it."),
            ["claimant.ambrose"] = ("Whoever he strikes owes him, and what is owed grows until he calls it in, or it lapses.", "Strike him: that works it off."),
            ["claimant.gisela"] = ("Her strong ale makes enemies tipsy: what they aim goes wide, to one side and then the other.", "Aim beside where you want to hit, or use what needs no aim."),
            ["claimant.hugh"] = ("The further he runs straight on, the faster he is and the harder his next blow; from a full run his spoke stuns.", "Slow him, throw him, or stand where he must turn."),
            ["claimant.nell"] = ("Sets snares the enemy does not see: the first to tread in one is held, and she strikes harder whoever cannot walk.", "Set a candle down or walk with care: within 3 m the snares are seen, and one blow breaks them."),
            ["claimant.pell"] = ("Changes places with whoever his trick hits, and shuffles all who stand together.", "Sidestep the trick, and watch where he stands."),
            ["claimant.osmund"] = ("Hurts more whoever has their back to him, and his whip turns them round.", "Go at him, or leave sideways."),
            ["claimant.mabel"] = ("Lights a candle for a friend that mends more the longer it burns.", "Strike that friend: any Claimant's blow puts it out."),
            ["claimant.ursel"] = ("Cooks with fire, fat and salt: any two of them make a dish, and each of the six does something else.", "She needs two presses for each: be on her before she has put them together."),
            ["claimant.sidony"] = ("Paints likenesses that nobody can tell from her, and is any of them when she likes.", "Slow her or burn her: that shows on her alone. A likeness breaks at half her health."),
            ["claimant.ingram"] = ("The longer he holds his ground, the less enemies hurt him, and he hauls them to where he stands.", "Throw him off his post, or fight somewhere else."),
            ["claimant.tibb"] = ("Each time he strikes somebody else than the last, his abilities are ready sooner.", "Meet him alone, away from the Levies."),
            ["claimant.gerta"] = ("Melts copper, tin and lead: any two of them make a metal that does something else.", "She needs two presses for each, and bronze takes a moment to pour: step out of its line."),
            ["claimant.alard"] = ("His tide turns every six seconds: at the flood he reaches further, at the ebb he strikes quicker.", "See over him which it is, and go in at the ebb."),
            ["claimant.barnaby"] = ("Takes a friend along when he crosses, and in the end everyone who is near.", "Hold the friend: whoever cannot move stays behind."),
            ["claimant.florian"] = ("Dances to a beat that never stops: what he begins on it does more, and the third in a row is a flourish.", "Hold him or silence him as the beat falls, and stand off while there is music."),
            ["claimant.duke"] = ("Three goblins in one coat. Apart they set on you from three sides, and each strikes harder for the others.", "Back against a wall: from one side they are worth little. They share one health, so strike whichever is nearest."),
            ["claimant.mags"] = ("Her magpie sits where she sends it, and a second later says every ability of hers after her from there.", "Two blows chase the bird off, and for six seconds it says nothing."),
            ["claimant.fitch"] = ("Four rockets, the last of which bursts, and then he must load.", "Count his shots and go in while he loads."),
            ["claimant.capel"] = ("Takes what enemies laid on a friend upon himself, and butts all of it back into them.", "Do not slow or silence his friends while he is near and his horns are ready."),
            ["claimant.odo"] = ("A giant and a dwarf at the two ends of one saw: whatever stands between them is cut.", "Do not stand between them, and strike Fen: he has less health, and if one falls both do."),
        };

        /// <summary>What nobody else does.</summary>
        public static string Craft(string id) => Texts.TryGetValue(id, out (string Craft, string Against) text) ? text.Craft : "";

        /// <summary>Its abilities take nothing but time.</summary>
        public static bool NeedsNoMana(Sim.Claimants.ClaimantDefinition d) => Array.IndexOf(d.Stats, Sim.Stats.StatId.MaxResource) < 0 && d.Leech <= 0f;

        /// <summary>What to do against it; a player who chooses them should know that too.</summary>
        public static string Against(string id) => Texts.TryGetValue(id, out (string Craft, string Against) text) ? text.Against : "";
    }
}
