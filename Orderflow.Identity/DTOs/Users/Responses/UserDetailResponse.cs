namespace Orderflow.Identity.DTOs.Users.Responses;

/// <summary>
/// Response model for detailed user information
/// </summary>
public record UserDetailResponse
{
    /// <summary>
    /// User ID
    /// </summary>
    public required string UserId { get; init; }

    /// <summary>
    /// User email
    /// </summary>
    public required string Email { get; init; }

    /// <summary>
    /// Username
    /// </summary>
    public required string UserName { get; init; }

    /// <summary>
    /// Email confirmed status
    /// </summary>
    public bool EmailConfirmed { get; init; }

    /// <summary>
    /// Phone number
    /// </summary>
    public string? PhoneNumber { get; init; }

    /// <summary>
    /// Phone number confirmed status
    /// </summary>
    public bool PhoneNumberConfirmed { get; init; }

    /// <summary>
    /// Two-factor authentication enabled
    /// </summary>
    public bool TwoFactorEnabled { get; init; }

    /// <summary>
    /// Lockout end date (null if not locked)
    /// </summary>
    public DateTimeOffset? LockoutEnd { get; init; }

    /// <summary>
    /// Lockout enabled
    /// </summary>
    public bool LockoutEnabled { get; init; }

    /// <summary>
    /// Failed access attempts count
    /// </summary>
    public int AccessFailedCount { get; init; }

    /// <summary>
    /// User roles
    /// </summary>
    public required IEnumerable<string> Roles { get; init; }

    /// <summary>
    /// First name (optional)
    /// </summary>
    public string? FirstName { get; init; }

    /// <summary>
    /// Last name (optional)
    /// </summary>
    public string? LastName { get; init; }

    /// <summary>
    /// Profile picture URL (e.g. from Google OAuth)
    /// </summary>
    public string? ProfilePictureUrl { get; init; }
}
