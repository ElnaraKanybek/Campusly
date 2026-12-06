namespace CampusMarketplace.Messaging.Domain.Exceptions
{
    public class NotFoundException(string message) : Exception(message);

    public class ConflictException(string message) : Exception(message);

    public class ForbiddenException(string message) : Exception(message);

    public class LockedException(string message) : Exception(message);

    // A backing dependency (file storage) failed; the message must be safe to show a caller.
    public class DependencyUnavailableException(string message) : Exception(message);

    public class FilterValidationFailedException(List<string> errors) : Exception("One or more filters are invalid.")
    {
        public List<string> Errors { get; } = errors;
    }
}
