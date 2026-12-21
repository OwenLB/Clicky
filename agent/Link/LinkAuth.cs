using Clicky.Agent.Security;

namespace Clicky.Agent.Link;

public sealed class LinkAuth(BuddyToken buddy, SessionTokenStore sessions)
{
    public bool Check(AuthMode mode, string? token) => mode switch
    {
        AuthMode.None => true,
        AuthMode.BuddyToken => buddy.Matches(token),
        AuthMode.SessionToken => sessions.IsValid(token),
        _ => false,
    };
}
