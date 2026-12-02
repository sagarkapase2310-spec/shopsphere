namespace ShopSphere.API.Authorization;

// Names of our authorization policies.
// A policy = a rule like "only Admin or Super Admin can enter".
// The rules themselves are set in ServiceExtensions.AddJwtAuthentication().
public static class Policies
{
    public const string SuperAdminOnly = "SuperAdminOnly";   // SuperAdmin
    public const string AdminOnly = "AdminOnly";             // SuperAdmin, Admin
    public const string StaffOnly = "StaffOnly";             // SuperAdmin, Admin, SupportAgent
    public const string CustomerOnly = "CustomerOnly";       // Customer
}
