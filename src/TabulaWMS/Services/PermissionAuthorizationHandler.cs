using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using TabulaWMS.Models;

namespace TabulaWMS.Services;

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ITenantService _tenantService;

    public PermissionAuthorizationHandler(
        RoleManager<IdentityRole> roleManager,
        ITenantService tenantService)
    {
        _roleManager = roleManager;
        _tenantService = tenantService;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var roleName = context.User.FindFirstValue(ClaimTypes.Role);
        var tenantId = context.User.FindFirstValue("tenant_id");
        if (string.IsNullOrWhiteSpace(roleName)
            || string.IsNullOrWhiteSpace(tenantId)
            || !string.Equals(tenantId, _tenantService.GetTenantId(), StringComparison.Ordinal))
        {
            return;
        }

        var role = await _roleManager.FindByNameAsync(roleName);
        if (role == null)
        {
            return;
        }

        var roleClaims = await _roleManager.GetClaimsAsync(role);
        if (roleClaims.Any(claim =>
            claim.Type == "permission" && claim.Value == requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
