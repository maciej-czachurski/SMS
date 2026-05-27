using Microsoft.Extensions.Options;
using Sms.Web.Models;
using Sms.Web.Options;

namespace Sms.Web.Services;

public sealed class ShareManagementService
{
    private readonly object syncRoot = new();
    private readonly List<SystemUser> users = [];
    private readonly List<UserGroup> groups = [];
    private readonly List<RepositoryDefinition> repositories = [];
    private readonly List<ShareDefinition> shares = [];
    private readonly List<ShareAccessRequest> requests = [];
    private readonly ShareManagementSettings settings = new();

    public ShareManagementService(IOptions<BootstrapAdminOptions> bootstrapAdmin)
    {
        var adminOptions = bootstrapAdmin.Value;
        var adminUser = new SystemUser
        {
            Id = Guid.NewGuid(),
            DisplayName = string.IsNullOrWhiteSpace(adminOptions.DisplayName) ? "Local Administrator" : adminOptions.DisplayName.Trim(),
            Login = string.IsNullOrWhiteSpace(adminOptions.Login) ? "sms-admin" : adminOptions.Login.Trim(),
            Roles = [UserRole.Admin]
        };

        users.Add(adminUser);
        BootstrapAdminUserId = adminUser.Id;
    }

    public Guid BootstrapAdminUserId { get; }

    public IReadOnlyList<SystemUser> Users
    {
        get
        {
            lock (syncRoot)
            {
                return users.Select(CloneUser).ToArray();
            }
        }
    }

    public IReadOnlyList<UserGroup> Groups
    {
        get
        {
            lock (syncRoot)
            {
                return groups.Select(CloneGroup).ToArray();
            }
        }
    }

    public IReadOnlyList<RepositoryDefinition> Repositories
    {
        get
        {
            lock (syncRoot)
            {
                return repositories.Select(CloneRepository).ToArray();
            }
        }
    }

    public IReadOnlyList<ShareDefinition> Shares
    {
        get
        {
            lock (syncRoot)
            {
                return shares.Select(CloneShare).ToArray();
            }
        }
    }

    public IReadOnlyList<ShareAccessRequest> Requests
    {
        get
        {
            lock (syncRoot)
            {
                return requests.Select(CloneRequest).ToArray();
            }
        }
    }

    public ShareManagementSettings GetSettings()
    {
        lock (syncRoot)
        {
            return CloneSettings(settings);
        }
    }

    public ShareManagementSettings UpdateSettings(Guid actingUserId, ShareManagementSettings updatedSettings)
    {
        lock (syncRoot)
        {
            EnsureAdmin(actingUserId);

            settings.AuthenticationProvider = updatedSettings.AuthenticationProvider;
            settings.ActiveDirectoryOrganizationalUnit = RequireValue(updatedSettings.ActiveDirectoryOrganizationalUnit, "Active Directory OU");
            settings.ReadGroupPrefix = updatedSettings.ReadGroupPrefix?.Trim() ?? string.Empty;
            settings.ReadGroupSuffix = updatedSettings.ReadGroupSuffix?.Trim() ?? string.Empty;
            settings.ReadWriteGroupPrefix = updatedSettings.ReadWriteGroupPrefix?.Trim() ?? string.Empty;
            settings.ReadWriteGroupSuffix = updatedSettings.ReadWriteGroupSuffix?.Trim() ?? string.Empty;

            return CloneSettings(settings);
        }
    }

