namespace Clicky.Agent.Setup;

/// <summary>
/// Le port d'installation du téléphone (HTTP, forcément : le téléphone n'a pas encore de certificat de confiance)
/// ne répond que si la page de Clicky a été ouverte sur le PC il y a moins d'un quart d'heure.
/// </summary>
public sealed class SetupGate(TimeProvider clock)
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private long _until;

    public void Open() => Interlocked.Exchange(ref _until, (clock.GetUtcNow() + Window).UtcTicks);
    public bool IsOpen => clock.GetUtcNow().UtcTicks < Interlocked.Read(ref _until);
}
