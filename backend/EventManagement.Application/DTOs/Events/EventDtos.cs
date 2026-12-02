using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Events;

public class CreateEventDto : IValidatableObject
{
    [Required(ErrorMessage = "Title is required.")]
    [StringLength(200, MinimumLength = 3, ErrorMessage = "Title must be between 3 and 200 characters.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(4000, MinimumLength = 10, ErrorMessage = "Description must be between 10 and 4000 characters.")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category is required.")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Start date and time is required.")]
    public DateTime StartDate { get; set; }

    [Required(ErrorMessage = "End date and time is required.")]
    public DateTime EndDate { get; set; }

    [Required(ErrorMessage = "Location is required.")]
    [StringLength(250, MinimumLength = 3, ErrorMessage = "Location must be between 3 and 250 characters.")]
    public string Location { get; set; } = string.Empty;

    [Required(ErrorMessage = "Capacity is required.")]
    [Range(1, 100000, ErrorMessage = "Capacity must be at least 1.")]
    public int Capacity { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndDate <= StartDate)
        {
            yield return new ValidationResult("End date must be later than start date.", new[] { nameof(EndDate) });
        }

        if (StartDate < DateTime.UtcNow.AddMinutes(-5))
        {
            yield return new ValidationResult("Event cannot be scheduled in the past.", new[] { nameof(StartDate) });
        }
    }
}

public class UpdateEventDto : IValidatableObject
{
    [Required(ErrorMessage = "Title is required.")]
    [StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(4000, MinimumLength = 10)]
    public string Description { get; set; } = string.Empty;

    [Required]
    public int CategoryId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    [Required]
    [StringLength(250, MinimumLength = 3)]
    public string Location { get; set; } = string.Empty;

    [Required]
    [Range(1, 100000)]
    public int Capacity { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndDate <= StartDate)
        {
            yield return new ValidationResult("End date must be later than start date.", new[] { nameof(EndDate) });
        }
    }
}

public class EventDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string OrganiserId { get; set; } = string.Empty;
    public string OrganiserName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Location { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int ConfirmedBookingsCount { get; set; }
    public int AvailableSeats => Math.Max(0, Capacity - ConfirmedBookingsCount);
    public int WaitlistCount { get; set; }
    public EventStatus Status { get; set; }
    public string StatusName => Status.ToString();
    public DateTime CreatedAt { get; set; }
}

public class EventDetailDto : EventDto
{
    public string OrganiserEmail { get; set; } = string.Empty;
    public bool IsRegistrationOpen => Status == EventStatus.Published && StartDate > DateTime.UtcNow;
    public bool IsCurrentUserBooked { get; set; }
    public BookingStatus? CurrentUserBookingStatus { get; set; }
    public int? CurrentUserBookingId { get; set; }
}

public class EventQueryParameters : IValidatableObject
{
    [StringLength(200)]
    public string? Search { get; set; }

    [Range(1, int.MaxValue)]
    public int? CategoryId { get; set; }

    public EventStatus? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? OrganiserId { get; set; }

    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 50)]
    public int PageSize { get; set; } = 10;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate.HasValue && ToDate.HasValue && FromDate > ToDate)
        {
            yield return new ValidationResult(
                "FromDate must be earlier than or equal to ToDate.",
                [nameof(FromDate), nameof(ToDate)]);
        }
    }
}
