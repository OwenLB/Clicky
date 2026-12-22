using System.Net;
using Clicky.Agent.Pairing;
using QRCoder;

namespace Clicky.Agent.Setup;

/// <summary>Les deux pages servies par l'agent : celle du PC (relier un téléphone, réglages) et celle qui guide le téléphone.</summary>
public static class Pages
{
    private const string Style = """
        <style>:root{color-scheme:dark}*{box-sizing:border-box}body{margin:0 auto;max-width:860px;padding:32px 20px 64px;background:#000;color:#F0E8D8;font:17px/1.55 "Segoe UI",system-ui,sans-serif}
        h1{font-size:32px;line-height:1.15;margin:0 0 8px}h2{font-size:20px;margin:0 0 8px}p{margin:0 0 12px}a{color:inherit}.mu{color:#A0A0A0;font-size:15px}
        .row{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,320px),1fr));gap:20px;margin:24px 0}.card{border:2px solid #282828;background:#101010;padding:20px}
        .qr{background:#fff;padding:12px;width:240px;max-width:100%}.qr svg{display:block;width:100%;height:auto}.code{font:700 46px/1.2 ui-monospace,Consolas,monospace;letter-spacing:.12em;color:#FF7A2F}
        button,.btn{display:inline-block;font:700 16px/1.3 inherit;font-family:inherit;color:#F0E8D8;background:#202020;border:2px solid #505050;padding:12px 18px;cursor:pointer;text-decoration:none}.btn{border-color:#FF7A2F;background:#281810;color:#FF9A5F}
        label{display:block;font-weight:600;margin:12px 0 4px}input,select{font:inherit;color:inherit;background:#000;border:2px solid #505050;padding:9px 10px;width:100%;max-width:320px}form button{margin-top:14px}
        ol{padding-left:24px;margin:0}li{padding:0 0 22px 4px}.fp{font:13px/1.6 ui-monospace,Consolas,monospace;overflow-wrap:anywhere}.err{color:#FF8A70}
        .ios{max-width:360px;margin:12px 0 0;border-radius:12px;background:#1c1c1e;color:#fff;font:16px/1.3 -apple-system,system-ui,sans-serif;overflow:hidden}.ios div{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:12px 16px}.ios div+div{border-top:1px solid #3a3a3c}.ios .to{outline:2px solid #FF7A2F;outline-offset:-2px;border-radius:12px}.ios i{color:#8e8e93;font-style:normal}.ios .on{flex:none;width:50px;height:30px;border-radius:15px;background:#30d158;position:relative}.ios .on::after{content:"";position:absolute;right:2px;top:2px;width:26px;height:26px;border-radius:50%;background:#fff}
        .state{position:sticky;top:0;margin:0 0 20px;padding:12px 16px;border:2px solid #505050;background:#101010}.ok .state{border-color:#30d158;color:#7BE495}.ok .trust>*{display:none}.ok .trust h2{display:block;margin:0;color:#7BE495}.ok .trust h2::before{content:"✓ "}.ok .trust{padding-bottom:10px}:focus-visible{outline:3px solid #F0E8D8;outline-offset:2px}</style>
        """;

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    private static string Js(string? s) => System.Text.Json.JsonSerializer.Serialize(s);

    private static string Page(string title, string body, string head = "") =>
        $"<!doctype html><html lang=\"{L.Code}\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>{title}</title>{head}{Style}<body>{body.Replace("« ", "«&nbsp;").Replace(" »", "&nbsp;»")}</body></html>";

