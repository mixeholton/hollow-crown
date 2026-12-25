using System;
using System.IO;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Net;

public class RecordingTests
{
    private static Replay Match(int commands)
    {
        var replay = new Replay { Seed = 4, Team1 = ["a"], Team2 = ["b"], EndTick = 77 };
        var random = new Random(3);
        for (int i = 0; i < commands; i++)
            replay.Commands.Add(new ReplayCommand(1 + i, Command.Move(new UnitId(1, 1), new global::HollowCrown.Sim.Core.Vec2((float)random.NextDouble(), (float)random.NextDouble()))));
        return replay;
    }

    [Test]
    public void A_replay_goes_over_whole()
    {
        byte[] message = Recording.Pack(Match(5))!;
        Assert.That(message[0], Is.EqualTo((byte)MessageType.Recording));
        byte[] file = Recording.Unpack(message.Concat(new byte[9]).ToArray(), message.Length)!;
        Replay read = Replay.Read(new MemoryStream(file));
        Assert.That((read.EndTick, read.Commands.Count, file.Length), Is.EqualTo((77L, 5, message.Length - 1)));
    }

    [Test]
    public void One_too_long_to_send_is_not_sent() => Assert.That(Recording.Pack(Match(200_000)), Is.Null);

    [Test]
    public void What_is_no_recording_is_none()
    {
        byte[] good = [(byte)MessageType.Recording, 1];
        Assert.That(Recording.Unpack(good, 2), Is.EqualTo(new byte[] { 1 }));
        Assert.That(Recording.Unpack(good, 1), Is.Null);
        Assert.That(Recording.Unpack(good, 0), Is.Null);
        Assert.That(Recording.Unpack(good, 3), Is.Null);
        Assert.That(Recording.Unpack(null!, 2), Is.Null);
        Assert.That(Recording.Unpack([(byte)MessageType.Snapshot, 1], 2), Is.Null);
        var big = new byte[Recording.MaxBytes + 1];
        big[0] = good[0];
        Assert.That((Recording.Unpack(big, big.Length) == null, Recording.Unpack(big, big.Length - 1)?.Length), Is.EqualTo((true, Recording.MaxBytes - 1)));
    }
}
