using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>A Claimant's animations (docs/THEME.md §5). Q to R are its ability slots 0 to 3.</summary>
    public enum Clip : byte
    {
        Idle,
        Run,
        Attack,
        Q,
        W,
        E,
        R,
        Stunned,
        Claim,
        Recall,
        Death,
    }

    /// <summary>How long one clip of a model is, and when in it the blow falls (attacks and abilities), in seconds.</summary>
    public readonly struct ClipTiming
    {
        public readonly float Length;
        public readonly float Blow;

        public ClipTiming(float length, float blow = 0f)
        {
            if (!(length > 0f) || !(blow >= 0f && blow < length)) throw new ArgumentOutOfRangeException(nameof(length));
            Length = length;
            Blow = blow;
        }
    }

    /// <summary>The timing of one model's clips, as its Blender script makes them, and how far a stride of its run goes.</summary>
    public sealed class ClipSet
    {
        public const int Count = (int)Clip.Death + 1;

        private readonly ClipTiming[] _timings;

        /// <param name="stride">Metres walked in one round of the run clip.</param>
        /// <param name="timings">One for each <see cref="Clip"/>, in order.</param>
        public ClipSet(float stride, params ClipTiming[] timings)
        {
            if (!(stride > 0f)) throw new ArgumentOutOfRangeException(nameof(stride));
            if (timings == null || timings.Length != Count) throw new ArgumentException($"{Count} clips", nameof(timings));
            Stride = stride;
            _timings = timings;
        }

        public float Stride { get; }
        public ClipTiming this[Clip clip] => _timings[(int)clip];

        /// <summary>art/blender/vesper_clips.py. Her abilities go off as the key is pressed: their clips begin at the blow.</summary>
        public static readonly ClipSet Vesper = new ClipSet(2.1f,
            new ClipTiming(2.4f), new ClipTiming(0.6f), new ClipTiming(32f / 30f, 8f / 30f),
            new ClipTiming(0.6f), new ClipTiming(0.7f), new ClipTiming(0.8f), new ClipTiming(1.2f),
            new ClipTiming(1.2f), new ClipTiming(2f), new ClipTiming(2f), new ClipTiming(1.3f));

        private const float Struck = 8f / 30f, Swing = 32f / 30f; // every attack's blow and length

        /// <summary>By content id; a unit without a set here has no model yet. Each is made by art/blender/&lt;name&gt;.py, which says the lengths.</summary>
        public static readonly IReadOnlyDictionary<string, ClipSet> ByUnit = new Dictionary<string, ClipSet>(StringComparer.Ordinal)
        {
            ["claimant.vesper"] = Vesper,
            ["claimant.brakka"] = Made(1.85f, idle: 2.4f, run: 0.6f, q: 21, w: 26, e: 26, r: 36, rBlow: 8),
            ["claimant.grael"] = Made(1.85f, idle: 2.4f, run: 0.6f, q: 22, w: 26, e: 27, r: 36),
            ["claimant.kesh"] = Made(2.2f, idle: 2f, run: 16f / 30f, q: 21, w: 16, e: 21, r: 30, rBlow: 6),
            ["claimant.mordaunt"] = Made(2f, idle: 3f, run: 22f / 30f, q: 24, w: 22, e: 21, r: 42, rBlow: 12, death: 1.4f),
            ["claimant.quill"] = Made(2.1f, idle: 2.4f, run: 0.6f, q: 21, w: 24, e: 18, r: 42, rBlow: 18),
            ["claimant.ilse"] = Made(2.15f, idle: 2.8f, run: 17f / 30f, q: 21, w: 20, e: 24, r: 30),
            ["claimant.rook"] = Made(1.95f, idle: 2.4f, run: 19f / 30f, q: 26, w: 21, e: 18, r: 45),
            ["claimant.sorrel"] = Made(1.9f, idle: 2.8f, run: 0.6f, q: 21, w: 22, e: 24, r: 38),
            ["claimant.wren"] = Made(1.7f, idle: 3.2f, run: 0.6f, q: 22, w: 28, e: 27, r: 40),
            ["claimant.tobias"] = Made(1.85f, idle: 3f, run: 20f / 30f, q: 24, w: 30, e: 30, eBlow: 6, r: 48, rBlow: 12),
            ["claimant.linnet"] = Made(2.2f, idle: 2.6f, run: 16f / 30f, q: 21, w: 18, e: 22, r: 33, rBlow: 5),
            ["claimant.ysolt"] = Made(1.8f, idle: 3.2f, run: 0.6f, q: 22, w: 28, e: 28, r: 54, rBlow: 15),
            ["claimant.gawen"] = Made(2f, idle: 3f, run: 0.6f, q: 30, qBlow: 8, w: 22, e: 30, r: 42, rBlow: 12),
            ["claimant.blaise"] = Made(2f, idle: 2.8f, run: 0.6f, q: 22, w: 26, e: 28, r: 42, rBlow: 9),
            ["claimant.bram"] = Made(1.85f, idle: 2.8f, run: 20f / 30f, q: 27, qBlow: 8, w: 24, e: 24, r: 40, rBlow: 12),
            ["claimant.lenore"] = Made(2.05f, idle: 2.8f, run: 17f / 30f, q: 26, qBlow: 6, w: 22, e: 24, r: 42, rBlow: 12),
            ["claimant.aldous"] = Made(1.8f, idle: 3f, run: 0.6f, q: 24, w: 26, wBlow: 6, e: 26, r: 42, rBlow: 12),
            ["claimant.maud"] = Made(2.15f, idle: 2.4f, run: 17f / 30f, q: 21, w: 24, wBlow: 6, e: 19, r: 36, rBlow: 9),
            ["claimant.perrin"] = Made(2f, idle: 3f, run: 17f / 30f, q: 23, w: 26, e: 24, r: 42, rBlow: 12),
            ["claimant.wat"] = Made(1.85f, idle: 3f, run: 20f / 30f, q: 24, qBlow: 6, w: 26, e: 26, r: 42, rBlow: 9),
            ["claimant.piers"] = Made(2.05f, idle: 2.6f, run: 16f / 30f, q: 24, qBlow: 5, w: 21, e: 18, r: 36),
            ["claimant.lambert"] = Made(2f, idle: 2.8f, run: 17f / 30f, q: 26, qBlow: 5, w: 26, wBlow: 6, e: 22, r: 42, rBlow: 9),
            ["claimant.corvin"] = Made(2.2f, idle: 2.6f, run: 16f / 30f, q: 21, qBlow: 5, w: 22, e: 19, r: 36, rBlow: 6),
            ["claimant.edith"] = Made(1.95f, idle: 3.2f, run: 18f / 30f, q: 26, qBlow: 6, w: 26, e: 24, r: 42, rBlow: 9),
            ["claimant.hob"] = Made(1.85f, idle: 3f, run: 20f / 30f, q: 26, qBlow: 6, w: 24, e: 27, eBlow: 8, r: 42, rBlow: 11),
            ["claimant.rolf"] = Made(2f, idle: 2.8f, run: 18f / 30f, q: 24, qBlow: 6, w: 24, e: 20, r: 42, rBlow: 11),
            ["claimant.emeric"] = Made(2.15f, idle: 2.6f, run: 16f / 30f, q: 22, qBlow: 5, w: 28, wBlow: 8, e: 22, eBlow: 5, r: 40, rBlow: 9),
            ["claimant.rafe"] = Made(2.05f, idle: 2.6f, run: 17f / 30f, q: 24, qBlow: 6, w: 24, e: 21, eBlow: 5, r: 40),
            ["claimant.joan"] = Made(1.8f, idle: 2.8f, run: 17f / 30f, q: 32, qBlow: 12, w: 23, wBlow: 5, e: 21, r: 40, rBlow: 8),
            ["claimant.osric"] = Made(1.95f, idle: 3f, run: 19f / 30f, q: 26, qBlow: 6, w: 24, e: 21, r: 42, rBlow: 11),
            ["claimant.wilmot"] = Made(1.95f, idle: 3.2f, run: 20f / 30f, q: 26, qBlow: 6, w: 28, wBlow: 8, e: 30, eBlow: 9, r: 42, rBlow: 11),
            ["claimant.isolde"] = Made(1.95f, idle: 3f, run: 18f / 30f, q: 24, qBlow: 6, w: 22, wBlow: 5, e: 22, eBlow: 3, r: 38, rBlow: 9),
            ["claimant.fulk"] = Made(2.15f, idle: 2.6f, run: 17f / 30f, q: 24, qBlow: 5, w: 24, e: 24, r: 38, rBlow: 11),
            ["claimant.agnes"] = Made(1.8f, idle: 2.8f, run: 17f / 30f, q: 27, qBlow: 8, w: 23, e: 22, eBlow: 5, r: 40, rBlow: 8),
            ["claimant.cuthbert"] = Made(1.85f, idle: 3f, run: 19f / 30f, q: 27, qBlow: 8, w: 24, wBlow: 6, e: 24, r: 38, rBlow: 9),
            ["claimant.dunstan"] = Made(2f, idle: 3f, run: 19f / 30f, q: 26, qBlow: 6, w: 24, wBlow: 5, e: 22, r: 42, rBlow: 11),
            ["claimant.cecily"] = Made(1.95f, idle: 2.8f, run: 18f / 30f, q: 25, qBlow: 6, w: 23, wBlow: 5, e: 22, r: 43, rBlow: 14),
            ["claimant.tamsin"] = Made(2.1f, idle: 2.4f, run: 15f / 30f, q: 24, qBlow: 6, w: 22, e: 21, r: 36),
            ["claimant.beatrice"] = Made(1.8f, idle: 2.8f, run: 17f / 30f, q: 24, w: 25, wBlow: 6, e: 23, eBlow: 5, r: 40, rBlow: 8),
            ["claimant.godwin"] = Made(2f, idle: 3.2f, run: 20f / 30f, q: 25, qBlow: 6, w: 27, wBlow: 6, e: 25, r: 40, rBlow: 11),
            ["claimant.hedda"] = Made(2.2f, idle: 2.6f, run: 16f / 30f, q: 22, qBlow: 5, w: 27, e: 21, r: 36, rBlow: 6),
            ["claimant.griselda"] = Made(1.95f, idle: 2.8f, run: 16f / 30f, q: 25, qBlow: 6, w: 27, wBlow: 6, e: 24, eBlow: 5, r: 40, rBlow: 11),
            ["claimant.ambrose"] = Made(2f, idle: 2.8f, run: 16f / 30f, q: 25, qBlow: 6, w: 25, wBlow: 6, e: 21, r: 39, rBlow: 12),
            ["claimant.gisela"] = Made(1.85f, idle: 2.6f, run: 17f / 30f, q: 25, qBlow: 5, w: 26, wBlow: 6, e: 23, r: 38, rBlow: 9),
            ["claimant.hugh"] = Made(2.05f, idle: 3f, run: 18f / 30f, q: 26, qBlow: 6, w: 23, e: 24, r: 38, rBlow: 6),
            ["claimant.nell"] = Made(2.2f, idle: 2.6f, run: 16f / 30f, q: 21, qBlow: 5, w: 22, wBlow: 5, e: 20, r: 37, rBlow: 9),
            ["claimant.pell"] = Made(2.05f, idle: 2.4f, run: 17f / 30f, q: 24, qBlow: 6, w: 24, wBlow: 5, e: 24, r: 38, rBlow: 11),
            ["claimant.osmund"] = Made(2.05f, idle: 3f, run: 18f / 30f, q: 26, qBlow: 6, w: 24, e: 21, r: 41, rBlow: 12),
            ["claimant.ursel"] = Made(2f, idle: 3f, run: 20f / 30f, q: 25, qBlow: 6, w: 26, wBlow: 5, e: 24, r: 39, rBlow: 11),
            ["claimant.odo"] = Made(2f, idle: 3.2f, run: 21f / 30f, q: 26, qBlow: 6, w: 24, wBlow: 6, e: 24, r: 42, rBlow: 15),
            ["claimant.ingram"] = Made(2f, idle: 3.2f, run: 21f / 30f, q: 27, qBlow: 6, w: 28, wBlow: 8, e: 26, r: 40, rBlow: 9),
            ["claimant.tibb"] = Made(2.25f, idle: 2.2f, run: 15f / 30f, q: 23, qBlow: 3, w: 22, wBlow: 5, e: 21, r: 36, rBlow: 6),
            ["claimant.gerta"] = Made(1.85f, idle: 3f, run: 18f / 30f, q: 25, qBlow: 6, w: 27, wBlow: 5, e: 24, eBlow: 5, r: 39, rBlow: 11),
            ["claimant.alard"] = Made(2.2f, idle: 3.2f, run: 18f / 30f, q: 26, qBlow: 6, w: 23, e: 21, r: 38, rBlow: 9),
            ["claimant.barnaby"] = Made(1.95f, idle: 2.8f, run: 17f / 30f, q: 26, qBlow: 6, w: 24, e: 23, r: 38, rBlow: 11),
            ["claimant.sidony"] = Made(2f, idle: 2.8f, run: 17f / 30f, q: 24, w: 24, wBlow: 6, e: 20, r: 40, rBlow: 9),
            ["claimant.florian"] = Made(2.1f, idle: 3f, run: 17f / 30f, q: 24, qBlow: 3, w: 26, wBlow: 5, e: 26, r: 42, rBlow: 8),
            ["claimant.duke"] = Made(1.7f, idle: 2.4f, run: 13f / 30f, q: 22, qBlow: 5, w: 20, e: 22, r: 38, rBlow: 12),
            ["body.duke_belly"] = Made(1.6f, idle: 2.8f, run: 14f / 30f, q: 22, qBlow: 5, w: 20, e: 22, r: 38, rBlow: 12),
            ["body.duke_boots"] = Made(1.8f, idle: 2.2f, run: 12f / 30f, q: 22, qBlow: 5, w: 20, e: 22, r: 38, rBlow: 12),
            ["claimant.mags"] = Made(1.7f, idle: 2.6f, run: 14f / 30f, q: 24, qBlow: 6, w: 24, wBlow: 5, e: 22, r: 40, rBlow: 12),
            ["claimant.fitch"] = Made(1.7f, idle: 2.4f, run: 13f / 30f, q: 23, qBlow: 6, w: 22, e: 21, r: 38, rBlow: 8),
            ["claimant.capel"] = Made(2f, idle: 3f, run: 17f / 30f, q: 23, qBlow: 5, w: 24, e: 25, eBlow: 6, r: 38, rBlow: 6),
            ["body.fen"] = Made(1.95f, idle: 2.4f, run: 16f / 30f, q: 26, qBlow: 6, w: 27, wBlow: 6, e: 24, r: 42, rBlow: 15),
            ["claimant.mabel"] = Made(1.8f, idle: 3f, run: 17f / 30f, q: 25, qBlow: 5, w: 26, e: 24, eBlow: 6, r: 39, rBlow: 8),
        };

        /// <summary>A set of those that share art/blender/moves.py; the abilities' lengths and blows in frames, 30 a second.</summary>
        private static ClipSet Made(float stride, float idle, float run, int q, int w, int e, int r, int qBlow = 0, int wBlow = 0, int eBlow = 0, int rBlow = 0, float death = 1.3f) => new ClipSet(stride,
            new ClipTiming(idle), new ClipTiming(run), new ClipTiming(Swing, Struck),
            new ClipTiming(q / 30f, qBlow / 30f), new ClipTiming(w / 30f, wBlow / 30f), new ClipTiming(e / 30f, eBlow / 30f), new ClipTiming(r / 30f, rBlow / 30f),
            new ClipTiming(1.2f), new ClipTiming(2f), new ClipTiming(2f), new ClipTiming(death));
    }

    /// <summary>What to show of a unit now: a clip at a time in it, and while one goes over into the next, the one before.</summary>
    public struct ClipPose
    {
        public Clip Clip;
        /// <summary>Seconds into it, from 0 to its length.</summary>
        public float Time;
        public Clip From;
        public float FromTime;
        /// <summary>The share of <see cref="Clip"/>, from 0 to 1; the rest is <see cref="From"/>'s.</summary>
        public float Weight;
        /// <summary>
        /// How much its legs run while the rest of it strikes or casts, 0 to 1, and how far into the run they are. 0 when
        /// all of it runs, or stands.
        /// </summary>
        public float Legs;
        public float LegsTime;
        /// <summary>False once a fallen one has lain long enough: it is taken away until it returns.</summary>
        public bool Shown;
        /// <summary>How much of a fallen one has gone into the ground, 0 to 1 (<see cref="Topple.Sunk"/>).</summary>
        public float Sunk;
    }

    /// <summary>
    /// Says which clip shows what a unit does, from the acts the server tells (docs/BLUEPRINT.md §3). A clip follows the
    /// act's own clock, never its own: however late the act was heard of, the blow is seen when it falls. A wind-up
    /// stretches the clip's first part to its length, whatever the attack speed; walking breaks off what follows a
    /// blow, as it does in the rules. Whoever strikes or casts on the way does it over running legs. The run goes round by the ground covered, so feet do not slide. One a scene; no
    /// allocation after construction.
    /// </summary>
    public sealed class UnitClips
    {
        /// <summary>Seconds one clip takes to go over into the next.</summary>
        public const float FadeSeconds = 0.1f;
        /// <summary>Seconds a cast that went off at once is seen on somebody walking.</summary>
        public const float WalkingCastSeconds = 0.25f;
        /// <summary>Metres a second above which it runs, and below which it stands again.</summary>
        public const float RunsAbove = 0.8f, StandsBelow = 0.4f;
        /// <summary>Seconds over which its speed is evened out: positions come 30 times a second, frames oftener.</summary>
        private const float SpeedSeconds = 0.06f;

        private struct Track
        {
            public UnitId Id;
            public Vec2 Position;
            public float Speed;
            public bool Runs;
            public float RunTime;
            public bool Dead;
            public double DeadSince;
            public double ChangedAt;
            public ClipPose Pose;
        }

        private readonly Track[] _tracks = new Track[Snapshot.MaxUnits];
        private double _last = double.NaN;

        /// <summary>Call once a frame, before asking for poses. <paramref name="now"/> is the frame's time in seconds.</summary>
        public void Begin(double now)
        {
            Elapsed = double.IsNaN(_last) ? 0f : (float)Math.Max(0, now - _last);
            _last = now;
        }

        private float Elapsed { get; set; }

        /// <summary>The pose of <paramref name="u"/> this frame. Ask once a frame for each unit drawn.</summary>
        /// <param name="size">How big it is drawn (<see cref="UnitLook.Size"/>): longer legs, longer strides.</param>
        public ref readonly ClipPose Pose(in SceneUnit u, ClipSet set, float size = 1f)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            ref Track t = ref _tracks[u.Id.Index];
            double now = _last;
            bool fresh = t.Id != u.Id;
            if (fresh)
            {
                t = default;
                t.Id = u.Id;
                t.Position = u.Position;
                t.Dead = u.Dead;
                t.DeadSince = double.NegativeInfinity; // one first seen dead fell before
            }
            else if (u.Dead && !t.Dead) t.DeadSince = now;
            bool returns = t.Dead && !u.Dead;
            t.Dead = u.Dead;
            Walk(ref t, in u, set, set.Stride * size);

            Clip clip = Choose(in t, in u, set, now, out float time);
            if (fresh || returns) // nothing to go over from
            {
                t.Pose = new ClipPose { Clip = clip, From = clip, Weight = 1f };
                t.ChangedAt = double.NegativeInfinity;
            }
            else if (clip != t.Pose.Clip)
            {
                t.Pose.From = t.Pose.Clip;
                t.Pose.FromTime = t.Pose.Time;
                t.Pose.Clip = clip;
                t.ChangedAt = now;
            }
            t.Pose.Time = time;
            t.Pose.Weight = (float)Math.Min(1, (now - t.ChangedAt) / FadeSeconds);
            bool onTheWay = t.Runs && clip >= Clip.Attack && clip <= Clip.R;
            t.Pose.Legs = fresh || returns ? onTheWay ? 1f : 0f : Math.Clamp(t.Pose.Legs + (onTheWay ? Elapsed : -Elapsed) / FadeSeconds, 0f, 1f);
            if (t.Runs) t.Pose.LegsTime = t.RunTime;
            t.Pose.Shown = !u.Dead || Topple.Shown(now - t.DeadSince, set[Clip.Death].Length);
            t.Pose.Sunk = u.Dead ? Topple.Sunk(now - t.DeadSince, set[Clip.Death].Length) : 0f;
            return ref t.Pose;
        }

        private void Walk(ref Track t, in SceneUnit u, ClipSet set, float stride)
        {
            float distance = u.Snapped ? 0f : Vec2.Distance(u.Position, t.Position);
            t.Position = u.Position;
            if (Elapsed <= 0f) return;
            t.Speed += (distance / Elapsed - t.Speed) * Math.Min(1f, Elapsed / SpeedSeconds);
            t.Runs = t.Speed > (t.Runs ? StandsBelow : RunsAbove);
            ClipTiming run = set[Clip.Run];
            t.RunTime = t.Runs ? (t.RunTime + distance / stride * run.Length) % run.Length : 0f;
        }

        private static Clip Choose(in Track t, in SceneUnit u, ClipSet set, double now, out float time)
        {
            if (u.Dead)
            {
                time = (float)Math.Min(set[Clip.Death].Length, now - t.DeadSince);
                return Clip.Death;
            }
            if (u.Stunned) return Round(Clip.Stunned, now, set, out time);
            switch (u.Act)
            {
                case ActKind.Recall:
                    return Round(Clip.Recall, u.ActAge, set, out time);
                case ActKind.Claim:
                    return Round(Clip.Claim, u.ActAge, set, out time);
                case ActKind.Attack:
                    // The rest of the cycle goes at the wind-up's pace: a quick attacker is quick to the end of it.
                    if (Struck(in u, set[Clip.Attack], t.Runs ? u.ActWindup : float.PositiveInfinity, inStep: true, out time)) return Clip.Attack;
                    break;
                case ActKind.Cast when Borrowed(u.ActSlot) <= Clip.R - Clip.Q:
                    Clip cast = Clip.Q + (byte)Borrowed(u.ActSlot);
                    float until = !t.Runs ? float.PositiveInfinity : u.ActWindup > 0f ? u.ActWindup : WalkingCastSeconds;
                    if (Struck(in u, set[cast], until, inStep: false, out time)) return cast;
                    break;
            }
            if (t.Runs)
            {
                time = t.RunTime;
                return Clip.Run;
            }
            return Round(Clip.Idle, now + u.Id.Index * 0.37, set, out time); // no two breathe as one
        }

        /// <summary>The slot whose movement a cast has: what two make has that of one of the two, each of the three another.</summary>
        internal static int Borrowed(int slot) => !AbilitySlots.IsPair(slot) ? slot : slot == AbilitySlots.FirstPair ? 0 : slot == AbilitySlots.FirstPair + 1 ? 2 : 1;

        /// <summary>Where an act's clip is, its blow on the act's own; false once it is over or <paramref name="until"/> has passed.</summary>
        private static bool Struck(in SceneUnit u, ClipTiming clip, float until, bool inStep, out float time)
        {
            float pace = u.ActWindup > 0f ? clip.Blow / u.ActWindup : 1f;
            time = u.ActAge < u.ActWindup ? u.ActAge * pace : clip.Blow + (u.ActAge - u.ActWindup) * (inStep && pace > 0f ? pace : 1f);
            return time < clip.Length && u.ActAge <= until;
        }

        private static Clip Round(Clip clip, double seconds, ClipSet set, out float time)
        {
            time = (float)(seconds % set[clip].Length);
            return clip;
        }
    }
}
