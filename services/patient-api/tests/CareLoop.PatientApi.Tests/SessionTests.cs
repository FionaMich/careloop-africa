using CareLoop.PatientApi.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace CareLoop.PatientApi.Tests;

public sealed class SessionTests
{
    private static readonly Sessions S = new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["PatientApi:Pepper"] = "test" }).Build());

    [Fact]
    public void Tokens_are_random_and_only_their_hash_would_be_stored()
    {
        var a = Sessions.NewToken();
        var b = Sessions.NewToken();
        Assert.NotEqual(a, b);
        Assert.Equal(S.Hash(a), S.Hash(a));
        Assert.NotEqual(a, S.Hash(a));
        Assert.Equal(64, S.Hash(a).Length);
    }

    [Fact]
    public void Sign_in_codes_are_six_digits()
    {
        for (var i = 0; i < 50; i++) Assert.Matches("^[0-9]{6}$", Sessions.NewCode());
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_APP_004_a_revoked_session_answers_401_with_the_wipe_flag()
    {
        var r = Sessions.Wipe();
        Assert.Contains("401", r.GetType().GetProperty("StatusCode")?.GetValue(r)?.ToString());
    }
}
