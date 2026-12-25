namespace NexusCRM.Domain.Identity;

public enum TenantRole
{
    Owner,
    Admin,
    SalesManager,
    SalesRepresentative,
    SupportAgent
}

public enum Permission
{
    ViewOwnLeads,
    ViewAllLeads,
    CreateLead,
    UpdateLead,
    DeleteLead,
    AssignLead,
    ImportLeads,

    ViewCustomers,
    CreateCustomer,
    UpdateCustomer,
    DeleteCustomer,

    ViewOwnDeals,
    ViewAllDeals,
    CreateDeal,
    UpdateDeal,
    DeleteDeal,
    AssignDeal,
    ManagePipelines,

    ViewAllTasks,
    ManageTasks,
    LogActivities,

    ViewReports,
    ExportCustomerData,

    ManageWorkflows,
    ManageUsers,
    ManageTeams,
    ManageOrganization,
    ViewAuditLog
}

/// <summary>Default permissions for each role. Organizations can override them, except for the Owner's.</summary>
public static class RolePermissions
{
    private static readonly Permission[] SupportAgent =
    [
        Permission.ViewCustomers, Permission.UpdateCustomer, Permission.ManageTasks, Permission.LogActivities
    ];

    private static readonly Permission[] SalesRepresentative =
    [
        .. SupportAgent,
        Permission.ViewOwnLeads, Permission.CreateLead, Permission.UpdateLead,
        Permission.CreateCustomer,
        Permission.ViewOwnDeals, Permission.CreateDeal, Permission.UpdateDeal
    ];

    private static readonly Permission[] SalesManager =
    [
        .. SalesRepresentative,
        Permission.ViewAllLeads, Permission.DeleteLead, Permission.AssignLead, Permission.ImportLeads,
        Permission.DeleteCustomer,
        Permission.ViewAllDeals, Permission.DeleteDeal, Permission.AssignDeal, Permission.ManagePipelines,
        Permission.ViewAllTasks, Permission.ViewReports, Permission.ExportCustomerData,
        Permission.ManageWorkflows, Permission.ManageTeams
    ];

    private static readonly IReadOnlyDictionary<TenantRole, IReadOnlySet<Permission>> Defaults =
        new Dictionary<TenantRole, IReadOnlySet<Permission>>
        {
            [TenantRole.Owner] = Enum.GetValues<Permission>().ToHashSet(),
            [TenantRole.Admin] = Enum.GetValues<Permission>().ToHashSet(),
            [TenantRole.SalesManager] = SalesManager.ToHashSet(),
            [TenantRole.SalesRepresentative] = SalesRepresentative.ToHashSet(),
            [TenantRole.SupportAgent] = SupportAgent.ToHashSet()
        };

    public static IReadOnlySet<Permission> DefaultsFor(TenantRole role) => Defaults[role];

    /// <summary>Applies an organization's overrides on top of the defaults. An Owner always keeps every permission.</summary>
    public static IReadOnlySet<Permission> Effective(
        TenantRole role, IEnumerable<(Permission Permission, bool IsGranted)> overrides)
    {
        if (role == TenantRole.Owner) return Defaults[role];

        var effective = Defaults[role].ToHashSet();
        foreach (var (permission, isGranted) in overrides)
        {
            if (isGranted) effective.Add(permission);
            else effective.Remove(permission);
        }
        return effective;
    }

    /// <summary>
    /// Nobody can manage someone above them or hand out a role above their own. Only an Owner can manage an Owner.
    /// </summary>
    public static bool CanManage(TenantRole actor, TenantRole target) =>
        actor == TenantRole.Owner || actor < target || (actor == TenantRole.Admin && target == TenantRole.Admin);
}
