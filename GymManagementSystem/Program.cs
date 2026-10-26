using GymManagementSystem.DAL.Data;
using GymManagementSystem.DAL.Implementation;
using GymManagementSystem.DAL.Interceptors;
using GymManagementSystem.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using GymManagementSystem.Dbcontexts;
using GymManagementSystem.DAL;
using GymManagementSystem.BLL.Services;
using Serilog;
using Infrastructure;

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

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"); //Default

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<GymContext>();
    await context.Database.MigrateAsync();// Apply any pending migrations
    await DataSeeder.SeedDataAsync(context);
}

app.Run();
