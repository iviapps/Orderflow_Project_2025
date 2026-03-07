namespace Orderflow.Identity.DTOs.Users.Requests;

/// <summary>
/// Request model for updating own profile (self-management)
/// </summary>
public record UpdateProfileRequest
{
    /// <summary>
    /// Username
    /// </summary>
    public required string UserName { get; init; }

    /// <summary>
    /// Phone number (nullable)
    /// </summary>
    public string? PhoneNumber { get; init; }

    /// <summary>
    /// First name (optional)
    /// </summary>
    public string? FirstName { get; init; }

    /// <summary>
    /// Last name (optional)
    /// </summary>
    public string? LastName { get; init; }
}
