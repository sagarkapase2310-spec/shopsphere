namespace ShopSphere.BuildingBlocks;

// The 4 roles of the system (see PRD section 3).
// We use constants so we never mistype a role name.
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string SupportAgent = "SupportAgent";
    public const string Customer = "Customer";

    public static readonly string[] All = { SuperAdmin, Admin, SupportAgent, Customer };
}
