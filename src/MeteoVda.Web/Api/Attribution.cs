namespace MeteoVda.Web.Api;

/// <summary>In every answer with data: the licence asks to name the source.</summary>
public sealed record Attribution(string Name, string Url, string Licence, string Note)
{
    public static Attribution Region { get; } = new(
        "Regione Autonoma Valle d'Aosta, Centro Funzionale",
        "https://presidi2.regione.vda.it/str_dataview",
        "CC BY 4.0",
        "The data are not validated.");
}
