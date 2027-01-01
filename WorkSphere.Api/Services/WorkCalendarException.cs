namespace WorkSphere.Api.Services;

public sealed class WorkCalendarException : Exception
{
    public int StatusCode { get; }

    public WorkCalendarException(string message, int statusCode = 400)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public static WorkCalendarException NotFound(string message) => new(message, 404);
    public static WorkCalendarException Conflict(string message) => new(message, 409);
}
