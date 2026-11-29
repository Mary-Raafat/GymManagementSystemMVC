using GymManagementSystem.BLL.Services;
using GymManagementSystem.BLL.ViewModels.Identity;
using GymManagementSystem.DAL.Enums;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.Dbcontexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagementSystem.Tests;

public class RegistrationTests
{
    private static RegisterViewModel ValidModel(string email, string phone = "01012345678") => new()
    {
        Name = "Test User",
        Email = email,
        Phone = phone,
        DateOfBirth = new DateOnly(2000, 1, 1),
        Gender = Gender.Male,
        Password = "P@ssw0rd123",
        ConfirmPassword = "P@ssw0rd123"
    };

    [Fact]
    public async Task Register_WithValidData_CreatesLoginAndMemberProfileWithMemberRole()
    {
        await using var host = new TestHost();
        using var scope = host.CreateScope();

        var accountService = scope.ServiceProvider.GetRequiredService<IAccountService>();
        var context = scope.ServiceProvider.GetRequiredService<GymContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        var result = await accountService.RegisterMemberAsync(ValidModel("new@gym.com"));

        Assert.True(result.IsSuccess, result.ErrorMessage);

        var user = await userManager.FindByEmailAsync("new@gym.com");
        Assert.NotNull(user);

        var member = await context.Members.SingleAsync();
        Assert.Equal(user!.Id, member.AppUserId);
        Assert.Equal("new@gym.com", member.Email);

        Assert.True(await userManager.IsInRoleAsync(user, AppRoles.Member));
    }

    [Fact]
    public async Task Register_WithExistingEmail_FailsAndDoesNotCreateAnotherLogin()
    {
        await using var host = new TestHost();
        using var scope = host.CreateScope();

        var accountService = scope.ServiceProvider.GetRequiredService<IAccountService>();
        var context = scope.ServiceProvider.GetRequiredService<GymContext>();

        var first = await accountService.RegisterMemberAsync(ValidModel("dup@gym.com"));
        Assert.True(first.IsSuccess, first.ErrorMessage);

        var second = await accountService.RegisterMemberAsync(ValidModel("dup@gym.com", "01123456789"));

        Assert.True(second.IsFailure);
        Assert.Equal(nameof(RegisterViewModel.Email), second.PropertyName);
        Assert.Equal(1, await context.Members.CountAsync());
        Assert.Equal(1, await context.Users.CountAsync());
    }

    [Fact]
    public async Task Register_WithWeakPassword_FailsAndRollsBackEverything()
    {
        await using var host = new TestHost();
        using var scope = host.CreateScope();

        var accountService = scope.ServiceProvider.GetRequiredService<IAccountService>();
        var context = scope.ServiceProvider.GetRequiredService<GymContext>();

        var model = ValidModel("weak@gym.com");
        model.Password = "weak";
        model.ConfirmPassword = "weak";

        var result = await accountService.RegisterMemberAsync(model);

        Assert.True(result.IsFailure);
        Assert.Equal(nameof(RegisterViewModel.Password), result.PropertyName);
        Assert.Equal(0, await context.Members.CountAsync());
        Assert.Equal(0, await context.Users.CountAsync());
    }

    [Fact]
    public async Task Register_WithExistingPhone_FailsWithoutCreatingLogin()
    {
        await using var host = new TestHost();
        using var scope = host.CreateScope();

        var accountService = scope.ServiceProvider.GetRequiredService<IAccountService>();
        var context = scope.ServiceProvider.GetRequiredService<GymContext>();

        var first = await accountService.RegisterMemberAsync(ValidModel("one@gym.com", "01011112222"));
        Assert.True(first.IsSuccess, first.ErrorMessage);

        var second = await accountService.RegisterMemberAsync(ValidModel("two@gym.com", "01011112222"));

        Assert.True(second.IsFailure);
        Assert.Equal(nameof(RegisterViewModel.Phone), second.PropertyName);
        Assert.Equal(1, await context.Users.CountAsync());
    }
}
