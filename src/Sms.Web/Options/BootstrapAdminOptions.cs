namespace Sms.Web.Options;

public sealed class BootstrapAdminOptions
{
    public const string SectionName = "BootstrapAdmin";

    public string DisplayName { get; set; } = "Local Administrator";
    public string Login { get; set; } = "sms-admin";
}
