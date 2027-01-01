namespace MeteoVda.Web.Webcams;

/// <summary>
/// The webcams of the region, read by hand on the sources' pages on 2027-01-01. The service never asks the
/// sources: one that is added, moved or removed is corrected here.
/// </summary>
public static class WebcamList
{
    public static IReadOnlyList<Webcam> All { get; } =
    [
        LoveVda("antagnod", "Antagnod", 45.8195, 7.693056, 1730),
        LoveVda("ao2", "Aosta - Arco d'Augusto", 45.738833, 7.327917),
        LoveVda("ao1", "Aosta - Piazza Chanoux", 45.737833, 7.3195),
        LoveVda("arpy", "Arpy", 45.746, 7.008583, 1696),
        LoveVda("bionaz", "Bionaz", 45.865917, 7.403222),
        LoveVda("breuil", "Breuil-Cervinia", 45.942, 7.656417, 2561),
        LoveVda("brusson", "Brusson", 45.7635, 7.714028, 1300),
        LoveVda("estoul", "Brusson - Palasinaz", 45.759333, 7.763833, 1850),
        LoveVda("chamois", "Chamois", 45.844833, 7.623667, 2018),
        LoveVda("champoluc", "Champoluc", 45.832667, 7.742833, 1935),
        LoveVda("cogne", "Cogne", 45.608083, 7.355333, 1544),
        // The source puts it in the valley, near Courmayeur: the position is the owner's
        LoveVda("courma2", "Courmayeur - Punta Helbronner", 45.847121, 6.931976, 3462),
        LoveVda("ferret", "Courmayeur - Val Ferret", 45.84975, 7.022333, 1641),
        LoveVda("fenis", "Fénis - Castello", 45.735944, 7.494278),
        LoveVda("grest", "Gressoney-La-Trinité", 45.864667, 7.785694, 2300),
        LoveVda("gress_s_j", "Gressoney-Saint-Jean", 45.75525, 7.830111, 1385),
        LoveVda("nus", "Nus - Saint-Barthélemy", 45.78975, 7.478583),
        // The source gives it the latitude of Saint-Barthélemy: the position is the owner's
        LoveVda("ollomont", "Ollomont", 45.854971, 7.305393, 1394),
        LoveVda("pila", "Pila", 45.682806, 7.311333, 1867),
        LoveVda("rhemesnd", "Rhêmes-Notre-Dame", 45.567944, 7.116917, 1725),
        LoveVda("nico", "Saint-Nicolas", 45.7165, 7.167861, 1200),
        LoveVda("soyen", "Saint-Oyen - Flassin", 45.819528, 7.194889, 1380),
        LoveVda("crevacol", "Saint-Rhémy - Crevacol", 45.828639, 7.158556),
        LoveVda("svinc", "Saint-Vincent - Col de Joux", 45.749639, 7.701139, 1600),
        LoveVda("torgnon", "Torgnon", 45.809531, 7.556411),
        LoveVda("valgr", "Valgrisenche", 45.630028, 7.062722),
        LoveVda("valsa", "Valsavarenche", 45.524667, 7.201444, 1961),
        LoveVda("valtour", "Valtournenche", 45.890122, 7.651329, 2245),

        Panoramica("aosta-nord", "Aosta Nord", 45.72031, 7.326631),
        Panoramica("brusson-laghetto", "Brusson - Laghetto", 45.759771, 7.721084),
        Panoramica("cervinia", "Cervinia", 45.937278, 7.629816),
        Panoramica("col-saint-pantaleon", "Col Saint-Pantaléon", 45.769282, 7.523777),
        Panoramica("introd", "Introd", 45.690502, 7.186625),
        Panoramica("rifugio-benevolo", "Rifugio Benevolo", 45.515681, 7.084416),
        // The source gives the first two the same position: those of the three are the owner's
        Panoramica("torgnon", "Torgnon", 45.80681, 7.566922),
        Panoramica("torgnon-croix-de-djeun", "Torgnon - Croix de Djeun", 45.8101, 7.5792),
        Panoramica("torgnon-plan-prorion", "Torgnon - Plan Prorion", 45.804218, 7.554865),
        Panoramica("rhemes", "Val di Rhêmes", 45.578173, 7.123464),
        Panoramica("valgrisenche", "Valgrisenche", 45.631169, 7.064741),

        Panomax("cervinia/matterhorn", "Breuil-Cervinia - Plan Maison 360°", 45.9419, 7.66248, 2545),
        Panomax("cervinia/plateau-rosa", "Breuil-Cervinia - Plateau Rosà 360°", 45.9353, 7.70736, 3480),
        Panomax("chamois", "Chamois - Colle Fontana Fredda 360°", 45.852, 7.64459, 2512),
        Panomax("courmayeur360", "Courmayeur 360°", 45.7802, 6.92252),
        Panomax("courmayeur-checrouit", "Courmayeur - Checrouit 360°", 45.7914, 6.94783),
        Panomax("montblanc", "Courmayeur - Punta Helbronner 360°", 45.8457, 6.93203, 3462),
        Panomax("courmayeur-youla", "Courmayeur - Youla 360°", 45.7731, 6.91129),
        Panomax("introd", "Introd - Castello 360°", 45.6915, 7.1873),
        Panomax("lamagdeleine", "La Magdeleine 360°", 45.8107, 7.61914),
        Panomax("lathuile/chazdura", "La Thuile - Chaz Dura 360°", 45.6916, 6.91623, 2579),
        Panomax("lathuile/piccolosanbernardo", "La Thuile - Colle del Piccolo San Bernardo 360°", 45.684, 6.8862, 2188),
        // The position is the owner's, the same of the source within a few metres
        Panomax("rhemesnd", "Rhêmes-Notre-Dame - Chanavey 360°", 45.569727, 7.118548, 1725),
        Panomax("torgnon-skiarea", "Torgnon - Chantorné 360°", 45.8097, 7.55566, 1860),
        Panomax("valgrisenche", "Valgrisenche - Bonne 360°", 45.6226, 7.05848, 1810),
        Panomax("rifugiodegliangeli", "Valgrisenche - Rifugio degli Angeli 360°", 45.6245, 7.02972, 2916),
        Panomax("cervinia/bec-carre", "Valtournenche - Bec Carré 360°", 45.9056, 7.67429, 2896),
    ];

