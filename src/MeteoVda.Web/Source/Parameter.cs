namespace MeteoVda.Web.Source;

/// <summary>What the archive keeps, by the number the source gives it. The others are left out.</summary>
public enum Parameter : short
{
    Temperature = 1,
    Humidity = 2,
    SnowDepth = 8,
    WindSpeed = 10,
    WindDirection = 11,
    Precipitation = 93,
}

public static class ParameterExtensions
{
    /// <summary>The name in the API.</summary>
    public static string Name(this Parameter parameter) => Of(parameter).Name;

    public static string Unit(this Parameter parameter) => Of(parameter).Unit;

    /// <summary>Whether a value can exist in nature: outside, it is an error of the instrument.</summary>
    public static bool IsPossible(this Parameter parameter, double value) =>
        value >= Of(parameter).Min && value <= Of(parameter).Max;

    private static (string Name, string Unit, double Min, double Max) Of(Parameter parameter) => parameter switch
    {
        Parameter.Temperature => ("temperature", "°C", -60, 50),
        Parameter.Humidity => ("humidity", "%", 0, 100),
        Parameter.SnowDepth => ("snow_depth", "cm", 0, 1000),
        Parameter.WindSpeed => ("wind_speed", "m/s", 0, 100),
        Parameter.WindDirection => ("wind_direction", "°", 0, 360),
        Parameter.Precipitation => ("precipitation", "mm", 0, 500),
        _ => throw new ArgumentOutOfRangeException(nameof(parameter)),
    };
}
