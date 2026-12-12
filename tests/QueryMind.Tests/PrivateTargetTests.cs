using QueryMind.Commerce;
namespace QueryMind.Tests;

public class PrivateTargetTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("169.254.169.254")]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.4.8")]
    [InlineData("100.64.0.1")]
    [InlineData("example.com")]
    [InlineData("0x7f000001")]
    [InlineData("192.168.1.1")]
    [InlineData("224.0.0.1")]
    public void RejectsUnpinnedOrSpecialDestinations(string host) => Assert.False(PrivateTargets.PublicV4(host));
    [Fact] public void CannotSendCommerceTemplatesToPrivateTarget() => Assert.Throws<ArgumentException>(() => Gateway.Compile(Gateway.Monthly, [new("orders", "id", "int4")], false, "finance"));
}
