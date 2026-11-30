using System.Net;
using Microsoft.Extensions.Logging.Abstractions;

namespace ForzaTuningAgent.Tests;

public class VersionCheckerTests
{
    private sealed class FakeGitHub(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body) };

    private static VersionChecker Checker(FakeGitHub gitHub) =>
        new(VersionChecker.CreateClient(gitHub), NullLogger<VersionChecker>.Instance);

    [Fact]
    public async Task Reads_the_version_of_the_latest_release()
    {
        var gitHub = new FakeGitHub(_ => Json("""{ "tag_name": "v0.2.0", "name": "0.2.0", "assets": [] }"""));
        var checker = Checker(gitHub);

        await checker.CheckAsync(default);

        Assert.Equal("0.2.0", checker.Latest);
    }

    [Fact]
    public async Task Asks_only_the_public_releases_endpoint_and_sends_no_credentials()
    {
        var gitHub = new FakeGitHub(_ => Json("""{ "tag_name": "v0.2.0" }"""));

        await Checker(gitHub).CheckAsync(default);

        var request = Assert.Single(gitHub.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.github.com/repos/VitorTaichou/forza-tuning-agent/releases/latest", request.RequestUri!.ToString());
        Assert.Null(request.Headers.Authorization);
        Assert.Null(request.Content);
        Assert.StartsWith("forza-tuning-agent/", request.Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task Stays_unknown_while_no_release_exists()
    {
        var checker = Checker(new FakeGitHub(_ => Json("""{ "message": "Not Found" }""", HttpStatusCode.NotFound)));

        await checker.CheckAsync(default);

        Assert.Null(checker.Latest);
    }

    [Fact]
    public async Task Stays_unknown_when_the_network_fails()
    {
        var checker = Checker(new FakeGitHub(_ => throw new HttpRequestException("no route to host")));

        await checker.CheckAsync(default);

        Assert.Null(checker.Latest);
    }

    [Fact]
    public async Task Keeps_the_previous_answer_when_a_later_check_fails()
    {
        var fail = false;
        var checker = Checker(new FakeGitHub(_ => fail ? throw new HttpRequestException("offline") : Json("""{ "tag_name": "v1.4.0" }""")));

        await checker.CheckAsync(default);
        fail = true;
        await checker.CheckAsync(default);

        Assert.Equal("1.4.0", checker.Latest);
    }

    [Theory]
    [InlineData("""{ "tag_name": "v1.2.3" }""", "1.2.3")]
    [InlineData("""{ "tag_name": "1.2.3" }""", "1.2.3")]
    [InlineData("""{ "tag_name": "v10.20.30" }""", "10.20.30")]
    [InlineData("""{ "tag_name": "v1.2" }""", null)]
    [InlineData("""{ "tag_name": "v1.2.3-beta" }""", null)]
    [InlineData("""{ "tag_name": "latest" }""", null)]
    [InlineData("""{ "tag_name": "v1.2.3<script>" }""", null)]
    [InlineData("""{ "tag_name": 123 }""", null)]
    [InlineData("""{ "name": "v1.2.3" }""", null)]
    [InlineData("""[]""", null)]
    [InlineData("""not json""", null)]
    [InlineData("", null)]
    public void Accepts_only_a_plain_version_number(string json, string? expected)
    {
        Assert.Equal(expected, VersionChecker.ParseLatestRelease(json));
    }

    [Fact]
    public async Task The_hello_message_carries_the_latest_version()
    {
        var gitHub = new FakeGitHub(_ => Json("""{ "tag_name": "v9.9.9" }"""));
        await using var agent = await RunningAgent.StartAsync(new AgentOptions { CheckForUpdates = true }, gitHub);

        // The check runs in the background right after the start.
        for (var i = 0; i < 200 && gitHub.Requests.Count == 0; i++)
        {
            await Task.Delay(25);
        }
        string? latest = null;
        for (var i = 0; i < 200 && latest is null; i++)
        {
            using var socket = await agent.ConnectAsync();
            latest = (await RunningAgent.ReceiveAsync(socket, "hello")).GetProperty("latestVersion").GetString();
        }

        Assert.Equal("9.9.9", latest);
    }

    [Fact]
    public async Task The_hello_message_says_null_when_the_check_is_disabled()
    {
        var gitHub = new FakeGitHub(_ => Json("""{ "tag_name": "v9.9.9" }"""));
        await using var agent = await RunningAgent.StartAsync(new AgentOptions { CheckForUpdates = false }, gitHub);
        using var socket = await agent.ConnectAsync();

        var hello = await RunningAgent.ReceiveAsync(socket, "hello");

        Assert.Equal(System.Text.Json.JsonValueKind.Null, hello.GetProperty("latestVersion").ValueKind);
        Assert.Empty(gitHub.Requests);
    }
}
