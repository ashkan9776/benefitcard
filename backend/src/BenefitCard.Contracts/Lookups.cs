using BenefitCard.Domain.Enums;

namespace BenefitCard.Contracts;

/// <summary>A role with its scope (System roles are granted directly; Company roles only via a membership) and permission codes.</summary>
public sealed record RoleDto(string Code, string Name, string? Description, RoleScope Scope, IReadOnlyList<string> Permissions);

/// <summary>A permission code with its scope.</summary>
public sealed record PermissionDto(string Code, string Description, RoleScope Scope);

/// <summary>Result of queuing SMS messages.</summary>
public sealed record QueuedSmsResult(int Queued);

/// <summary>Result of a session refresh; the new tokens are set as HttpOnly cookies.</summary>
public sealed record RefreshResultDto(DateTimeOffset AccessTokenExpiresAt);
