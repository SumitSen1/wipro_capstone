namespace EventManagement.Domain.Enums;

public static class UserRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string EventOrganiser = "EventOrganiser";
    public const string Participant = "Participant";

    public static readonly IReadOnlyList<string> All = new[]
    {
        SuperAdmin,
        EventOrganiser,
        Participant
    };
}