    public SystemUser AddUser(Guid actingUserId, string displayName, string login, IEnumerable<UserRole> roles)
    {
        lock (syncRoot)
        {
            EnsureAdmin(actingUserId);

            var normalizedLogin = RequireValue(login, "Login");
            if (users.Any(user => string.Equals(user.Login, normalizedLogin, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"User '{normalizedLogin}' already exists.");
            }

            var normalizedRoles = roles.Distinct().ToHashSet();
            if (normalizedRoles.Count == 0)
            {
                normalizedRoles.Add(UserRole.User);
            }

            var user = new SystemUser
            {
                Id = Guid.NewGuid(),
                DisplayName = RequireValue(displayName, "Display name"),
                Login = normalizedLogin,
                Roles = normalizedRoles
            };

            users.Add(user);
            return CloneUser(user);
        }
    }

    public UserGroup AddGroup(Guid actingUserId, string name)
    {
        lock (syncRoot)
        {
            EnsureAdmin(actingUserId);

            var normalizedName = RequireValue(name, "Group name");
            if (groups.Any(group => string.Equals(group.Name, normalizedName, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Group '{normalizedName}' already exists.");
            }

            var group = new UserGroup
            {
                Id = Guid.NewGuid(),
                Name = normalizedName
            };

            groups.Add(group);
            return CloneGroup(group);
        }
    }

    public RepositoryDefinition AddRepository(Guid actingUserId, string name, string rootPath)
    {
        lock (syncRoot)
        {
            EnsureAdmin(actingUserId);

            var normalizedName = RequireValue(name, "Repository name");
            if (repositories.Any(repository => string.Equals(repository.Name, normalizedName, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Repository '{normalizedName}' already exists.");
            }

            var repository = new RepositoryDefinition
            {
                Id = Guid.NewGuid(),
                Name = normalizedName,
                RootPath = RequireValue(rootPath, "Repository path")
            };

            repositories.Add(repository);
            return CloneRepository(repository);
        }
    }

    public ShareDefinition CreateShare(Guid actingUserId, string shareName, Guid repositoryId, Guid ownerId)
    {
        lock (syncRoot)
        {
            EnsureAdmin(actingUserId);

            var repository = repositories.SingleOrDefault(item => item.Id == repositoryId)
                ?? throw new InvalidOperationException("Repository not found.");
            var owner = users.SingleOrDefault(item => item.Id == ownerId)
                ?? throw new InvalidOperationException("Owner not found.");
            var normalizedShareName = RequireValue(shareName, "Share name");

            if (shares.Any(share => share.RepositoryId == repositoryId && string.Equals(share.Name, normalizedShareName, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Share '{normalizedShareName}' already exists in repository '{repository.Name}'.");
            }

            owner.Roles.Add(UserRole.Owner);

            var share = new ShareDefinition
            {
                Id = Guid.NewGuid(),
                Name = normalizedShareName,
                RepositoryId = repository.Id,
                OwnerId = owner.Id,
                FolderPath = Path.Combine(repository.RootPath, normalizedShareName),
                ProvisionedGroups =
                [
                    CreateAdGroup(normalizedShareName, ShareAccessLevel.Read),
                    CreateAdGroup(normalizedShareName, ShareAccessLevel.ReadWrite)
                ],
                Assignments =
                [
                    new ShareAssignment
                    {
                        UserId = owner.Id,
                        AccessLevel = ShareAccessLevel.ReadWrite
                    }
                ]
            };

            shares.Add(share);
            return CloneShare(share);
        }
    }

    public ShareAccessRequest RequestAccess(Guid actingUserId, Guid shareId, ShareAccessLevel accessLevel)
    {
        lock (syncRoot)
        {
            EnsureUserExists(actingUserId);
            var share = shares.SingleOrDefault(item => item.Id == shareId)
                ?? throw new InvalidOperationException("Share not found.");

            if (share.OwnerId == actingUserId)
            {
                throw new InvalidOperationException("Owners already manage their shares.");
            }

            if (share.Assignments.Any(assignment => assignment.UserId == actingUserId))
            {
                throw new InvalidOperationException("User already has access to this share.");
            }

            if (requests.Any(request => request.ShareId == shareId && request.RequestedById == actingUserId && request.Status == ShareAccessRequestStatus.Pending))
            {
                throw new InvalidOperationException("A pending request already exists for this user.");
            }

            var request = new ShareAccessRequest
            {
                Id = Guid.NewGuid(),
                ShareId = shareId,
                RequestedById = actingUserId,
                RequestedLevel = accessLevel
            };

            requests.Add(request);
            return CloneRequest(request);
        }
    }

    public ShareAssignment AssignUserToShare(Guid actingUserId, Guid shareId, Guid userId, ShareAccessLevel accessLevel)
    {
        lock (syncRoot)
        {
            var share = shares.SingleOrDefault(item => item.Id == shareId)
                ?? throw new InvalidOperationException("Share not found.");

            EnsureCanManageShare(actingUserId, share);
            EnsureUserExists(userId);

            var assignment = share.Assignments.SingleOrDefault(item => item.UserId == userId);
            if (assignment is null)
            {
                assignment = new ShareAssignment
                {
                    UserId = userId,
                    AccessLevel = accessLevel
                };

                share.Assignments.Add(assignment);
            }
            else
            {
                assignment.AccessLevel = accessLevel;
            }

            var request = requests.SingleOrDefault(item => item.ShareId == shareId && item.RequestedById == userId && item.Status == ShareAccessRequestStatus.Pending);
            if (request is not null)
            {
                request.Status = ShareAccessRequestStatus.Approved;
                request.ReviewedById = actingUserId;
                request.ReviewedAt = DateTimeOffset.UtcNow;
            }

            return new ShareAssignment
            {
                UserId = assignment.UserId,
                AccessLevel = assignment.AccessLevel
            };
        }
    }

    public ShareAccessRequest ApproveRequest(Guid actingUserId, Guid requestId)
    {
        lock (syncRoot)
        {
            var request = requests.SingleOrDefault(item => item.Id == requestId)
                ?? throw new InvalidOperationException("Request not found.");
            if (request.Status != ShareAccessRequestStatus.Pending)
            {
                throw new InvalidOperationException("Request is already processed.");
            }

            var share = shares.SingleOrDefault(item => item.Id == request.ShareId)
                ?? throw new InvalidOperationException("Share not found.");

            EnsureCanManageShare(actingUserId, share);

            AssignUserToShare(actingUserId, share.Id, request.RequestedById, request.RequestedLevel);
            return CloneRequest(request);
        }
    }

    private ProvisionedAdGroup CreateAdGroup(string shareName, ShareAccessLevel accessLevel)
    {
        var prefix = accessLevel == ShareAccessLevel.Read ? settings.ReadGroupPrefix : settings.ReadWriteGroupPrefix;
        var suffix = accessLevel == ShareAccessLevel.Read ? settings.ReadGroupSuffix : settings.ReadWriteGroupSuffix;

        return new ProvisionedAdGroup
        {
            Name = $"{prefix}{shareName}{suffix}",
            AccessLevel = accessLevel,
            OrganizationalUnit = settings.ActiveDirectoryOrganizationalUnit
        };
    }

    private void EnsureCanManageShare(Guid actingUserId, ShareDefinition share)
    {
        var actingUser = users.SingleOrDefault(item => item.Id == actingUserId)
            ?? throw new InvalidOperationException("User not found.");
        if (share.OwnerId != actingUserId && !actingUser.Roles.Contains(UserRole.Admin))
        {
            throw new InvalidOperationException("Only the owner or an admin can manage this share.");
        }
    }

    private void EnsureAdmin(Guid actingUserId)
    {
        var user = users.SingleOrDefault(item => item.Id == actingUserId)
            ?? throw new InvalidOperationException("User not found.");
        if (!user.Roles.Contains(UserRole.Admin))
        {
            throw new InvalidOperationException("Only an admin can perform this action.");
        }
    }

    private void EnsureUserExists(Guid userId)
    {
        _ = users.SingleOrDefault(item => item.Id == userId)
            ?? throw new InvalidOperationException("User not found.");
    }

    private static string RequireValue(string? value, string fieldName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{fieldName} is required.")
            : value.Trim();
    }

    private static ShareManagementSettings CloneSettings(ShareManagementSettings source)
    {
        return new ShareManagementSettings
        {
            AuthenticationProvider = source.AuthenticationProvider,
            ActiveDirectoryOrganizationalUnit = source.ActiveDirectoryOrganizationalUnit,
            ReadGroupPrefix = source.ReadGroupPrefix,
            ReadGroupSuffix = source.ReadGroupSuffix,
            ReadWriteGroupPrefix = source.ReadWriteGroupPrefix,
            ReadWriteGroupSuffix = source.ReadWriteGroupSuffix
        };
    }

    private static SystemUser CloneUser(SystemUser source)
    {
        return new SystemUser
        {
            Id = source.Id,
            DisplayName = source.DisplayName,
            Login = source.Login,
            Roles = source.Roles.ToHashSet()
        };
    }

    private static UserGroup CloneGroup(UserGroup source)
    {
        return new UserGroup
        {
            Id = source.Id,
            Name = source.Name,
            MemberIds = [.. source.MemberIds]
        };
    }

    private static RepositoryDefinition CloneRepository(RepositoryDefinition source)
    {
        return new RepositoryDefinition
        {
            Id = source.Id,
            Name = source.Name,
            RootPath = source.RootPath
        };
    }

    private static ShareDefinition CloneShare(ShareDefinition source)
    {
        return new ShareDefinition
        {
            Id = source.Id,
            Name = source.Name,
            RepositoryId = source.RepositoryId,
            OwnerId = source.OwnerId,
            FolderPath = source.FolderPath,
            ProvisionedGroups =
            [
                .. source.ProvisionedGroups.Select(group => new ProvisionedAdGroup
                {
                    Name = group.Name,
                    AccessLevel = group.AccessLevel,
                    OrganizationalUnit = group.OrganizationalUnit
                })
            ],
            Assignments =
            [
                .. source.Assignments.Select(assignment => new ShareAssignment
                {
                    UserId = assignment.UserId,
                    AccessLevel = assignment.AccessLevel
                })
            ]
        };
    }

    private static ShareAccessRequest CloneRequest(ShareAccessRequest source)
    {
        return new ShareAccessRequest
        {
            Id = source.Id,
            ShareId = source.ShareId,
            RequestedById = source.RequestedById,
            RequestedLevel = source.RequestedLevel,
            Status = source.Status,
            ReviewedById = source.ReviewedById,
            RequestedAt = source.RequestedAt,
            ReviewedAt = source.ReviewedAt
        };
    }
}
