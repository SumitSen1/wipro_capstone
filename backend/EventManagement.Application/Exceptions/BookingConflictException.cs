namespace EventManagement.Application.Exceptions;

public sealed class BookingConflictException : InvalidOperationException
{
    public BookingConflictException(string message) : base(message)
    {
    }
}
