namespace Healthspan.Authentication.Models;

/// <summary>
/// Response for login and registration.
/// </summary>
public class FormResult
{
    /// <summary>
    /// Gets or sets a value indicating whether the action was successful.
    /// </summary>
    public bool Succeeded { get; set; }

    /// <summary>
    /// On failure, the problem details are parsed and returned in this array.
    /// </summary>
    public string[] ErrorList { get; set; } = [];

    /// <summary>
    /// Machine-readable code from the API problem details (e.g.
    /// "registration_closed"), so the UI can render a purpose-built state
    /// instead of raw API copy. Null when the API sends none.
    /// </summary>
    public string? Code { get; set; }
}