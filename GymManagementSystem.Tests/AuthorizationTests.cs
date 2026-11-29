using System.Reflection;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.PL.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementSystem.Tests;

public class AuthorizationTests
{
    public static TheoryData<Type> ProtectedControllers => new()
    {
        typeof(MemberController),
        typeof(TrainerController),
        typeof(SessionController),
        typeof(MembershipController),
        typeof(PlansController),
        typeof(SessionScheduleController)
    };

    [Theory]
    [MemberData(nameof(ProtectedControllers))]
    public void ManagementControllers_RequireAdminRole(Type controller)
    {
        var authorize = controller.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorize);
        Assert.Equal(AppRoles.Admin, authorize!.Roles);
    }

    [Theory]
    [MemberData(nameof(ProtectedControllers))]
    public void AllPostActions_HaveAntiForgeryToken(Type controller)
    {
        var postActions = controller
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() is not null)
            .ToArray();

        Assert.NotEmpty(postActions);

        foreach (var action in postActions)
        {
            Assert.True(
                action.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
                $"{controller.Name}.{action.Name} is missing [ValidateAntiForgeryToken].");
        }
    }

    [Fact]
    public void MemberDeleteConfirmed_HasAntiForgeryToken()
    {
        var method = typeof(MemberController).GetMethod(nameof(MemberController.DeleteConfirmed));

        Assert.NotNull(method);
        Assert.NotNull(method!.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Fact]
    public void AccountLoginAndRegister_AllowAnonymous()
    {
        var controller = typeof(AccountController);

        foreach (var name in new[] { nameof(AccountController.Login), nameof(AccountController.Register) })
        {
            var actions = controller.GetMethods()
                .Where(m => m.Name == name)
                .ToArray();

            Assert.NotEmpty(actions);
            Assert.All(actions, action =>
                Assert.NotNull(action.GetCustomAttribute<AllowAnonymousAttribute>()));
        }
    }

    [Fact]
    public void AccountLogout_RequiresAuthenticationAndAntiForgery()
    {
        var logout = typeof(AccountController)
            .GetMethods()
            .Single(m => m.Name == nameof(AccountController.Logout)
                         && m.GetCustomAttribute<HttpPostAttribute>() is not null);

        Assert.NotNull(logout.GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(logout.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
