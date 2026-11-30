using EventManagement.Application.DTOs.Bookings;

namespace EventManagement.Application.Interfaces;

public interface IBookingService
{
    Task<BookingResponseDto> BookEventAsync(int eventId, string userId);
    Task<IEnumerable<BookingDto>> GetUserBookingsAsync(string userId);
    Task<BookingDto?> GetBookingByIdAsync(int id, string currentUserId, bool isElevated);
    Task<bool> CancelBookingAsync(int id, string currentUserId, bool isElevated);
    Task<IEnumerable<BookingDto>> GetEventBookingsAsync(int eventId, string currentUserId, bool isSuperAdmin);
}
