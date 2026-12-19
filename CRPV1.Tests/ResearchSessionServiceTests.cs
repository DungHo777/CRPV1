using CRPV1.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using System.Text.RegularExpressions;

namespace CRPV1.Tests;

public sealed class ResearchSessionServiceTests
{
    [Fact]
    public void GetOrCreate_IssuesProtectedPseudonymousParticipantAndSessionCookies()
    {
        var service = new ResearchSessionService(DataProtectionProvider.Create("CRPV1.Tests"));
        var firstRequest = new DefaultHttpContext();

        var first = service.GetOrCreate(firstRequest);

        Assert.NotEqual(first.ParticipantId, first.ResearchSessionId);
        Assert.Matches("^[0-9a-f]{32}$", first.ParticipantId);
        Assert.Matches("^[0-9a-f]{32}$", first.ResearchSessionId);
        var setCookie = string.Join(';', firstRequest.Response.Headers["Set-Cookie"].ToArray());
        Assert.Contains("crpv1-research-participant", setCookie);
        Assert.Contains("crpv1-research-session", setCookie);

        var protectedParticipantCookie = ReadCookie(setCookie, "crpv1-research-participant");
        var protectedSessionCookie = ReadCookie(setCookie, "crpv1-research-session");
        Assert.NotEqual(first.ParticipantId, protectedParticipantCookie);
        Assert.NotEqual(first.ResearchSessionId, protectedSessionCookie);

        var returningRequest = new DefaultHttpContext();
        returningRequest.Request.Headers["Cookie"] =
            $"crpv1-research-participant={protectedParticipantCookie}; crpv1-research-session={protectedSessionCookie}";

        var returning = service.GetOrCreate(returningRequest);

        Assert.Equal(first, returning);
        Assert.Empty(string.Join(';', returningRequest.Response.Headers["Set-Cookie"].ToArray()));
    }

    private static string ReadCookie(string header, string name)
    {
        var match = Regex.Match(header, $@"{Regex.Escape(name)}=([^;]+)");
        Assert.True(match.Success, $"Cookie {name} was not set.");
        return match.Groups[1].Value;
    }
}
