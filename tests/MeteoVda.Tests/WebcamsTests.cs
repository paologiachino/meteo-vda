using System.Text.Json;
using MeteoVda.Web;
using MeteoVda.Web.Webcams;

namespace MeteoVda.Tests;

/// <summary>The list of the webcams, checked by hand, and GET /webcams.</summary>
public sealed class WebcamsTests
{
    [Fact]
    public void The_list_has_the_webcams_of_the_sources()
    {
        Assert.Equal(28, WebcamList.All.Count(w => w.Id.StartsWith("lovevda-", StringComparison.Ordinal)));
        Assert.Equal(11, WebcamList.All.Count(w => w.Id.StartsWith("panoramica-", StringComparison.Ordinal)));
        Assert.Equal(16, WebcamList.All.Count(w => w.Id.StartsWith("panomax-", StringComparison.Ordinal)));
        Assert.Equal(55, WebcamList.All.Select(w => w.Id).Distinct().Count());
    }

    [Fact]
    public void Each_has_a_photo_or_a_frame_of_its_source()
    {
        Assert.All(WebcamList.All, webcam =>
        {
            var shown = Assert.Single(new[] { webcam.ImageUrl, webcam.EmbedUrl }, url => url is not null);
            var page = new Uri(webcam.PageUrl);
            Assert.Equal("https", page.Scheme);
            Assert.Equal(page.GetLeftPart(UriPartial.Authority), new Uri(shown!).GetLeftPart(UriPartial.Authority));
        });
    }

    [Fact]
    public void A_position_is_in_the_region_or_is_not_known()
    {
        Assert.All(WebcamList.All, webcam =>
        {
            Assert.Equal(webcam.Latitude is null, webcam.Longitude is null);
            Assert.InRange(webcam.Latitude ?? 45.7, 45.46, 45.99);
            Assert.InRange(webcam.Longitude ?? 7.3, 6.79, 7.95);
        });
        // Two in the same place are a mistake of the source: one pin would hide the other
        var known = WebcamList.All.Where(w => w.Latitude is not null).Select(w => (w.Latitude, w.Longitude)).ToList();
        Assert.Equal(known.Count, known.Distinct().Count());
    }

    [Fact]
    public void An_elevation_is_of_the_region_or_is_not_known()
    {
        Assert.All(WebcamList.All, webcam => Assert.InRange(webcam.ElevationM ?? 1000, 300, 4810));
    }

    [Fact]
    public async Task The_api_gives_them_by_name_also_without_a_database()
    {
        await using var service = await RunningService.StartAsync(
            new Settings("Host=127.0.0.1;Port=1;Database=d;Username=someone;Password=x", null));

        var webcams = JsonElement.Parse(await service.Client.GetStringAsync(
            new Uri("/api/v1/webcams", UriKind.Relative), TestContext.Current.CancellationToken)).GetProperty("webcams");

        Assert.Equal(55, webcams.GetArrayLength());
        Assert.Equal(
            """{"id":"lovevda-antagnod","name":"Antagnod","source":"LoveVda","page_url":"https://www.lovevda.it/it/prima-di-partire/webcam","image_url":"https://www.lovevda.it/Media/LovevdaResp/Cache/Webcam/big_antagnod.jpg","embed_url":null,"latitude":45.8195,"longitude":7.693056,"elevation_m":1730}""",
            webcams[0].GetRawText());
        Assert.Contains(webcams.EnumerateArray(), w => w.GetRawText() ==
            """{"id":"panoramica-rhemes","name":"Val di Rhêmes","source":"Panoramica","page_url":"https://live.panoramica.it/valledaosta/rhemes/","image_url":null,"embed_url":"https://live.panoramica.it/valledaosta/rhemes/?share=1","latitude":45.578173,"longitude":7.123464,"elevation_m":null}""");
        Assert.Contains(webcams.EnumerateArray(), w => w.GetRawText() ==
            """{"id":"panomax-lathuile-chazdura","name":"La Thuile - Chaz Dura 360°","source":"Panomax","page_url":"https://lathuile.panomax.com/chazdura","image_url":null,"embed_url":"https://lathuile.panomax.com/chazdura","latitude":45.6916,"longitude":6.91623,"elevation_m":2579}""");
    }
}
