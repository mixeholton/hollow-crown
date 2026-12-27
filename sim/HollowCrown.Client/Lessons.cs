using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What a lesson of the tutorial is about, in the order they come.</summary>
    public enum Lesson : byte
    {
        Walk,
        Strike,
        Learn,
        Cast,
        Buy,
        LastHits,
        Bulwark,
        Recall,
        /// <summary>All of it has been done.</summary>
        Over,
    }

    /// <summary>
    /// The tutorial (M10), before it is drawn: played in a practice match, one thing at a time, and the next comes when the
    /// player has done it. What was done is read off the snapshots, so the server need not know that anybody is learning.
    /// Something done ahead of its lesson counts, where it can be seen afterwards (an ability learned, a piece bought).
    /// The only thing it asks the match for is Levies, early enough to be there when they are needed.
    /// </summary>
    public sealed class Lessons
    {
        /// <summary>How long "done" stands before the next.</summary>
        public const double PraiseSeconds = 1.5;
        public const int WalkMetres = 8, Strikes = 3, LastHits = 3;
        private const int KitSlots = 4;
        private const float LongestStep = 2f; // more in one snapshot is no walking

        private readonly TeamSpawn[] _homes;
        private uint _tick;
        private Vec2 _at;
        private float _walked;
        private double _doneAt;
        private bool _called;

        public Lessons(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            _homes = new TeamSpawn[content.Map.Spawns.Count];
            for (int i = 0; i < _homes.Length; i++) _homes[i] = content.Map.Spawns[i];
        }

        public Lesson Now { get; private set; }
        /// <summary>The player has just done it; the next comes in a moment.</summary>
        public bool IsDone { get; private set; }
        /// <summary>How far one has come, of <see cref="Goal"/>.</summary>
        public int Progress { get; private set; }
        public int Goal => Now switch { Lesson.Walk => WalkMetres, Lesson.Strike => Strikes, Lesson.LastHits => LastHits, _ => 1 };
        /// <summary>Which it is, from 1, of <see cref="Count"/>.</summary>
        public int Number => Math.Min((int)Now + 1, Count);
        public static int Count => (int)Lesson.Over;
        /// <summary>Another number whenever anything here is another.</summary>
        public int Version { get; private set; }

        /// <summary>What it is called.</summary>
        public string Title => Now switch
        {
            Lesson.Walk => "Walk",
            Lesson.Strike => "Attack",
            Lesson.Learn => "Learn an ability",
            Lesson.Cast => "Use it",
            Lesson.Buy => "Buy something",
            Lesson.LastHits => "Earn gold",
            Lesson.Bulwark => "Attack a Bulwark",
            Lesson.Recall => "Go home",
            _ => "That is how it is played",
        };

        /// <summary>What to do and why. A word in square brackets is a <see cref="KeyTable"/> action: <see cref="Say"/> puts the key there.</summary>
        public string Text => Now switch
        {
            Lesson.Walk => "Right-click the ground, and you walk there. [CameraCentre] brings the camera back to you.",
            Lesson.Strike => "Right-click one of the three enemies ahead of you. You go as near as you must, and strike until you are told otherwise.",
            Lesson.Learn => "Each level gives a point. Click a gold + over your abilities to spend it, or hold [LevelUp] and press the ability's key.",
            Lesson.Cast => "Point at an enemy and press the ability's key: [Ability0], [Ability1], [Ability2] or [Ability3]. Rest the pointer on a button to read what it does.",
            Lesson.Buy => "Open the shop with [Shop]. What is best for you now stands at the right: one click buys it. In a real match the shop sells only at your fountain, or while you are dead.",
            Lesson.LastHits => "Levies march along the road, the first in half a minute or so. Strike the blow that kills an enemy one, and its gold is yours.",
            Lesson.Bulwark => "Follow your Levies to the enemy's Bulwark, the tower on the road, and strike it. It shoots Levies first: go in behind them, never alone. It hits harder the longer you stay. Too strong for you? Level 18 is at the left.",
            Lesson.Recall => "Press [Recall] and stand still for a few seconds: you are at your fountain, which heals you. Being hit breaks it off.",
            _ => "Break the Bulwarks along a road, then the Throne behind them: that wins the match. Stay and practise, or leave with [Cancel] and open a match with easy bots.",
        };

        /// <summary>What the match should be asked for, once; null for nothing.</summary>
        public PracticeAsk? TakeAsk(PracticeHud practice)
        {
            if (practice == null) throw new ArgumentNullException(nameof(practice));
            if (_called || Now < Lesson.Buy || !practice.IsShown) return null;
            _called = true;
            return practice.HasLevies ? (PracticeAsk?)null : PracticeAsk.LeviesOn;
        }

        /// <summary>On to the next without having done this one.</summary>
        public void Skip()
        {
            if (Now != Lesson.Over) Next();
        }

        /// <summary>The text with the names of the player's own keys in it.</summary>
        public static string Say(string text, Func<string, string> keyOf)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (keyOf == null) throw new ArgumentNullException(nameof(keyOf));
            for (int open; (open = text.IndexOf('[')) >= 0;)
            {
                int close = text.IndexOf(']', open);
                text = text.Substring(0, open) + keyOf(text.Substring(open + 1, close - open - 1)) + text.Substring(close + 1);
            }
            return text;
        }

        /// <summary>A newer snapshot, after the own panel has taken it in.</summary>
        public void Update(Snapshot snapshot, OwnHud hud)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (!hud.IsShown || Now == Lesson.Over || !Find(snapshot, hud.Id, out UnitView me)) return;
            if (_tick == 0) (_tick, _at) = (snapshot.Tick, me.Position);
            float step = Vec2.Distance(_at, me.Position);
            if (IsDone)
            {
                if (hud.MatchSeconds >= _doneAt + PraiseSeconds) Next();
            }
            else
            {
                int progress = Math.Min(Goal, Progress + Seen(snapshot, hud, in me, step));
                if (progress != Progress) (Progress, Version) = (progress, Version + 1);
                if (Progress >= Goal) (IsDone, _doneAt, Version) = (true, hud.MatchSeconds, Version + 1);
            }
            (_tick, _at) = (snapshot.Tick, me.Position);
        }

        private void Next()
        {
            Now++;
            (IsDone, Progress) = (false, 0);
            Version++;
        }

        /// <summary>How much further this snapshot brings the player.</summary>
        private int Seen(Snapshot snapshot, OwnHud hud, in UnitView me, float step)
        {
            switch (Now)
            {
                case Lesson.Walk:
                    if (step < LongestStep) _walked += step;
                    return (int)_walked - Progress;
                case Lesson.Learn:
                    for (int slot = 0; slot < KitSlots; slot++) if (hud.Ability(slot).Rank > 0) return 1;
                    return 0;
                case Lesson.Cast:
                    for (int i = 0; i < snapshot.CastCount; i++) if (snapshot.Cast(i).Source == me.Id && snapshot.Cast(i).Tick > _tick) return 1;
                    return 0;
                case Lesson.Buy:
                    foreach (var piece in hud.Held) if (piece != null) return 1;
                    return 0;
                case Lesson.Recall: return !me.IsDead && IsHome(in me) ? 1 : 0;
                default: return Blows(snapshot, me.Id);
            }
        }

        /// <summary>The own blows since the last snapshot that are what the lesson is about.</summary>
        private int Blows(Snapshot snapshot, UnitId me)
        {
            int count = 0;
            for (int i = 0; i < snapshot.StrikeCount; i++)
            {
                ref readonly StrikeView s = ref snapshot.Strike(i);
                if (s.Source != me || s.Tick <= _tick) continue;
                if (Now == Lesson.LastHits ? s.Gold > 0 : Now == Lesson.Strike || Find(snapshot, s.Target, out UnitView hit) && hit.Role == UnitRole.Structure) count++;
            }
            return count;
        }

        private bool IsHome(in UnitView me)
        {
            foreach (TeamSpawn home in _homes) if (home.Team == me.Team && Vec2.Distance(home.Position, me.Position) <= home.Radius) return true;
            return false;
        }

        private static bool Find(Snapshot snapshot, UnitId id, out UnitView unit)
        {
            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i].Id != id) continue;
                unit = snapshot[i];
                return true;
            }
            unit = default;
            return false;
        }
    }
}
