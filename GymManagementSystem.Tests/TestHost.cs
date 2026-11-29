using GymManagementSystem.BLL.Services;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.DAL.Interfaces;
using GymManagementSystem.DAL.Repositories;
using GymManagementSystem.Dbcontexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagementSystem.Tests;

/// <summary>
/// بيجهّز الـ DI بـ EF Core InMemory بدل SQL Server،
/// عشان الخدمات تتجرّب من غير database حقيقية.
/// </summary>
public sealed class TestHost : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    public TestHost()
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddDbContext<GymContext>(options =>
            options.UseInMemoryDatabase($"gym-tests-{Guid.NewGuid()}"));

        services.AddIdentityCore<AppUser>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireUppercase = true;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<GymContext>();

        // مفيش AddGymManagementSystemDAL هنا لأنها بتستخدم UseSqlServer
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ISessionScheduleService, SessionScheduleService>();

        _provider = services.BuildServiceProvider();
    }

    public IServiceScope CreateScope() => _provider.CreateScope();

    public async ValueTask DisposeAsync() => await _provider.DisposeAsync();
}
