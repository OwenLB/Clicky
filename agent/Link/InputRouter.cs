using Clicky.Agent.Contracts;
using Clicky.Agent.State;

namespace Clicky.Agent.Link;

/// <summary>Ce que l'écran renvoie : touches, molette, réveil, réponses aux autorisations.</summary>
public sealed class InputRouter(Navigator navigator, BuddyState state, ILogger<InputRouter> log)
{
    /// <summary>Appui sur une touche, avec l'écran affiché à ce moment (les modules y branchent leurs actions).</summary>
    public event Action<Key, View>? KeyPressed;

    public event Action<PermAnswer>? PermissionAnswered;

    public void Handle(Envelope e)
    {
        switch (e.D)
        {
            case Key key:
                KeyPressed?.Invoke(key, navigator.Current.View);
                break;
            case Enc enc:
                navigator.Turn(enc.Delta, enc.Hold);
                break;
            case Click:
                navigator.Click();
                break;
            case Wake:
                state.SetPower(new Power(true));
                break;
            case PermAnswer answer:
                // Seul un appui volontaire sur « Autoriser » produit allow. Branché au jalon 3.
                PermissionAnswered?.Invoke(answer);
                break;
            default:
                log.LogDebug("Message ignoré dans ce sens : {Type}", e.T);
                break;
        }
    }
}
