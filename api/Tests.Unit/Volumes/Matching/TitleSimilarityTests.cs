using API.Volumes.Matching;
using Xunit;

namespace API.Tests.Unit.Volumes.Matching;

public class TitleSimilarityTests
{
    [Theory]
    [InlineData("berserk", "berserk", 1.0f)]
    [InlineData("", "berserk", 0.0f)]
    [InlineData("berserk", "", 0.0f)]
    [InlineData("a", "b", 0.0f)]
    public void JaroWinkler_HandlesIdenticalAndEmptyInputs(string a, string b, float expected)
    {
        Assert.Equal(expected, TitleSimilarity.JaroWinkler(a, b));
    }

    [Theory]
    [InlineData("martha", "marhta", 0.9611f)]
    [InlineData("dixon", "dicksonx", 0.8133f)]
    [InlineData("dwayne", "duane", 0.84f)]
    public void JaroWinkler_MatchesTheClassicReferenceValues(string a, string b, float expected)
    {
        Assert.Equal(expected, TitleSimilarity.JaroWinkler(a, b), 0.001f);
    }

    [Fact]
    public void JaroWinkler_IsSymmetric_AndRewardsASharedPrefix()
    {
        Assert.Equal(TitleSimilarity.JaroWinkler("dandadan", "dandadam"), TitleSimilarity.JaroWinkler("dandadam", "dandadan"), 0.0001f);
        Assert.True(TitleSimilarity.JaroWinkler("one piece", "one pace") > TitleSimilarity.JaroWinkler("one piece", "ne piece x"));
    }
}
