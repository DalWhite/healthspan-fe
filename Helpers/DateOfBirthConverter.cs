using System.Globalization;
using MudBlazor;

/// <summary>
/// Date-of-birth rules for the profile date picker: which text may be typed
/// and which date may be saved.
///
/// A typed date used to be silently discarded and saved as null with no
/// message (QA report: typing "1990-05-15" lost the value). This converter
/// accepts the formats a user can plausibly type and refuses anything else
/// with a specific, non-blaming message, so the picker explains what went
/// wrong instead of losing the value. Only complete dates are accepted: a
/// lenient parse fills in whatever the text left out from today's date,
/// which used to turn "10/16" into today and store an age-0 profile.
///
/// <see cref="Validate"/> is the one rule for the value, shared by the picker,
/// the page's save guard and the wording PUT /healthprofile enforces.
///
/// Since MudBlazor 9 the picker contract is <see cref="IReversibleConverter{TIn, TOut}"/>
/// (synchronous Convert/ConvertBack); failures are signalled by throwing, and
/// the component wraps them into a ConversionResult. GetError/GetErrorMessage
/// keep the page's inline-error mechanism unchanged.
/// </summary>
public sealed class DateOfBirthConverter : IReversibleConverter<DateTime?, string?>
{
    /// <summary>Same lower bound as PUT /healthprofile.</summary>
    public static readonly DateTime MinDateOfBirth = new(1900, 1, 1);

    /// <summary>
    /// Same upper bound as PUT /healthprofile: a date of birth has to be a
    /// real past date, so today is already too late.
    /// </summary>
    public static DateTime MaxDateOfBirth => DateTime.Today.AddDays(-1);

    public const string UnparseableMessage =
        "Introduce una fecha real, por ejemplo 15/05/1990";

    /// <summary>
    /// Typed-error state. The page reads it after TextChanged to surface the
    /// converter's verdict next to the field; cleared by <see cref="Reset"/>
    /// when the profile is (re)loaded from a known-good value.
    /// </summary>
    public bool GetError { get; private set; }

    public string? GetErrorMessage { get; private set; }

    public void Reset()
    {
        GetError = false;
        GetErrorMessage = null;
    }

    /// <summary>
    /// null when the date may be saved, otherwise the message that explains
    /// why not. Empty is valid and means "no date of birth".
    /// </summary>
    public static string? Validate(DateTime? date)
    {
        if (date is null)
        {
            return null;
        }

        if (date.Value.Date > MaxDateOfBirth)
        {
            return "La fecha de nacimiento debe ser anterior a hoy.";
        }

        if (date.Value.Date < MinDateOfBirth)
        {
            return $"La fecha de nacimiento debe ser posterior a {MinDateOfBirth:yyyy-MM-dd}.";
        }

        return null;
    }

    /// <summary>
    /// Forward conversion (value -> display text) for when the picker re-renders
    /// the text from a date it already holds.
    /// </summary>
    public string? Convert(DateTime? date)
    {
        if (date is null)
        {
            return null;
        }

        var culture = CultureInfo.CurrentCulture;
        return date.Value.ToString(
            culture.DateTimeFormat.ShortDatePattern, culture);
    }

    /// <summary>
    /// Reverse conversion (typed text -> value). Throws on an invalid date so
    /// the component's TryConvertBack captures the message in a
    /// ConversionResult; the same verdict is also kept in GetError/
    /// GetErrorMessage for the page's inline error state.
    /// </summary>
    public DateTime? ConvertBack(string? text)
    {
        if (!TryParse(text, out var date))
        {
            SetError(UnparseableMessage);
            throw new InvalidOperationException(UnparseableMessage);
        }

        var message = Validate(date);
        if (message is not null)
        {
            SetError(message);
            throw new InvalidOperationException(message);
        }

        Reset();
        return date;
    }

    private void SetError(string message)
    {
        GetError = true;
        GetErrorMessage = message;
    }

    /// <summary>
    /// The single parsing rule, shared by the converter and the tests. Empty
    /// text is valid and means "no date of birth"; anything else must name a
    /// day, a month and a four-digit year.
    /// </summary>
    public static bool TryParse(string? text, out DateTime? date)
    {
        date = null;

        if (string.IsNullOrWhiteSpace(text))
            return true;

        text = text.Trim();

        foreach (var culture in new[]
        {
            CultureInfo.CurrentCulture,
            CultureInfo.InvariantCulture
        })
        {
            if (DateTime.TryParseExact(
                    text,
                    AcceptedFormats(culture),
                    culture,
                    DateTimeStyles.None,
                    out var parsed))
            {
                date = parsed.Date;
                return true;
            }
        }

        return false;
    }

    // Every format here has a day, a month and a year, so no part of the date
    // can be completed from the current date. The culture's own short pattern
    // is included so a user typing their locale's format keeps working.
    private static string[] AcceptedFormats(CultureInfo culture) =>
    [
        culture.DateTimeFormat.ShortDatePattern,
        "yyyy-M-d",
        "yyyy/M/d",
        "d/M/yyyy",
        "M/d/yyyy",
        "d-M-yyyy",
        "d MMMM yyyy",
        "MMMM d yyyy",
        "MMMM d, yyyy"
    ];
}