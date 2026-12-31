namespace WebSnap.Tests;

public sealed class ScreenshotTests : IDisposable
{
    private readonly TestSite _site = new();
    private readonly WebSnapRunner _app = new();

    public void Dispose()
    {
        _app.Dispose();
        _site.Dispose();
    }

    [Fact]
    public async Task Prints_the_name_of_the_saved_file()
    {
        var result = await _app.RunAsync(_site.UrlFor("/"));

        Assert.Equal(0, result.ExitCode);
        var file = Assert.Single(_app.Screenshots);
        Assert.Equal(file, result.Output.Trim());
    }

    [Fact]
    public async Task Names_the_file_after_the_time_host_and_port()
    {
        await _app.RunAsync(_site.UrlFor("/"));

        var file = Assert.Single(_app.Screenshots);
        Assert.Matches($@"^\d{{8}}_\d{{6}}_localhost_{_site.Port}\.png$", file);
    }

    [Fact]
    public async Task Captures_a_page_whose_network_never_goes_idle()
    {
        var result = await _app.RunAsync(
            _site.UrlFor("/busy"), "--WebSnap:NetworkIdleTimeoutMs", "1000");

        Assert.Equal(0, result.ExitCode);
        Assert.Single(_app.Screenshots);
        Assert.Contains("network", result.Error);
    }

    [Theory]
    [InlineData("/?q=1")]
    [InlineData("/search?a=1&b=2")]
    public async Task Accepts_a_positional_url_containing_an_equals_sign(string path)
    {
        await _app.RunAsync(_site.UrlFor("/configured"), _site.UrlFor(path));

        Assert.Contains(path, _site.Requests);
        Assert.DoesNotContain("/configured", _site.Requests);
    }

    [Fact]
    public async Task Treats_a_setting_assigned_a_url_as_a_named_argument()
    {
        await _app.RunAsync(_site.UrlFor("/configured"), $"WebSnap:Url={_site.UrlFor("/named?q=1")}");

        Assert.Contains("/named?q=1", _site.Requests);
    }

    [Fact]
    public async Task Clicks_the_consent_button()
    {
        var result = await _app.RunAsync(_site.UrlFor("/configured"), _site.UrlFor("/consent"), "Accept all");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("/accepted", _site.Requests);
        Assert.Empty(result.Error);
    }

    [Fact]
    public async Task Warns_and_still_captures_when_the_consent_button_is_missing()
    {
        var result = await _app.RunAsync(
            _site.UrlFor("/configured"), _site.UrlFor("/"), "Accept all", "--WebSnap:TimeoutMs", "500");

        Assert.Equal(0, result.ExitCode);
        Assert.Single(_app.Screenshots);
        Assert.Contains("Accept all", result.Error);
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("localhost:5173")]
    public async Task Reports_an_invalid_url_without_a_stack_trace(string url)
    {
        var result = await _app.RunAsync(_site.UrlFor("/configured"), url);

        AssertFailedCleanly(result, url);
    }

    [Fact]
    public async Task Reports_an_unreachable_site_without_a_stack_trace()
    {
        var url = $"http://localhost:{TestSite.GetFreePort()}/";

        var result = await _app.RunAsync(url);

        AssertFailedCleanly(result, url);
    }

    private void AssertFailedCleanly(RunResult result, string url)
    {
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(url, result.Error);
        Assert.DoesNotContain("   at ", result.Error);
        Assert.Empty(_app.Screenshots);
    }
}
