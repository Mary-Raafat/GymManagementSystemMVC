using GymManagementSystem.DAL.Identity;
using GymManagementSystem.Dbcontexts;
using Microsoft.AspNetCore.Identity;

namespace GymManagementSystem.DAL.Data
{
    public static class DataSeeder
    {
        public static async Task SeedDataAsync(
            GymContext dbcontext,
            UserManager<AppUser> userManager,
            RoleManager<AppRole> roleManager)
        {
            await RoleSeeder.SeedRolesAsync(roleManager);
            await PlanSeeder.SeedDataAsync(dbcontext);
            await CategorySeeder.SeedCategories(dbcontext);
            await GymUserseeder.SeedGymUsers(dbcontext, userManager);
            await HealthRecordSeeder.SeedHealthRecords(dbcontext);
        }
    }
}
