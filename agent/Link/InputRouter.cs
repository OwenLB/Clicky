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

    /// <summary>Un geste de l'utilisateur, hors clic de verrouillage : le mode AUTO attend avant de reprendre la main.</summary>
    public event Action? Touched;

    /// <summary>L'option choisie pour une question de Claude.</summary>
    public event Action<AskAnswer>? QuestionAnswered;

    /// <summary>Après un geste : l'écran d'avant et celui d'après. Quelqu'un regarde donc Clicky.</summary>
    public event Action<View, View>? Seen;

    public event Action<MediaSeek>? MediaSeeked;
    public event Action<MediaPick>? MediaSourcePicked;

    public void Handle(Envelope e)
    {
        var gesture = e.D is Key or Enc or Goto or PermAnswer or AskAnswer or MediaSeek or MediaPick;
        var before = navigator.Current.View;
        if (gesture) Touched?.Invoke();
        switch (e.D)
        {
            case Key key:
                KeyPressed?.Invoke(key, navigator.Current.View);
                break;
            case Enc enc:
                Turned?.Invoke(enc, navigator.Current.View);
                navigator.Turn(enc.Delta, enc.Hold);
                break;
            case Goto go:
                if (ScreenCatalog.All.Any(s => s.Mode == go.Mode && s.Id == go.Screen)) navigator.Show(go.Mode, go.Screen);
                break;
            case Click:
                navigator.Click();
                break;
            case MediaSeek seek:
                MediaSeeked?.Invoke(seek);
                break;
            case MediaPick pick:
                MediaSourcePicked?.Invoke(pick);
                break;
            case Wake:
                mascot.Wake();
                break;
            case PermAnswer answer:
                // Seul un appui volontaire sur « Autoriser » produit allow. Voir DevModule.
                PermissionAnswered?.Invoke(answer);
                break;
            case AskAnswer answer:
                QuestionAnswered?.Invoke(answer);
                break;
            default:
                log.LogDebug("Message ignoré dans ce sens : {Type}", e.T);
                break;
        }
        if (gesture) Seen?.Invoke(before, navigator.Current.View);
    }
}
