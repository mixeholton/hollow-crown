using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Predicts where the client's own Claimant walks before the server says so (docs/BLUEPRINT.md §3, rewind and
    /// replay). Each snapshot gives a base: the Claimant's place, order and speed after the server's tick, and the
    /// last input frame the server had applied by then. On top of it the frames the server has not applied yet are
    /// replayed at the ticks they are expected to apply, each tick stepped as the server's movement system steps it:
    /// the same grid search, the same corners, the leftover distance carried round each one. A move order, an
    /// attack-move with no target yet, a stop and a recall are predicted, and a cast when the caller can say how long it
    /// stands for it, or walks on slowly (<see cref="CastForecast"/>); a chase, a claim or any other cast depend on other
    /// units, so the Claimant is held where the snapshot put it (<see cref="Predicting"/> false). A dash or knockback,
    /// a stun or death hold it too, until a snapshot shows it free.
    /// <para>
    /// The search's corners depend on where it starts, so a route is planned once, when its order first applies in a
    /// replay, kept with that frame, and kept on as the base's route when the server acknowledges the frame: a later
    /// snapshot finds the Claimant's place on it rather than planning again from a point the server never planned
    /// from. Nothing here allocates once a route's corners have fitted the search's list.
    /// </para>
    /// </summary>
    public sealed class MovePredictor
    {
        /// <summary>As many frames as a session keeps unacknowledged.</summary>
        public const int MaxPending = ClientSession.MaxPendingFrames;
        /// <summary>A snapshot's place further than this from the kept route means the server walks another one: plan again.</summary>
        public const float RouteTolerance = 0.05f;

        private const float StepSeconds = (float)SimInfo.SecondsPerTick;

        /// <summary>A route as <see cref="UnitPath"/> keeps one, with where and when it was planned from.</summary>
        private sealed class Route
        {
            public readonly Vec2[] Corners = new Vec2[UnitPath.Capacity];
            public int Count, Next, Revision;
            public Vec2 Start, Goal;
            public bool Valid, Complete;
            public long Tick;

            public bool HasCorner => Valid && Next < Count;

            public void Set(Vec2 start, Vec2 goal, List<Vec2> corners, int revision, long tick)
            {
                Count = Math.Min(corners.Count, UnitPath.Capacity);
                for (int i = 0; i < Count; i++) Corners[i] = corners[i];
                Complete = corners.Count <= UnitPath.Capacity;
                Next = 0;
                Start = start;
                Goal = goal;
                Revision = revision;
                Tick = tick;
                Valid = true;
            }

            public void CopyFrom(Route other)
            {
                Count = other.Count;
                Array.Copy(other.Corners, Corners, Count);
                Next = other.Next;
                Revision = other.Revision;
                Start = other.Start;
                Goal = other.Goal;
                Valid = other.Valid;
                Complete = other.Complete;
                Tick = other.Tick;
            }

            public void Clear()
            {
                Valid = Complete = false;
                Count = Next = 0;
            }
        }

        private sealed class Frame
        {
            public ushort Sequence;
            public long Tick;
            public UnitOrder Order;
            /// <summary>Ticks it stands for a cast; 0 for any other order, and for a cast whose length is not known.</summary>
            public int Stands;
            /// <summary>It does not quite stand: it goes on slowly.</summary>
            public bool WalksOn;
            /// <summary>Another order of the same frame, for when that cast is over.</summary>
            public UnitOrder Then;
            public bool HasThen;
            public readonly Route Route = new Route();
        }

        /// <summary>A wind-up being stood out: until when, and the order that follows it.</summary>
        private struct Stand
        {
            public long Until;
            public UnitOrder After;
            /// <summary>Slowly on with it already.</summary>
            public bool WalksOn;
            public bool Active => Until > 0;
        }

        private readonly NavGrid _nav;
        private readonly Frame[] _frames = new Frame[MaxPending];
        private int _first, _count;
        private readonly List<Vec2> _corners = new List<Vec2>(256);

        private bool _hasBase;
        private long _baseTick;
        private ushort _ack;
        private Vec2 _basePosition, _baseFacing;
        private UnitOrder _baseOrder;
        private float _speed;
        private bool _canMove, _displaced, _dead;
        private Stand _baseStand;
        private readonly Route _baseRoute = new Route();

        // The replay's walker.
        private readonly Route _walk = new Route();
        private UnitOrder _order;

        public MovePredictor(NavGrid nav)
        {
            _nav = nav ?? throw new ArgumentNullException(nameof(nav));
            for (int i = 0; i < MaxPending; i++) _frames[i] = new Frame();
        }

        /// <summary>The tick the last <see cref="Predict"/> was for.</summary>
        public long Tick { get; private set; }
        /// <summary>Where the Claimant is predicted to stand after <see cref="Tick"/>.</summary>
        public Vec2 Position { get; private set; }
        /// <summary>The way it is predicted to face (a unit vector).</summary>
        public Vec2 Facing { get; private set; } = new Vec2(1f, 0f);
        /// <summary>
        /// False while the Claimant is held where the latest snapshot put it because its steps cannot be predicted:
        /// dead, displaced, chasing, casting or claiming. Also false before the first snapshot.
        /// </summary>
        public bool Predicting { get; private set; }
        /// <summary>True once a snapshot has given a base.</summary>
        public bool HasBase => _hasBase;
        /// <summary>The tick of the snapshot the prediction starts from.</summary>
        public long BaseTick => _baseTick;
        /// <summary>Frames sent with an order that the server has not acknowledged yet.</summary>
        public int PendingCount => _count;

        /// <summary>Forgets every frame and the base: a new Claimant, or a session joined again.</summary>
        public void Reset()
        {
            _first = _count = 0;
            _hasBase = false;
            _baseStand = default;
            _baseRoute.Clear();
            Predicting = false;
        }

        /// <summary>
        /// Records <paramref name="command"/>, sent in input frame <paramref name="sequence"/> and expected to apply on
        /// server tick <paramref name="tick"/>. Only commands that change the order count (a later one in the same
        /// frame replaces an earlier one, as the server applies them in turn); false for the rest, and for a frame the
        /// server has already acknowledged or older than the newest one recorded.
        /// </summary>
        /// <param name="castStands">For a cast, how long the Claimant stands for it (<see cref="CastForecast.StandTicks"/>).
        /// One without a wind-up changes no order, so it is not recorded.</param>
        /// <param name="walksOn">It goes on slowly meanwhile (<see cref="CastForecast.WalksOn"/>).</param>
        public bool Issue(ushort sequence, long tick, in Command command, int castStands = CastForecast.Unknown, bool walksOn = false)
        {
            if (!ToOrder(in command, out UnitOrder order)) return false;
            if (order.Type == OrderType.Cast && castStands == 0) return false;
            int stands = order.Type == OrderType.Cast ? Math.Max(0, castStands) : 0;
            if (_hasBase && !IsNewer(sequence, _ack)) return false;
            if (_count > 0)
            {
                Frame newest = At(_count - 1);
                if (newest.Sequence == sequence)
                {
                    if (newest.Stands > 0 && order.Type != OrderType.None)
                    {
                        if (order.Type == OrderType.Cast) return true; // it waits for the one before
                        newest.Then = order;
                        newest.HasThen = true;
                        return true;
                    }
                    newest.HasThen = stands > 0; // the order this frame gave before the cast is taken up again after it
                    if (newest.HasThen) newest.Then = Resumed(newest.Order);
                    newest.Order = order;
                    newest.Stands = stands;
                    newest.WalksOn = walksOn;
                    newest.Route.Clear();
                    return true;
                }
                if (!IsNewer(sequence, newest.Sequence)) return false;
            }
            if (_count == MaxPending)
            {
                _first = (_first + 1) % MaxPending; // the session has given that frame up too
                _count--;
            }
            Frame f = At(_count++);
            f.Sequence = sequence;
            f.Tick = tick;
            f.Order = order;
            f.Stands = stands;
            f.WalksOn = walksOn;
            f.HasThen = false;
            f.Route.Clear();
            return true;
        }

        /// <summary>
        /// Takes the base from <paramref name="snapshot"/>: the Claimant's view and private block in it, and its input
        /// acknowledgement. False, changing nothing, if the snapshot is not newer than the base or does not carry the
        /// Claimant's private block.
        /// </summary>
        public bool Reconcile(Snapshot snapshot, UnitId claimant)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            for (int i = 0; i < snapshot.PrivateCount; i++)
            {
                ClaimantPrivate p = snapshot.Private(i);
                ref readonly UnitView v = ref snapshot[p.View];
                if (v.Id != claimant) continue;
                return Reconcile(snapshot.Tick, snapshot.InputAck, v.Position, Quantize.FromAngle(v.Facing), p, v.IsDead, v.CastingSlot(snapshot.Tick) >= 0);
            }
            return false;
        }

        /// <summary>
        /// Takes a base: the Claimant after server tick <paramref name="tick"/>, by when the server had applied every
        /// frame up to <paramref name="ack"/>. Acknowledged frames are dropped; the newest one's route becomes the
        /// base's when the server walks to the same point. False, changing nothing, unless the tick is newer than the
        /// base's.
        /// </summary>
        /// <param name="casting">A wind-up is running: the Claimant stands until it is over.</param>
        public bool Reconcile(long tick, ushort ack, Vec2 position, Vec2 facing, ClaimantPrivate claimant, bool dead, bool casting = false)
        {
            if (claimant == null) throw new ArgumentNullException(nameof(claimant));
            if (_hasBase && tick <= _baseTick) return false;

            Frame? applied = null;
            UnitOrder was = _baseOrder;
            while (_count > 0 && !IsNewer(At(0).Sequence, ack))
            {
                applied = At(0);
                Apply(applied, applied.Tick, ref was, ref _baseStand);
                _first = (_first + 1) % MaxPending;
                _count--;
            }

            _hasBase = true;
            _baseTick = tick;
            _ack = ack;
            _basePosition = position;
            _baseFacing = facing;
            _baseOrder = Order(claimant);
            if (!casting) _baseStand = default;
            // A wind-up no frame told of (the first snapshot, say) ends when a snapshot says so.
            else if (!_baseStand.Active) _baseStand.Until = long.MaxValue;
            _speed = claimant.MoveSpeed;
            _canMove = claimant.CanMove;
            _displaced = claimant.Displaced;
            _dead = dead;

            UnitOrder walk = _baseStand.Active ? _baseStand.After : _baseOrder;
            if (dead || _displaced || !Walks(walk))
            {
                _baseRoute.Clear(); // the server's route is gone, or is a chase's
                return true;
            }
            Vec2 goal = walk.Point;
            int revision = _nav.Revision;
            // Reading the frame's slot is safe: nothing is written to it before the next Issue.
            if (applied != null && applied.Route.Valid && applied.Route.Goal == goal && applied.Route.Revision == revision)
                _baseRoute.CopyFrom(applied.Route);
            else if (!(_baseRoute.Valid && _baseRoute.Goal == goal && _baseRoute.Revision == revision))
                _baseRoute.Clear();
            if (_baseRoute.Valid && !Locate(_baseRoute, position)) _baseRoute.Clear();
            return true;
        }

        /// <summary>
        /// Predicts the Claimant after server tick <paramref name="tick"/>: from the base, every frame recorded applied
        /// at its tick and every tick stepped. Sets <see cref="Position"/>, <see cref="Facing"/> and
        /// <see cref="Predicting"/>.
        /// </summary>
        public void Predict(long tick)
        {
            Tick = tick;
            if (!_hasBase)
            {
                Predicting = false;
                return;
            }
            Position = _basePosition;
            Facing = _baseFacing;
            if (_dead || _displaced)
            {
                Predicting = false;
                return;
            }

            _order = _baseOrder;
            Stand stand = _baseStand;
            _walk.CopyFrom(_baseRoute);
            Route? owner = _baseRoute; // where a route planned on the tick its order applied is kept
            long appliedAt = _baseTick + 1;
            int next = 0;
            for (long t = _baseTick + 1; t <= tick; t++)
            {
                while (next < _count && At(next).Tick <= t)
                {
                    Frame f = At(next++);
                    Apply(f, t, ref _order, ref stand);
                    owner = f.Route;
                    appliedAt = t;
                }
                bool standing = stand.Active && t < stand.Until;
                if (stand.Active && !standing)
                {
                    _order = stand.After;
                    stand = default;
                    appliedAt = t;
                }
                if (standing && !stand.WalksOn) continue;

                if (!_nav.IsOpen(Position))
                {
                    if (_nav.TryNearestOpen(Position, out Vec2 open)) Position = open;
                    _walk.Clear();
                }
                if (!_canMove || !Walks(standing ? stand.After : _order)) continue;
                Route? keep = t == appliedAt ? owner : null;
                if (standing)
                {
                    Vec2 facing = Facing; // its eyes stay on what it aims at
                    Step(ref stand.After, CastRules.WalkingPace, t, keep);
                    Facing = facing;
                }
                else Step(ref _order, 1f, t, keep);
            }
            Predicting = stand.Active ? stand.Until < long.MaxValue && (!stand.WalksOn || Predictable(stand.After)) : Predictable(_order);
        }

        /// <summary>
        /// What frame <paramref name="f"/> does on <paramref name="tick"/>, as <see cref="Unit.Give"/> and the casting
        /// system have it: an order given during a wind-up waits for its end, and only a stop ends it early.
        /// </summary>
        private static void Apply(Frame f, long tick, ref UnitOrder order, ref Stand stand)
        {
            if (stand.Active && f.Order.Type != OrderType.None)
            {
                if (f.Order.Type != OrderType.Cast) stand.After = f.Order;
                else if (f.HasThen) stand.After = f.Then;
                return;
            }
            UnitOrder before = order;
            order = f.Order;
            stand = default;
            if (f.Stands == 0) return;
            stand.Until = tick + f.Stands;
            stand.WalksOn = f.WalksOn;
            stand.After = f.HasThen ? f.Then : Resumed(before);
        }

        /// <summary>What a Claimant with <paramref name="order"/> goes on with after a cast on the spot.</summary>
        private static UnitOrder Resumed(in UnitOrder order) =>
            order.Type == OrderType.Move || order.Type == OrderType.Attack || order.Type == OrderType.AttackMove ? order : UnitOrder.None;

        /// <summary>One tick of a walk to the order's point, as <c>MovementSystem.MoveToPoint</c> takes it.</summary>
        private void Step(ref UnitOrder order, float pace, long tick, Route? keep)
        {
            float step = _speed * pace * StepSeconds;
            if (step <= 0f) return;
            Vec2 goal = order.Point;
            int revision = _nav.Revision;
            bool planned = _walk.Valid && _walk.Goal == goal && _walk.Revision == revision && _walk.HasCorner;
            if (!planned)
            {
                if (keep != null && keep.Valid && keep.Tick == tick && keep.Goal == goal && keep.Revision == revision && keep.Next == 0)
                {
                    _walk.CopyFrom(keep);
                }
                else if (_nav.TryFindPath(Position, goal, _corners))
                {
                    _walk.Set(Position, goal, _corners, revision, tick);
                    keep?.CopyFrom(_walk);
                }
                else
                {
                    order = UnitOrder.None; // nowhere to go
                    _walk.Clear();
                    return;
                }
            }

            if (Walk(step) && _walk.Complete)
            {
                order = UnitOrder.None;
                _walk.Clear();
            }
        }

        /// <summary>As <c>MovementSystem.WalkPath</c>: up to <paramref name="distance"/> through the corners.</summary>
        private bool Walk(float distance)
        {
            Vec2 position = Position, facing = Facing;
            while (distance > 0f && _walk.HasCorner)
            {
                Vec2 corner = _walk.Corners[_walk.Next];
                Vec2 toCorner = corner - position;
                float length = toCorner.Length;
                if (length > 0f) facing = toCorner * (1f / length);
                if (length <= distance)
                {
                    position = corner;
                    distance -= length;
                    _walk.Next++;
                }
                else
                {
                    position += facing * distance;
                    distance = 0f;
                }
            }
            Position = position;
            Facing = facing;
            return !_walk.HasCorner;
        }

        /// <summary>
        /// Points the route at the corner the server is walking toward from <paramref name="position"/>: the end of the
        /// nearest leg, or past it when that corner is reached. At the last corner of a route longer than a path holds
        /// that matters: the server stopped there and plans the rest next tick, a full step, which a corner still
        /// ahead would cost the walk. False if no leg is within <see cref="RouteTolerance"/>.
        /// </summary>
        private static bool Locate(Route route, Vec2 position)
        {
            float best = float.MaxValue;
            int next = -1;
            Vec2 from = route.Start;
            for (int i = 0; i < route.Count; i++)
            {
                Vec2 to = route.Corners[i];
                Vec2 leg = to - from;
                Vec2 off = position - from;
                float lengthSq = leg.LengthSquared;
                float t = lengthSq > 0f ? Math.Clamp((off.X * leg.X + off.Y * leg.Y) / lengthSq, 0f, 1f) : 1f;
                float distance = Vec2.Distance(position, from + leg * t);
                if (distance < best)
                {
                    best = distance;
                    next = t >= 1f ? i + 1 : i;
                }
                from = to;
            }
            if (next < 0 || best > RouteTolerance) return false;
            route.Next = next;
            return true;
        }

        private Frame At(int index) => _frames[(_first + index) % MaxPending];

        /// <summary>True if frame <paramref name="a"/> comes after <paramref name="b"/>, the numbers wrapping.</summary>
        private static bool IsNewer(ushort a, ushort b)
        {
            int ahead = (ushort)(a - b);
            return ahead != 0 && ahead < 0x8000;
        }

        private static bool Walks(in UnitOrder order) =>
            order.Type == OrderType.Move || (order.Type == OrderType.AttackMove && order.Target == UnitId.None);

        private static bool Predictable(in UnitOrder order) =>
            Walks(order) || order.Type == OrderType.None || order.Type == OrderType.Recall;

        private static UnitOrder Order(ClaimantPrivate p) => p.Order switch
        {
            OrderType.Move => UnitOrder.MoveTo(p.OrderPoint),
            OrderType.AttackMove => UnitOrder.AttackMoveTo(p.OrderPoint, p.OrderTarget),
            OrderType.Attack => UnitOrder.AttackUnit(p.OrderTarget),
            OrderType.Cast => UnitOrder.CastAbility(p.OrderSlot, p.OrderPoint, p.OrderTarget),
            OrderType.Claim => UnitOrder.ClaimCrown(),
            OrderType.Recall => UnitOrder.RecallHome(),
            _ => UnitOrder.None,
        };

        /// <summary>The order a command gives, as <c>CommandSystem</c> gives it, the point at the wire's centimetre.</summary>
        private static bool ToOrder(in Command command, out UnitOrder order)
        {
            Vec2 point = command.Point.IsFinite ? Quantize.Point(command.Point) : command.Point;
            switch (command.Type)
            {
                case CommandType.Move when point.IsFinite:
                    order = UnitOrder.MoveTo(point);
                    return true;
                case CommandType.AttackMove when point.IsFinite:
                    order = UnitOrder.AttackMoveTo(point);
                    return true;
                case CommandType.Attack:
                    order = UnitOrder.AttackUnit(command.Target);
                    return true;
                case CommandType.Cast:
                    order = UnitOrder.CastAbility(command.Slot, point, command.Target);
                    return true;
                case CommandType.Claim:
                    order = UnitOrder.ClaimCrown();
                    return true;
                case CommandType.Recall:
                    order = UnitOrder.RecallHome();
                    return true;
                case CommandType.Stop:
                    order = UnitOrder.None;
                    return true;
                default:
                    order = UnitOrder.None;
                    return false;
            }
        }
    }
}
