using Yuzuy.Application.Me;
using Yuzuy.Domain.Users;

namespace Yuzuy.UnitTests;

public sealed class UserAndTimeValidationTests
{
    [Theory]
    [InlineData("  Ada@GetYuzuy.COM ", "ada@getyuzuy.com")]
    [InlineData("dev@example.com", "dev@example.com")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void NormalizeEmail_TrimsAndLowercases(string? input, string? expected)
    {
        Assert.Equal(expected, User.NormalizeEmail(input));
    }

    [Theory]
    [InlineData("00:00", true)]
    [InlineData("23:59", true)]
    [InlineData("07:30", true)]
    [InlineData("24:00", false)]
    [InlineData("7:30", false)]
    [InlineData("invalid", false)]
    public void IsValidWallTime_ValidatesStrictHHmm(string value, bool expected)
    {
        Assert.Equal(expected, UpdateMeHandler.IsValidWallTime(value));
    }
}
