namespace WorkSphere.Api.Services;

public sealed class ShiftOperationException : Exception
{
    public int StatusCode { get; }

    public ShiftOperationException(string message, int statusCode = StatusCodes.Status400BadRequest)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public static ShiftOperationException NotFound(string message) =>
        new(message, StatusCodes.Status404NotFound);

    public static ShiftOperationException Conflict(string message) =>
        new(message, StatusCodes.Status409Conflict);

    public static ShiftOperationException Forbidden(string message) =>
        new(message, StatusCodes.Status403Forbidden);
}
