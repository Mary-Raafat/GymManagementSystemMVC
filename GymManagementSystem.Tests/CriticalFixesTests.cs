using GymManagementSystem.BLL.Services;
using GymManagementSystem.BLL.ViewModels.SessionSchedule;
using GymManagementSystem.DAL.Data;
using GymManagementSystem.DAL.Enums;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Models.ValueOfObjects;
using GymManagementSystem.Dbcontexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagementSystem.Tests;

/// <summary>
/// تغطية الأخطاء الحرجة اللي اتصلحت:
/// 1) الأدمن لازم يتعمل حتى لو GymUsers فيها بيانات بالفعل، ومن غير تكرار.
/// 2) نهاية الاشتراك حصرية، وآخر يوم في الاشتراك بيتحسب كامل مهما كانت ساعة الحصة.
/// </summary>
public class CriticalFixesTests
{
    private static Member NewMember(string email, string phone) => new()
    {
        Name = "Test Member",
        Email = email,
        Phone = phone,
        DateOfBirth = new DateOnly(2000, 1, 1),
        Gender = Gender.Male,
        JoinDate = DateTime.UtcNow,
        Address = new Address { City = "Cairo", Street = "Test", BuildingNumber = 1 },
        AppUserId = Random.Shared.Next(1, 100000)
    };

    private static async Task<Session> AddSessionAsync(GymContext context, DateTime start)
    {
        var category = new Category { Name = "Fitness", CreatedAt = DateTime.UtcNow };
        var trainer = new Trainer
        {
            Name = "Coach",
            Email = $"coach{Random.Shared.Next(1, 100000)}@gym.com",
            Phone = "01111111111",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Gender = Gender.Male,
            HireDate = DateTime.UtcNow,
            Speciality = Speciality.Bodybuilding,
            Address = new Address { City = "Cairo", Street = "Test", BuildingNumber = 1 },
            AppUserId = Random.Shared.Next(100001, 200000)
        };

        context.Categories.Add(category);
        context.Trainers.Add(trainer);
        await context.SaveChangesAsync();

        var session = new Session
        {
            Description = "Test session",
            Capacity = 10,
            StartDate = start,
            EndDate = start.AddHours(1),
            CategoryId = category.ID,
            TrainerId = trainer.ID,
            CreatedAt = DateTime.UtcNow
        };

        context.Sessions.Add(session);
        await context.SaveChangesAsync();
        return session;
    }

    private static BookSessionViewModel BookingFor(int sessionId, int memberId) => new()
    {
        SessionId = sessionId,
        MemberId = memberId,
        CategoryName = "Fitness",
        TrainerName = "Coach",
        DateDisplay = "today",
        TimeRangeDisplay = "now"
    };

    [Fact]
    public async Task SeedGymUsers_WhenGymUsersAlreadyHasData_StillCreatesAdminOnce()
    {
        await using var host = new TestHost();
        using var scope = host.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<GymContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

        await RoleSeeder.SeedRolesAsync(roleManager);

        // database شغالة بالفعل فيها عضو — الحالة اللي كانت بتخلي الأدمن ميتعملش
        context.GymUsers.Add(NewMember("existing@gym.com", "01000000000"));
        await context.SaveChangesAsync();

        await GymUserseeder.SeedGymUsers(context, userManager);

        var admin = await userManager.FindByEmailAsync("admin@gym.com");
        Assert.NotNull(admin);
        Assert.True(await userManager.IsInRoleAsync(admin!, AppRoles.Admin));

        // تشغيل تاني: لازم يكون idempotent، من غير حساب أدمن مكرر
        await GymUserseeder.SeedGymUsers(context, userManager);
        Assert.Equal(1, await context.Users.CountAsync(u => u.Email == "admin@gym.com"));
    }

    [Fact]
    public async Task Book_OnTheLastMembershipDay_IsAllowedEvenIfMembershipEndsEarlierThatDay()
    {
        await using var host = new TestHost();
        using var scope = host.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<GymContext>();
        var schedule = scope.ServiceProvider.GetRequiredService<ISessionScheduleService>();

        var member = NewMember("lastday@gym.com", "01000000001");
        context.Members.Add(member);
        await context.SaveChangesAsync();

        var sessionStart = DateTime.UtcNow.Date.AddDays(1).AddHours(18);
        var session = await AddSessionAsync(context, sessionStart);

        // الاشتراك بينتهي 8 الصبح يوم الحصة — اليوم كله لسه مغطى
        context.Memberships.Add(new Membership
        {
            MemberId = member.ID,
            PlanId = 1,
            StartDate = sessionStart.Date.AddDays(-30),
            EndDate = sessionStart.Date.AddHours(8),
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();

        var result = await schedule.BookMemberAsync(BookingFor(session.ID, member.ID));

        Assert.True(result.IsSuccess, result.ErrorMessage);
    }

    [Fact]
    public async Task Book_WhenMembershipEndsBeforeTheSessionDay_IsRejected()
    {
        await using var host = new TestHost();
        using var scope = host.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<GymContext>();
        var schedule = scope.ServiceProvider.GetRequiredService<ISessionScheduleService>();

        var member = NewMember("ended@gym.com", "01000000002");
        context.Members.Add(member);
        await context.SaveChangesAsync();

        var sessionStart = DateTime.UtcNow.Date.AddDays(1).AddHours(18);
        var session = await AddSessionAsync(context, sessionStart);

        // الـ EndDate حصري: منتصف ليل يوم الحصة معناه إن اليوم نفسه بره الاشتراك
        context.Memberships.Add(new Membership
        {
            MemberId = member.ID,
            PlanId = 1,
            StartDate = sessionStart.Date.AddDays(-30),
            EndDate = sessionStart.Date,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();

        var result = await schedule.BookMemberAsync(BookingFor(session.ID, member.ID));

        Assert.True(result.IsFailure);
        Assert.Contains("membership", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }
}
