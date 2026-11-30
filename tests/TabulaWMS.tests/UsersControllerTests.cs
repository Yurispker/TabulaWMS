using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TabulaWMS.Constants;
using TabulaWMS.Controllers;
using TabulaWMS.Models;

namespace TabulaWMS.Tests;

public class UsersControllerTests
{
    [Fact]
    public async Task DeleteUser_WhenTargetIsAdmin_ReturnsForbiddenWithoutDeleting()
    {
        var userManager = CreateUserManagerMock();
        var admin = new User { Id = "admin-id", Role = Roles.Admin };
        userManager.Setup(manager => manager.FindByIdAsync(admin.Id)).ReturnsAsync(admin);
        var controller = new UsersController(userManager.Object, null!, null!);

        var result = await controller.DeleteUser(admin.Id);

        var forbidden = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        userManager.Verify(manager => manager.DeleteAsync(admin), Times.Never);
    }

    [Fact]
    public async Task DeleteUser_WhenTargetHasAdminIdentityRole_ReturnsForbiddenWithoutDeleting()
    {
        var userManager = CreateUserManagerMock();
        var user = new User { Id = "admin-id", Role = Roles.None };
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        userManager.Setup(manager => manager.IsInRoleAsync(user, Roles.Admin)).ReturnsAsync(true);
        var controller = new UsersController(userManager.Object, null!, null!);

        var result = await controller.DeleteUser(user.Id);

        var forbidden = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        userManager.Verify(manager => manager.DeleteAsync(user), Times.Never);
    }

    [Fact]
    public async Task DeleteUser_WhenTargetIsNotAdmin_DeletesUserAndReturnsNoContent()
    {
        var userManager = CreateUserManagerMock();
        var user = new User { Id = "user-id", Role = Roles.None };
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        userManager.Setup(manager => manager.IsInRoleAsync(user, Roles.Admin)).ReturnsAsync(false);
        userManager.Setup(manager => manager.DeleteAsync(user)).ReturnsAsync(IdentityResult.Success);
        var controller = new UsersController(userManager.Object, null!, null!);

        var result = await controller.DeleteUser(user.Id);

        Assert.IsType<NoContentResult>(result);
        userManager.Verify(manager => manager.DeleteAsync(user), Times.Once);
    }

    [Fact]
    public async Task GetAllUsers_WhenAuthenticatedUserLacksPermission_ReturnsForbidden()
    {
        var authorizationService = new Mock<IAuthorizationService>();
        authorizationService
            .Setup(service => service.AuthorizeAsync(
                It.IsAny<ClaimsPrincipal>(),
                It.IsAny<object?>(),
                Permissions.ManageAccounts))
            .ReturnsAsync(AuthorizationResult.Failed());

        var controller = new UsersController(null!, null!, authorizationService.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        new[] { new Claim(ClaimTypes.Name, "user") },
                        "test"))
                }
            }
        };

        var result = await controller.GetAllUsers();

        var forbidden = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        Assert.NotNull(forbidden.Value);
    }

    private static Mock<UserManager<User>> CreateUserManagerMock()
    {
        var userStoreMock = new Mock<IUserStore<User>>();
        return new Mock<UserManager<User>>(
            userStoreMock.Object,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<User>(),
            Array.Empty<IUserValidator<User>>(),
            Array.Empty<IPasswordValidator<User>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(),
            NullLogger<UserManager<User>>.Instance);
    }
}
