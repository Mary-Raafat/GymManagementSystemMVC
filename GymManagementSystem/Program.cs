using GymManagementSystem.BLL.Services;
using GymManagementSystem.DAL;
using GymManagementSystem.DAL.Data;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.Dbcontexts;
using Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Security.Principal;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog
builder.Host.UseSerilog((context, configuration) =>
{
    configuration
        .MinimumLevel.Information()
        .WriteTo.Console()
        .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day);
});

builder.Services.AddGymManagementSystemDAL(builder.Configuration.GetConnectionString("DefaultConnection")!);
builder.Services.AddGymManagementSystemBLL();
builder.Services.AddGymManagementSystemInfrastructure();


// Add services to the container.
builder.Services.AddControllersWithViews();

// مسارات الـ login/الصلاحيات: أي حد مش داخل يروح لصفحة Login
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseSerilogRequestLogging();

//wwwroot 
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"); //Default

using (var scope = app.Services.CreateScope())
{

    var context     = scope.ServiceProvider.GetRequiredService<GymContext>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();
    await context.Database.MigrateAsync();
    //ليه مش بنبعت GymContext بس?
    //    لأن فيه فرق بين:
    //-DbContext: لإضافة البيانات والتعامل مع الجداول مباشرة.
    //-UserManager: لإدارة المستخدمين من خلال Identity، مع تطبيق قواعدها الأمنية.
    await DataSeeder.SeedDataAsync(context, userManager, roleManager);

}

app.Run();

// عشان WebApplicationFactory في مشروع الاختبارات يلاقي الـ entry point
public partial class Program { }
