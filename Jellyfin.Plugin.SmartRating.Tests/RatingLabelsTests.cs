using Jellyfin.Plugin.SmartRating.Services;
using Xunit;

namespace Jellyfin.Plugin.SmartRating.Tests;

public class RatingLabelsTests
{
    [Theory]
    [InlineData(0, "FR", "Tous publics")]
    [InlineData(12, "fr", "-12")]
    [InlineData(16, "FR", "-16")]
    [InlineData(13, "FR", "13")]
    [InlineData(9, "FR", "9")]
    [InlineData(13, "US", "PG-13")]
    [InlineData(16, "US", "16")]
    [InlineData(12, "DE", "FSK-12")]
    [InlineData(12, "UK", "GB-12A")]
    [InlineData(12, "IT", "12")]
    [InlineData(12, null, "12")]
    public void For_LibelleDuPaysOuChiffre(int age, string? country, string expected)
    {
        Assert.Equal(expected, RatingLabels.For(age, country));
    }
}
