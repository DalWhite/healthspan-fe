using System.ComponentModel.DataAnnotations;

public record AddExerciseResource : IValidatableObject
{
    public Guid? WorkoutId { get; set; }
    public int? TypeId { get; set; }

    // Sets/reps are optional. A cleared field stays null (the entry is logged
    // without numbers and completed later); Range only fires when the user
    // actually types an out-of-range value, never for an empty optional field.
    [Range(1, 100, ErrorMessage = "Las series deben estar entre 1 y 100")]
    public int? Series { get; set; }

    [Range(0, 1000, ErrorMessage = "Las repeticiones deben estar entre 0 y 1000")]
    public int? Repetitions { get; set; }

    [Range(0, 10000, ErrorMessage = "El peso debe estar entre 0 y 10.000")]
    public decimal Weight { get; set; } = 0;

    public ExerciseWeightType? WeightType { get; set; } = ExerciseWeightType.Standard;

    // When WeightType == BodyWeight these two fields are used
    [Range(0, 10000, ErrorMessage = "El peso corporal debe estar entre 0 y 10.000")]
    public decimal? BodyWeight { get; set; }

    [Range(0, 10000, ErrorMessage = "El peso añadido debe estar entre 0 y 10.000")]
    public decimal? AddedWeight { get; set; }

    public List<string> Tags { get; set; } = [];

    // Block + attempt tracking. Order 0 means "append at the end" and
    // Attempts defaults to a single attempt, matching the API defaults.
    public Guid? BlockId { get; set; }
    public int Order { get; set; }
    public int Attempts { get; set; } = 1;
    public int CompletedAttempts { get; set; } = 1;
    public string? QualityIntent { get; set; }
    public string? LoadType { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        => ExerciseTagText.Validate(Tags);
}
