using MeteoVda.Web.Source;

namespace MeteoVda.Tests;

public sealed class SourcePagesTests
{
    [Fact]
    public void Stations_are_read()
    {
        var stations = SourcePages.Stations(Recorded.Read("stations.html"));

        Assert.Equal(5, stations.Count);
        Assert.Contains(new ListedStation(1340, "La Thuile - La Grande Tête", "CF"), stations);
        Assert.Contains(new ListedStation(4020, "Aosta - Mont-Fleury", "Arpa"), stations);
    }

    [Theory]
    [InlineData("<html><body>Login</body></html>")]
    [InlineData("""<table id="table-stations"><tbody></tbody></table>""")]
    [InlineData("""<table id="table-stations"><tr data-id="x"><td>1</td><td>a</td><td>CF</td></tr></table>""")]
    [InlineData("""<table id="table-stations"><tr data-id="1"><td>1</td></tr></table>""")]
    public void A_page_without_the_list_is_not_an_empty_list(string html) =>
        Assert.Throws<SourceFormatException>(() => SourcePages.Stations(html));

    [Fact]
    public void Details_are_read() =>
        Assert.Equal(new StationDetails("Arvier", 1238, 45.6782, 7.10731), SourcePages.Details(Recorded.Read("station-1000.html")));

    [Theory]
    [InlineData("", "")]
    [InlineData("0&nbsp;°N", "0&nbsp;°E")]
    [InlineData("45.6782&nbsp;°N", "71.0731&nbsp;°E")]
    [InlineData("45.6782&nbsp;°N", "")]
    public void Coordinates_that_cannot_be_are_missing(string latitude, string longitude)
    {
        var details = SourcePages.Details($"""
            <table class="infos"><tr><th>Comune:</th><td></td></tr><tr><th>Quota:</th><td></td></tr></table>
            <table class="infos"><tr><th>Latitudine:</th><td>{latitude}</td></tr><tr><th>Longitudine:</th><td>{longitude}</td></tr></table>
            """);

        Assert.Equal(new StationDetails(null, null, null, null), details);
    }

    [Fact]
    public void A_page_without_the_tables_is_not_a_station() =>
        Assert.Throws<SourceFormatException>(() => SourcePages.Details("<html><body>Error</body></html>"));

    [Fact]
    public void The_token_is_found()
    {
        Assert.Equal(Recorded.Token, SourcePages.Token(Recorded.Read("stations.html")));
        Assert.Null(SourcePages.Token("<html><body>Login</body></html>"));
    }
}
