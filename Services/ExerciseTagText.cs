using System.ComponentModel.DataAnnotations;

public static class ExerciseTagText
{
    public const int MaximumCount = 5;
    public const int MaximumLength = 30;

    public static List<string> Parse(string? text)
        => (text ?? string.Empty)
            .Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries
                | StringSplitOptions.TrimEntries)
            .Select(Normalize)
            .Where(tag => tag.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static string Format(IEnumerable<string>? tags)
        => string.Join(", ", Normalize(tags));

    public static List<string> Normalize(IEnumerable<string>? tags)
        => (tags ?? [])
            .Select(Normalize)
            .Where(tag => tag.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static IEnumerable<ValidationResult> Validate(
        IEnumerable<string>? tags)
    {
        var normalized = Normalize(tags);
        if (normalized.Count > MaximumCount)
        {
            yield return new ValidationResult(
                $"Usa como máximo {MaximumCount} etiquetas de entrenamiento.",
                [nameof(AddExerciseResource.Tags)]);
        }

        if (normalized.Any(tag => tag.Length > MaximumLength))
        {
            yield return new ValidationResult(
                $"Las etiquetas de entrenamiento deben tener como máximo {MaximumLength} caracteres.",
                [nameof(AddExerciseResource.Tags)]);
        }
    }

    private static string Normalize(string? tag)
        => string.Join(
            " ",
            (tag ?? string.Empty)
                .Trim()
                .TrimStart('#')
                .Split(
                    ' ',
                    StringSplitOptions.RemoveEmptyEntries
                    | StringSplitOptions.TrimEntries));
}