    private static string Qr(string url)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        return $"<div class=\"qr\">{new SvgQRCode(data).GetGraphic(8, "#000", "#fff", true, SvgQRCode.SizingMode.ViewBoxAttribute)}</div>";
    }

    /// <summary>La page du PC.</summary>
    /// <param name="qr">Ce que montre le QR code : la page d'installation, ou l'appairage direct avec un certificat fourni (mkcert).</param>
    public static string Pc(string qr, bool guided, PairingOffer offer, int phones, UserSettings settings, string? fingerprint, bool canSet, bool lost, string? note)
    {
        var first = guided
            ? $"""
              <h2>{L.T("1. Prépare le téléphone", "1. Get the phone ready")}</h2>
              <p>{L.T("Scanne ce QR code avec l’appareil photo. Le téléphone doit être sur le même réseau que ce PC.", "Scan this QR code with the camera. The phone must be on the same network as this PC.")}</p>
              {Qr(qr)}<p class="mu">{L.T("Ou ouvre", "Or open")} {E(qr)}</p>
              """
            : $"""
              <h2>{L.T("Scanne ce QR code", "Scan this QR code")}</h2><p>{L.T("Avec l’appareil photo du téléphone.", "With the phone’s camera.")}</p>{Qr(qr)}
              """;
        var forget = phones == 0 ? "" : $"""
            <form method="post" action="/pair/forget"><p>{L.T("Téléphones reliés :", "Connected phones:")} {phones}</p>
            <button>{L.T("Oublier tous les téléphones", "Forget all phones")}</button></form>
            """;
        string Option(string value, string text) => $"<option value=\"{value}\"{((settings.Lang ?? "") == value ? " selected" : "")}>{text}</option>";
        var where = settings.City is not null
            ? L.T("Efface-la pour suivre la position du PC.", "Clear it to follow the PC’s location.")
            : !lost
            ? L.T("Laisse vide : Clicky suit la position du PC.", "Leave it empty: Clicky follows the PC’s location.")
            : $"{L.T("Windows ne donne pas la position du PC. Écris ta ville, ou", "Windows isn’t sharing the PC’s location. Type your city, or")} <a href=\"ms-settings:privacy-location\">{L.T("active la localisation", "turn on location")}</a>{L.T(", y compris pour les applications de bureau.", ", including for desktop apps.")}";
        var set = !canSet ? "" : $"""
            <div class="card"><h2>{L.T("Réglages", "Settings")}</h2><form method="post" action="/settings">
            <label for="city">{L.T("Ta ville, pour la météo", "Your city, for the weather")}</label><input id="city" name="city" value="{E(settings.City?.Name)}" maxlength="80" autocomplete="off" placeholder="{L.T("Automatique", "Automatic")}" aria-describedby="where"><p class="mu" id="where">{where}</p>
            <label for="lang">{L.T("Langue", "Language")}</label><select id="lang" name="lang">{Option("", L.T("Comme Windows", "Same as Windows"))}{Option("fr", "Français")}{Option("en", "English")}</select><br>
            <button>{L.T("Enregistrer", "Save")}</button></form></div>
            """;
        var quit = !canSet ? "" : $"""<form method="post" action="/quit"><button>{L.T("Quitter Clicky", "Quit Clicky")}</button></form>""";
        return Page("Clicky", $"""
            <h1>{L.T("Relier un téléphone à Clicky", "Connect a phone to Clicky")}</h1>{(note is null ? "" : $"<p class=\"err\" role=\"alert\">{E(note)}</p>")}
            <div class="row"><div class="card">{first}</div>
            <div class="card"><h2>{(guided ? "2. " : "")}{L.T("Saisis ce code dans Clicky", "Type this code in Clicky")}</h2><p class="code">{offer.Code}</p>
            <p class="mu">{L.T("Valable 2 minutes, une seule fois. La page se renouvelle toute seule.", "Valid for 2 minutes, once. This page refreshes on its own.")}</p>{forget}</div></div>
            <p class="mu"><b>{L.T("Le téléphone ne trouve pas la page ?", "The phone can’t find the page?")}</b> {L.T("Dans Paramètres → Réseau et Internet, ta connexion doit être classée « Réseau privé ». Un Wi-Fi « invité » isole aussi les appareils.", "In Settings → Network & internet, your connection must be set to “Private network”. Guest Wi-Fi also keeps devices apart.")}</p>
            <div class="row">{set}<div class="card"><h2>{L.T("À propos", "About")}</h2>
            <p class="mu">{L.T("Clicky tourne en arrière-plan. Ton téléphone et ce PC se parlent directement, sur ton réseau.", "Clicky runs in the background. Your phone and this PC talk directly, on your network.")}</p>
            {(fingerprint is null ? "" : $"<p class=\"mu\">{L.T("Empreinte du certificat :", "Certificate fingerprint:")}<br><span class=\"fp\">{fingerprint}</span></p>")}{quit}</div></div>
            """, "<meta http-equiv=\"refresh\" content=\"110;url=/pair\">");
    }

    public static string Message(string title, string text) => Page("Clicky", $"<h1>{title}</h1><p>{text}</p>", "<meta http-equiv=\"refresh\" content=\"6;url=/pair\">");
    public static string Bye() => Page("Clicky", $"<h1>{L.T("Clicky est arrêté", "Clicky has stopped")}</h1><p>{L.T("Il reviendra à la prochaine ouverture de session, ou depuis le menu Démarrer.", "It will be back at your next sign-in, or from the Start menu.")}</p>");
    public static string Closed() => Page("Clicky", $"<h1>{L.T("Ouvre d’abord Clicky sur ton PC", "Open Clicky on your PC first")}</h1><p>{L.T("Cette page marche pendant un quart d’heure après l’ouverture de Clicky depuis le menu Démarrer.", "This page works for fifteen minutes after you open Clicky from the Start menu.")}</p>");

    /// <summary>La page du téléphone : faire confiance au certificat, puis ouvrir Clicky.</summary>
    public static string Phone(bool android, LocalAuthority authority, string? address, int https)
    {
        var byAddress = address is null ? null : $"https://{address}:{https}/";
        var byName = authority.HostName is { } h ? $"https://{h}:{https}/" : null;
        var name = E(authority.Name);
        var trust = android
            ? $"""
              <li class="trust"><h2>{L.T("Télécharge le certificat", "Download the certificate")}</h2><p><a class="btn" href="/clicky.crt">{L.T("Télécharger", "Download")}</a></p></li>
              <li class="trust"><h2>{L.T("Installe-le", "Install it")}</h2><p>{L.T("Dans les Paramètres, cherche « certificat CA », choisis « Certificat CA », puis le fichier clicky.crt. Le chemin exact change selon la marque.", "In Settings, search for “CA certificate”, choose “CA certificate”, then the clicky.crt file. The exact path depends on the brand.")}</p></li>
              """
            : $"""
              <li class="trust"><h2>{L.T("Télécharge le certificat", "Download the certificate")}</h2><p>{L.T("Touche le bouton, puis « Autoriser ». Il faut être dans Safari.", "Tap the button, then “Allow”. You need to be in Safari.")}</p><p><a class="btn" href="/clicky.crt">{L.T("Télécharger", "Download")}</a></p></li>
              <li class="trust"><h2>{L.T("Installe-le", "Install it")}</h2><p>{L.T("Ouvre l’app Réglages. Tout en haut, touche « Profil téléchargé », puis « Installer ».", "Open the Settings app. At the very top, tap “Profile Downloaded”, then “Install”.")}</p>
              <div class="ios" aria-hidden="true"><div class="to">{L.T("Profil téléchargé", "Profile Downloaded")}<i>›</i></div></div></li>
              <li class="trust"><h2>{L.T("Active-le", "Turn it on")}</h2><p>{L.T("Toujours dans Réglages : Général → Informations → tout en bas, « Réglages des certificats ». Active le bouton, puis touche « Continuer ».", "Still in Settings: General → About → at the very bottom, “Certificate Trust Settings”. Turn on the switch, then tap “Continue”.")}</p>
              <div class="ios" aria-hidden="true"><div class="to">{name}<span class="on"></span></div></div><p></p><p>{L.T("Reviens ensuite sur cette page.", "Then come back to this page.")}</p></li>
              """;
        var add = android
            ? L.T("Ouvre Clicky, puis ⋮ → « Ajouter à l’écran d’accueil ».", "Open Clicky, then ⋮ → “Add to Home screen”.")
            : L.T("Ouvre Clicky, puis Partager → « Sur l’écran d’accueil ». Le bouton Partager est parfois derrière « ••• ».", "Open Clicky, then Share → “Add to Home Screen”. The Share button is sometimes behind “•••”.");
        // Une demande en HTTPS n'aboutit que si le téléphone fait confiance au certificat : la page le voit donc toute seule.
        // Le nom du PC survit à un changement d'adresse, mais tous les réseaux ne le connaissent pas : on le préfère s'il répond.
        var script = $$"""
            <script>{const urls=[{{Js(byName)}},{{Js(byAddress)}}].filter(Boolean),say=document.getElementById('state');let done=false,busy=false;
            const works=u=>fetch(u,{mode:'no-cors',cache:'no-store',signal:AbortSignal.timeout(4000)}).then(()=>u,()=>null);
            const check=async()=>{if(done||busy||document.hidden)return;busy=true;const found=(await Promise.all(urls.map(works))).find(Boolean);busy=false;
            if(!found)return;done=true;document.getElementById('open').href=found;document.body.classList.add('ok');say.textContent={{Js(L.T("Certificat actif. Il ne reste qu’à ajouter Clicky à l’écran d’accueil.", "The certificate works. Just add Clicky to your home screen."))}}};
            check();setInterval(check,3000);document.addEventListener('visibilitychange',check)}</script>
            """;
        return Page("Clicky", $"""
            <h1>{L.T("Installe Clicky sur ce téléphone", "Install Clicky on this phone")}</h1>
            <p>{L.T("Clicky a besoin d’une connexion sûre avec ton PC pour garder l’écran allumé. C’est à faire une seule fois.", "Clicky needs a secure connection to your PC to keep the screen on. You only do this once.")}</p>
            <p class="state" id="state" role="status">{L.T("Certificat pas encore actif. Cette page le verra toute seule.", "The certificate isn’t active yet. This page will notice on its own.")}</p>
            <ol>{trust}
            <li><h2>{L.T("Ajoute Clicky à l’écran d’accueil", "Add Clicky to your home screen")}</h2><p>{add}</p><p><a class="btn" id="open" href="{byAddress ?? byName}">{L.T("Ouvrir Clicky", "Open Clicky")}</a></p></li>
            <li><h2>{L.T("Saisis le code", "Type the code")}</h2><p>{L.T("Ouvre Clicky depuis sa nouvelle icône, puis saisis le code à 6 chiffres affiché sur ton PC.", "Open Clicky from its new icon, then type the 6-digit code shown on your PC.")}</p></li></ol>
            <p class="mu">{L.T("Ce certificat ne vaut que pour les appareils de ton réseau local, pas pour les sites d’Internet. Son empreinte doit être la même que sur ton PC :", "This certificate only covers devices on your local network, not websites. Its fingerprint must match the one on your PC:")}<br><span class="fp">{authority.Fingerprint}</span></p>{script}
            """);
    }
}
