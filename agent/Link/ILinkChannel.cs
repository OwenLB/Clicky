namespace Clicky.Agent.Link;

/// <summary>Comment un écran prouve qui il est : la liaison série USB n'a pas de jeton, le câble fait foi.</summary>
public enum AuthMode { None, BuddyToken, SessionToken }

/// <summary>Un message par appel, quel que soit le transport (ligne TCP, trame WebSocket, ligne série).</summary>
public interface ILinkChannel
{
    string Name { get; }
    AuthMode Auth { get; }

    /// <summary>Le message suivant, ou null quand l'autre côté a fermé.</summary>
    Task<string?> ReadAsync(CancellationToken ct);

    Task WriteAsync(string message, CancellationToken ct);
}
