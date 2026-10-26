namespace Haushalt.Core;

/// <summary>Base class of all business errors. <see cref="Exception.Message"/> is German and can be shown to the user.</summary>
public class DomainException(string message) : Exception(message);

public sealed class ValidationFailedException(IReadOnlyList<string> errors)
    : DomainException(string.Join(" ", errors))
{
    public ValidationFailedException(string error) : this([error])
    {
    }

    public IReadOnlyList<string> Errors { get; } = errors;
}

public sealed class NotFoundException(string entity, long id)
    : DomainException($"{entity} {id} nicht gefunden.")
{
    public string Entity { get; } = entity;
    public long Id { get; } = id;
}

public sealed class InvalidBackupException(string message) : DomainException(message);
