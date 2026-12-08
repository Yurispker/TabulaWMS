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
using TabulaWMS.DTOs;
using TabulaWMS.Models;

namespace TabulaWMS.Tests;

public class UsersControllerTests
{
    [Fact]
    public async Task UpdateUser_UpdatesNameAndRoleForUserFoundById()
    {
        const string roleName = "Supervisor";
        var userManager = CreateUserManagerMock();
        var roleManager = CreateRoleManagerMock();
        var user = new User
        {
            Id = "user-id",
            Email = "user@example.com",
            Name = "Old name",
            Role = Roles.None,
            CreatedBy = "admin@example.com"
        };
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        roleManager.Setup(manager => manager.RoleExistsAsync(roleName)).ReturnsAsync(true);
        userManager.Setup(manager => manager.IsInRoleAsync(user, roleName)).ReturnsAsync(false);
        userManager.Setup(manager => manager.AddToRoleAsync(user, roleName)).ReturnsAsync(IdentityResult.Success);
        userManager.Setup(manager => manager.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);
        var controller = new UsersController(userManager.Object, roleManager.Object, null!);

        var result = await controller.UpdateUser(user.Id, new UpdateUserDto
        {
            Name = "  New name  ",
            Role = roleName
        });

        var response = Assert.IsType<OkObjectResult>(result);
        var updatedUser = Assert.IsType<UserResponseDto>(response.Value);
        Assert.Equal("New name", updatedUser.Name);
        Assert.Equal(roleName, updatedUser.Role);
        Assert.Equal("user@example.com", user.Email);
        Assert.Equal(roleName, user.Role);
        Assert.Equal("admin@example.com", user.CreatedBy);
        userManager.Verify(manager => manager.FindByIdAsync(user.Id), Times.Once);
        userManager.Verify(manager => manager.AddToRoleAsync(user, roleName), Times.Once);
        userManager.Verify(manager => manager.UpdateAsync(user), Times.Once);
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData("aDmIn")]
    public async Task UpdateUser_WhenAssigningAdminToNonAdmin_ReturnsBadRequest(string role)
    {
        var userManager = CreateUserManagerMock();
        var roleManager = CreateRoleManagerMock();
        var user = new User { Id = "user-id", Role = Roles.None };
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        var controller = new UsersController(userManager.Object, roleManager.Object, null!);

        var result = await controller.UpdateUser(user.Id, new UpdateUserDto
        {
            Name = "Updated name",
            Role = role
        });

        Assert.IsType<BadRequestObjectResult>(result);
        roleManager.Verify(manager => manager.RoleExistsAsync(It.IsAny<string>()), Times.Never);
        userManager.Verify(manager => manager.AddToRoleAsync(It.IsAny<User>(), It.IsAny<string>()), Times.Never);
        userManager.Verify(manager => manager.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Theory]
    [InlineData(Roles.None)]
    [InlineData("Supervisor")]
    public async Task UpdateUser_WhenChangingAdminRole_ReturnsBadRequest(string role)
    {
        var userManager = CreateUserManagerMock();
        var roleManager = CreateRoleManagerMock();
        var user = new User { Id = "admin-id", Role = Roles.Admin };
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        var controller = new UsersController(userManager.Object, roleManager.Object, null!);

        var result = await controller.UpdateUser(user.Id, new UpdateUserDto
        {
            Name = "Updated name",
            Role = role
        });

        Assert.IsType<BadRequestObjectResult>(result);
        roleManager.Verify(manager => manager.RoleExistsAsync(It.IsAny<string>()), Times.Never);
        userManager.Verify(manager => manager.AddToRoleAsync(It.IsAny<User>(), It.IsAny<string>()), Times.Never);
        userManager.Verify(manager => manager.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task UpdateUser_WhenAdminIdentityRoleExists_CannotChangeRole()
    {
        var userManager = CreateUserManagerMock();
        var roleManager = CreateRoleManagerMock();
        var user = new User { Id = "admin-id", Role = Roles.None };
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        userManager.Setup(manager => manager.IsInRoleAsync(user, Roles.Admin)).ReturnsAsync(true);
        var controller = new UsersController(userManager.Object, roleManager.Object, null!);

        var result = await controller.UpdateUser(user.Id, new UpdateUserDto
        {
            Name = "Updated name",
            Role = "Supervisor"
        });

        Assert.IsType<BadRequestObjectResult>(result);
        roleManager.Verify(manager => manager.RoleExistsAsync(It.IsAny<string>()), Times.Never);
        userManager.Verify(manager => manager.AddToRoleAsync(It.IsAny<User>(), It.IsAny<string>()), Times.Never);
        userManager.Verify(manager => manager.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task UpdateUser_WhenRoleIsAlreadyAssigned_DoesNotAddItAgain()
    {
        var userManager = CreateUserManagerMock();
        var roleManager = CreateRoleManagerMock();
        var user = new User { Id = "user-id", Role = Roles.Admin };
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        roleManager.Setup(manager => manager.RoleExistsAsync(Roles.Admin)).ReturnsAsync(true);
        userManager.Setup(manager => manager.IsInRoleAsync(user, Roles.Admin)).ReturnsAsync(true);
        userManager.Setup(manager => manager.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);
        var controller = new UsersController(userManager.Object, roleManager.Object, null!);

        var result = await controller.UpdateUser(user.Id, new UpdateUserDto
        {
            Name = "Updated name",
            Role = Roles.Admin
        });

        Assert.IsType<OkObjectResult>(result);
        userManager.Verify(manager => manager.AddToRoleAsync(user, Roles.Admin), Times.Never);
        userManager.Verify(manager => manager.UpdateAsync(user), Times.Once);
    }

    [Fact]
    public async Task UpdateUser_WhenRoleDoesNotExist_ReturnsBadRequest()
    {
        var userManager = CreateUserManagerMock();
        var roleManager = CreateRoleManagerMock();
        var user = new User { Id = "user-id" };
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        roleManager.Setup(manager => manager.RoleExistsAsync("Unknown")).ReturnsAsync(false);
        var controller = new UsersController(userManager.Object, roleManager.Object, null!);

        var result = await controller.UpdateUser(user.Id, new UpdateUserDto
        {
            Name = "Updated name",
            Role = "Unknown"
        });

        Assert.IsType<BadRequestObjectResult>(result);
        userManager.Verify(manager => manager.AddToRoleAsync(It.IsAny<User>(), It.IsAny<string>()), Times.Never);
        userManager.Verify(manager => manager.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task UpdateUser_WhenUserDoesNotExist_ReturnsNotFound()
    {
        var userManager = CreateUserManagerMock();
        userManager.Setup(manager => manager.FindByIdAsync("missing-id")).ReturnsAsync((User?)null);
        var controller = new UsersController(userManager.Object, null!, null!);

        var result = await controller.UpdateUser("missing-id", new UpdateUserDto
        {
            Name = "New name",
            Role = Roles.None
        });

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task UpdateUser_WhenNameIsBlank_ReturnsBadRequest(string name)
    {
        var userManager = CreateUserManagerMock();
        var controller = new UsersController(userManager.Object, null!, null!);

        var result = await controller.UpdateUser("user-id", new UpdateUserDto { Name = name });

        Assert.IsType<BadRequestObjectResult>(result);
        userManager.Verify(manager => manager.FindByIdAsync(It.IsAny<string>()), Times.Never);
    }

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

    private static Mock<RoleManager<IdentityRole>> CreateRoleManagerMock()
    {
        var roleStoreMock = new Mock<IRoleStore<IdentityRole>>();
        return new Mock<RoleManager<IdentityRole>>(
            roleStoreMock.Object,
            Array.Empty<IRoleValidator<IdentityRole>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            NullLogger<RoleManager<IdentityRole>>.Instance);
    }
}
