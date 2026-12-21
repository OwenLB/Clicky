using Clicky.Agent.Contracts;
using Clicky.Agent.State;

namespace Clicky.Agent.Link;

/// <summary>Ce que l'écran renvoie : touches, molette, réveil, réponses aux autorisations.</summary>
public sealed class InputRouter(
    Navigator navigator, MascotController mascot, ILogger<InputRouter> log)
{
    /// <summary>Cran de molette, avec l'écran affiché à ce moment (DEEP WORK y règle la durée).</summary>
    public event Action<Enc, View>? Turned;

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
                Turned?.Invoke(enc, navigator.Current.View);
                navigator.Turn(enc.Delta, enc.Hold);
                break;
            case Click:
                navigator.Click();
                break;
            case Wake:
                mascot.Wake();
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
