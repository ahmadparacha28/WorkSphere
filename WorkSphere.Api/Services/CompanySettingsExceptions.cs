namespace WorkSphere.Api.Services;

public sealed class CompanySettingsValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public CompanySettingsValidationException(string message)
        : base(message)
    {
        Errors = new Dictionary<string, string[]> { ["general"] = [message] };
    }

    public CompanySettingsValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more company profile values are invalid.")
    {
        Errors = errors;
    }
}

public sealed class CompanyLogoException : Exception
{
    public CompanyLogoException(string message) : base(message) { }
}
