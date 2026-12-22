using Heartbeat.Server.Authentication;

namespace Heartbeat.Server.Tests.Services;

public sealed class LocalPasswordVerifierTests
{
    [Fact]
    public void Hash_ValidatesOnlyOriginalPassword()
    {
        var encoded = LocalPasswordVerifier.Hash("correct horse battery staple", 10_000);

        Assert.True(LocalPasswordVerifier.Verify("correct horse battery staple", encoded));
        Assert.False(LocalPasswordVerifier.Verify("wrong", encoded));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("pbkdf2-sha256$bad$salt$hash")]
    public void Verify_MalformedHash_ReturnsFalse(string encoded)
    {
        Assert.False(LocalPasswordVerifier.Verify("password", encoded));
    }
}
