using Clicky.Agent.Setup;

namespace Clicky.Agent.Modules.Home;

/// <summary>Où est ce PC, pour la météo quand aucune ville n'a été choisie.</summary>
public interface IPcPosition
{
    /// <summary>La dernière demande n'a rien donné : la page du PC l'explique.</summary>
    bool Missing { get; }
    Task<City?> FindAsync(CancellationToken ct);
}

/// <summary>Garde la position quelques heures, et la dernière connue si Windows ne répond plus.</summary>
public class PcPosition(TimeProvider clock, Func<CancellationToken, Task<(double Latitude, double Longitude)?>> read) : IPcPosition
{
    public static readonly TimeSpan Fresh = TimeSpan.FromHours(6);

    private City? _last;
    private DateTimeOffset _at;

    public bool Missing { get; private set; }

    public async Task<City?> FindAsync(CancellationToken ct)
    {
        if (_last is not null && clock.GetUtcNow() - _at < Fresh) return _last;
        // Arrondi à un kilomètre environ : la météo n'a pas besoin de l'adresse. Le nom reste vide, rien n'est deviné.
        if (await read(ct) is { } p) (_last, _at) = (new City("", Math.Round(p.Latitude, 2), Math.Round(p.Longitude, 2)), clock.GetUtcNow());
        Missing = _last is null;
        return _last;
    }

#if WINDOWS_HW
    /// <summary>La position que Windows donne aux applications ; rien si la localisation est coupée.</summary>
    public static async Task<(double, double)?> FromWindowsAsync(CancellationToken ct)
    {
        try
        {
            if (await Windows.Devices.Geolocation.Geolocator.RequestAccessAsync().AsTask(ct) != Windows.Devices.Geolocation.GeolocationAccessStatus.Allowed) return null;
            var locator = new Windows.Devices.Geolocation.Geolocator { DesiredAccuracyInMeters = 3000 };
            var found = await locator.GetGeopositionAsync(TimeSpan.FromHours(6), TimeSpan.FromSeconds(20)).AsTask(ct);
            return (found.Coordinate.Point.Position.Latitude, found.Coordinate.Point.Position.Longitude);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return null; }
    }
#else
    public static Task<(double, double)?> FromWindowsAsync(CancellationToken ct) => Task.FromResult<(double, double)?>(null);
#endif
}
