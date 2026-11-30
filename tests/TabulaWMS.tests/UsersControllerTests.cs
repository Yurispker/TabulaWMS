using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using TabulaWMS.Constants;
using TabulaWMS.Controllers;

namespace TabulaWMS.Tests;

public class UsersControllerTests
{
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
}
