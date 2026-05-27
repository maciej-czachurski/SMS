using Microsoft.Extensions.Options;
using Sms.Web.Models;
using Sms.Web.Options;
using Sms.Web.Services;

namespace Sms.Web.Tests;

public class ShareManagementServiceTests
{
    [Fact]
    public void CreateShare_UsesConfiguredAdGroupNamingAndAssignsOwner()
    {
        var service = CreateService();
        var adminId = service.BootstrapAdminUserId;
        var owner = service.AddUser(adminId, "Owner User", "owner.user", [UserRole.User]);
        var repository = service.AddRepository(adminId, "Finance", @"\\server\finance");

        service.UpdateSettings(adminId, new ShareManagementSettings
        {
            AuthenticationProvider = AuthenticationProvider.LocalActiveDirectory,
            ActiveDirectoryOrganizationalUnit = "OU=Shares,DC=corp,DC=local",
            ReadGroupPrefix = "ACL_",
            ReadGroupSuffix = "_RO",
            ReadWriteGroupPrefix = "ACL_",
            ReadWriteGroupSuffix = "_RW"
        });

        var share = service.CreateShare(adminId, "Budgets", repository.Id, owner.Id);

        Assert.Equal("//server/finance/Budgets", share.FolderPath.Replace('\\', '/'));
        Assert.Equal(owner.Id, share.OwnerId);
        Assert.Contains(share.Assignments, assignment => assignment.UserId == owner.Id && assignment.AccessLevel == ShareAccessLevel.ReadWrite);
        Assert.Collection(
            share.ProvisionedGroups.OrderBy(group => group.AccessLevel),
            readGroup =>
            {
                Assert.Equal(ShareAccessLevel.Read, readGroup.AccessLevel);
                Assert.Equal("ACL_Budgets_RO", readGroup.Name);
                Assert.Equal("OU=Shares,DC=corp,DC=local", readGroup.OrganizationalUnit);
            },
            readWriteGroup =>
            {
                Assert.Equal(ShareAccessLevel.ReadWrite, readWriteGroup.AccessLevel);
                Assert.Equal("ACL_Budgets_RW", readWriteGroup.Name);
                Assert.Equal("OU=Shares,DC=corp,DC=local", readWriteGroup.OrganizationalUnit);
            });
    }

    [Fact]
    public void ApproveRequest_ByOwner_AddsAssignmentAndMarksRequestApproved()
    {
        var service = CreateService();
        var adminId = service.BootstrapAdminUserId;
        var owner = service.AddUser(adminId, "Owner User", "owner.user", [UserRole.Owner, UserRole.User]);
        var requester = service.AddUser(adminId, "Requester User", "requester.user", [UserRole.User]);
        var repository = service.AddRepository(adminId, "Projects", @"D:\Shares");
        var share = service.CreateShare(adminId, "ProjectA", repository.Id, owner.Id);

        var request = service.RequestAccess(requester.Id, share.Id, ShareAccessLevel.Read);
        var approvedRequest = service.ApproveRequest(owner.Id, request.Id);

        Assert.Equal(ShareAccessRequestStatus.Approved, approvedRequest.Status);
        Assert.Equal(owner.Id, approvedRequest.ReviewedById);

        var updatedShare = service.Shares.Single(item => item.Id == share.Id);
        Assert.Contains(updatedShare.Assignments, assignment => assignment.UserId == requester.Id && assignment.AccessLevel == ShareAccessLevel.Read);
    }

    [Fact]
    public void AssignUserToShare_RejectsNonOwnerAndNonAdminManagers()
    {
        var service = CreateService();
        var adminId = service.BootstrapAdminUserId;
        var owner = service.AddUser(adminId, "Owner User", "owner.user", [UserRole.Owner, UserRole.User]);
        var outsider = service.AddUser(adminId, "Outsider User", "outsider.user", [UserRole.User]);
        var target = service.AddUser(adminId, "Target User", "target.user", [UserRole.User]);
        var repository = service.AddRepository(adminId, "Engineering", @"E:\Engineering");
        var share = service.CreateShare(adminId, "Specs", repository.Id, owner.Id);

        var action = () => service.AssignUserToShare(outsider.Id, share.Id, target.Id, ShareAccessLevel.ReadWrite);

        Assert.Throws<InvalidOperationException>(action);
    }

    private static ShareManagementService CreateService()
    {
        return new ShareManagementService(
            Microsoft.Extensions.Options.Options.Create(new BootstrapAdminOptions
            {
                DisplayName = "SMS Administrator",
                Login = "sms-admin"
            }));
    }
}
