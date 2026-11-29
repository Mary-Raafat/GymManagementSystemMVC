using GymManagementSystem.DAL.Identity;
using Microsoft.AspNetCore.Identity;

namespace GymManagementSystem.DAL.Data
{
    public static class RoleSeeder
    {
        public static async Task SeedRolesAsync(RoleManager<AppRole> roleManager)
        {
            foreach (var roleName in AppRoles.All)
            {
                if (await roleManager.RoleExistsAsync(roleName))
                    continue;

                var result = await roleManager.CreateAsync(new AppRole
                {
                    Name = roleName,
                    Description = $"{roleName} role"
                });

                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new Exception($"Failed to create role '{roleName}': {errors}");
                }
            }
        }
    }
}
