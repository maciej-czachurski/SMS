namespace Sms.Web.Models;

public enum UserRole
{
    Admin,
    Owner,
    User
}

public enum ShareAccessLevel
{
    Read,
    ReadWrite
}

public enum ShareAccessRequestStatus
{
    Pending,
    Approved
}

public enum AuthenticationProvider
{
    LocalActiveDirectory,
    EntraId
}

public sealed class ShareManagementSettings
{
    public AuthenticationProvider AuthenticationProvider { get; set; } = AuthenticationProvider.LocalActiveDirectory;
    public string ActiveDirectoryOrganizationalUnit { get; set; } = "OU=SMS,DC=local";
    public string ReadGroupPrefix { get; set; } = "SMS_";
    public string ReadGroupSuffix { get; set; } = "_R";
    public string ReadWriteGroupPrefix { get; set; } = "SMS_";
    public string ReadWriteGroupSuffix { get; set; } = "_RW";
}

public sealed class SystemUser
{
    public Guid Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string Login { get; set; } = string.Empty;
    public HashSet<UserRole> Roles { get; set; } = [];
}

public sealed class UserGroup
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<Guid> MemberIds { get; set; } = [];
}

public sealed class RepositoryDefinition
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string RootPath { get; set; } = string.Empty;
}

public sealed class ProvisionedAdGroup
{
    public string Name { get; set; } = string.Empty;
    public ShareAccessLevel AccessLevel { get; set; }
    public string OrganizationalUnit { get; set; } = string.Empty;
}

public sealed class ShareAssignment
{
    public Guid UserId { get; set; }
    public ShareAccessLevel AccessLevel { get; set; }
}

public sealed class ShareDefinition
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid RepositoryId { get; set; }
    public Guid OwnerId { get; set; }
    public string FolderPath { get; set; } = string.Empty;
    public List<ProvisionedAdGroup> ProvisionedGroups { get; set; } = [];
    public List<ShareAssignment> Assignments { get; set; } = [];
}

public sealed class ShareAccessRequest
{
    public Guid Id { get; set; }
    public Guid ShareId { get; set; }
    public Guid RequestedById { get; set; }
    public ShareAccessLevel RequestedLevel { get; set; }
    public ShareAccessRequestStatus Status { get; set; } = ShareAccessRequestStatus.Pending;
    public Guid? ReviewedById { get; set; }
    public DateTimeOffset RequestedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
}
