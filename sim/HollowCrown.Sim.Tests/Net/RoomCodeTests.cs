using System;
using System.Linq;
using HollowCrown.Net;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>The five letters friends tell each other to play together.</summary>
public class RoomCodeTests
{
    [Test]
    public void Every_number_has_its_five_letters_and_comes_back()
    {
        Assert.That((RoomCode.ToText(1), RoomCode.ToText(2), RoomCode.ToText(21), RoomCode.ToText(RoomCode.Last)), Is.EqualTo(("BBBBB", "BBBBC", "BBBCB", "ZZZZZ")));
        for (uint code = 1; code <= RoomCode.Last; code += 997)
        {
            string text = RoomCode.ToText(code);
            Assert.That(text.Length == RoomCode.Length && !text.Any(c => "AEIOUY".Contains(c)), Is.True, text);
            Assert.That(RoomCode.TryParse(text, out uint back) && back == code, Is.True, text);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => RoomCode.ToText(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RoomCode.ToText(RoomCode.Last + 1));
    }

    [Test]
    public void It_is_read_as_people_type_it_and_nothing_else_is()
    {
        foreach (string text in new[] { "KRTBN", "krtbn", " krt bn ", "KRT-BN" })
            Assert.That(RoomCode.TryParse(text, out uint code) && RoomCode.ToText(code) == "KRTBN", Is.True, text);
        foreach (string? text in new[] { null, "", "KRTB", "KRTBNN", "KRTBA", "KRTB1", "KRTB\u00d8", "ZZZZZZZZZZZZ" })
        {
            Assert.That(RoomCode.TryParse(text, out uint code), Is.False, text);
            Assert.That(code, Is.Zero);
        }
    }
}