    /// <summary>The site of the region's tourism: one page for all of them, and a photo each.</summary>
    /// <param name="elevation">As it is written on the photo.</param>
    private static Webcam LoveVda(string code, string name, double? latitude = null, double? longitude = null, int? elevation = null) => new(
        $"lovevda-{code}", name, "LoveVda", "https://www.lovevda.it/it/prima-di-partire/webcam",
        $"https://www.lovevda.it/Media/LovevdaResp/Cache/Webcam/big_{code}.jpg", null, latitude, longitude, elevation);

    /// <summary>A page each. The address of the photo changes with every shot, so there is the iframe the site offers.</summary>
    private static Webcam Panoramica(string address, string name, double? latitude = null, double? longitude = null)
    {
        var page = $"https://live.panoramica.it/valledaosta/{address}/";
        return new($"panoramica-{address}", name, "Panoramica", page, null, $"{page}?share=1", latitude, longitude, null);
    }

    /// <summary>A site each, at times with a page for each webcam: shown whole in an iframe, as the source offers.</summary>
    /// <param name="address">The name of the site and, when it has more than one, the page.</param>
    /// <param name="elevation">As it is in the name that the source gives it.</param>
    private static Webcam Panomax(string address, string name, double latitude, double longitude, int? elevation = null)
    {
        var parts = address.Split('/', 2);
        var page = $"https://{parts[0]}.panomax.com/{(parts.Length > 1 ? parts[1] : "")}";
        return new($"panomax-{address.Replace('/', '-')}", name, "Panomax", page, null, page, latitude, longitude, elevation);
    }
}
