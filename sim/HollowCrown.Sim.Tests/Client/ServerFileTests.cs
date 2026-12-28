using System;
using System.IO;
using HollowCrown.Client;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The file beside the game that says where friends meet.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ServerFileTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "hc-server-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void Clean()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [TestCase("play.example.com", "play.example.com", 7770)]
    [TestCase("203.0.113.7:9000\r\n", "203.0.113.7", 9000)]
    [TestCase("\uFEFF# the server\r\n\r\n  play.example.com:1 \r\nother.example.com\r\n", "play.example.com", 1)]
    public void The_first_line_that_says_something_is_the_address(string text, string host, int port) =>
        Assert.That(ServerFile.Parse(text), Is.EqualTo((host, port)));

    [TestCase("")]
    [TestCase("\r\n # nobody's yet\r\n\t\r\n")]
    public void With_no_such_line_there_is_no_server(string text) => Assert.That(ServerFile.Parse(text), Is.Null);

    [TestCase("ask Hedda for it", "'ask Hedda for it'")]
    [TestCase("https://play.example.com", "'https://play.example.com'")]
    [TestCase("play.example.com:port", "the port is a whole number")]
    [TestCase(":7770", "needs a host")]
    public void What_is_no_address_is_said_and_not_guessed_at(string text, string says) =>
        Assert.That(Assert.Throws<ArgumentException>(() => ServerFile.Parse(text))!.Message, Does.StartWith("server.txt beside the game holds no address: ").And.Contain(says));

    [Test]
    public void It_is_read_from_beside_the_game_and_one_that_cannot_be_is_none()
    {
        Assert.That((ServerFile.Read(_folder, out string wrong), wrong), Is.EqualTo((((string, int)?)null, "")));
        Directory.CreateDirectory(_folder);
        string file = Path.Combine(_folder, ServerFile.Name);
        File.WriteAllText(file, "here:5");
        Assert.That((ServerFile.Read(_folder, out wrong), wrong), Is.EqualTo((((string, int)?)("here", 5), "")));
        File.WriteAllText(file, "here:x");
        Assert.That((ServerFile.Read(_folder, out wrong), wrong.Contains("the port")), Is.EqualTo((((string, int)?)null, true)));
        File.WriteAllText(file, "here:5");
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.That((ServerFile.Read(_folder, out wrong), wrong.Length > 0), Is.EqualTo((((string, int)?)null, true)));
    }
}
