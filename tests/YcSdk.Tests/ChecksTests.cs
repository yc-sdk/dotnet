using YcSdk.AotApp;

namespace YcSdk.Tests;

public class ChecksTests
{
    [Fact]
    public async Task Checks_pass_under_jit()
    {
        await using var server = await FakeServer.StartAsync();
        var log = new StringWriter();

        var failed = await Checks.RunAsync(server.Address, server.Ca, log);

        Assert.True(failed == 0, log.ToString());
    }
}
