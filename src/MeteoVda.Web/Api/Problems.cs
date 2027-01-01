namespace MeteoVda.Web.Api;

public static class Problems
{
    /// <summary>400, saying what is wrong with the question.</summary>
    public static IResult Invalid(string detail) => Results.Problem(detail, statusCode: StatusCodes.Status400BadRequest);
}
