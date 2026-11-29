using GymManagementSystem.DAL.Enums;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Models.ValueOfObjects;
using GymManagementSystem.Dbcontexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GymManagementSystem.DAL.Data
{
    public static class GymUserseeder
    {
        private const string AdminEmail = "admin@gym.com";

        public static async Task SeedGymUsers(GymContext context, UserManager<AppUser> userManager)
        {
            await SeedMemberAndTrainerProfilesAsync(context, userManager);

            // الأدمن ليه Check مستقل على إيميله، مش على وجود أي مستخدم في الجدول.
            // قبل كده كان AnyAsync() بيطلع من الميثود كلها، فأي Member/Trainer موجود
            // كان بيمنع إنشاء الأدمن نهائيًا.
            await SeedAdminAsync(userManager);
        }

        private static async Task SeedMemberAndTrainerProfilesAsync(GymContext context, UserManager<AppUser> userManager)
        {
            if (await context.GymUsers.AnyAsync())
                return;

            // كل entry فيه AppUser + Password + GymUser + Role مربوطين ببعض
            var seedData = new[]
            {
                new
                {
                    AppUser  = new AppUser { UserName = "ahmed@gmail.com", Email = "ahmed@gmail.com", IsActive = true },
                    Password = "P@ssw0rd123",
                    Role     = AppRoles.Member,
                    GymUser  = (User)new Member
                    {
                        Name        = "Ahmed Mohamed",
                        Email       = "ahmed@gmail.com",
                        Phone       = "01012345678",
                        DateOfBirth = new DateOnly(2002, 5, 10),
                        Gender      = Gender.Male,
                        JoinDate    = DateTime.Now,
                        Photo       = "member1.jpg",
                        Address     = new Address { City = "Mansoura", Street = "El Gomhoria", BuildingNumber = 15 }
                    }
                },
                new
                {
                    AppUser  = new AppUser { UserName = "sara@gmail.com", Email = "sara@gmail.com", IsActive = true },
                    Password = "P@ssw0rd123",
                    Role     = AppRoles.Member,
                    GymUser  = (User)new Member
                    {
                        Name        = "Sara Ali",
                        Email       = "sara@gmail.com",
                        Phone       = "01123456789",
                        DateOfBirth = new DateOnly(2001, 8, 20),
                        Gender      = Gender.Female,
                        JoinDate    = DateTime.Now,
                        Photo       = "member2.jpg",
                        Address     = new Address { City = "Cairo", Street = "Nasr City", BuildingNumber = 20 }
                    }
                },
                new
                {
                    AppUser  = new AppUser { UserName = "omar@gmail.com", Email = "omar@gmail.com", IsActive = true },
                    Password = "P@ssw0rd123",
                    Role     = AppRoles.Member,
                    GymUser  = (User)new Member
                    {
                        Name        = "Omar Hassan",
                        Email       = "omar@gmail.com",
                        Phone       = "01234567890",
                        DateOfBirth = new DateOnly(2000, 12, 5),
                        Gender      = Gender.Male,
                        JoinDate    = DateTime.Now,
                        Photo       = "member3.jpg",
                        Address     = new Address { City = "Alexandria", Street = "Smouha", BuildingNumber = 9 }
                    }
                },
                new
                {
                    AppUser  = new AppUser { UserName = "trainer1@gmail.com", Email = "trainer1@gmail.com", IsActive = true },
                    Password = "P@ssw0rd123",
                    Role     = AppRoles.Trainer,
                    GymUser  = (User)new Trainer
                    {
                        Name        = "Mohamed Adel",
                        Email       = "trainer1@gmail.com",
                        Phone       = "01512345678",
                        DateOfBirth = new DateOnly(1994, 3, 15),
                        Gender      = Gender.Male,
                        HireDate    = DateTime.Now,
                        Speciality  = Speciality.Bodybuilding,
                        Address     = new Address { City = "Mansoura", Street = "Toriel", BuildingNumber = 30 }
                    }
                },
                new
                {
                    AppUser  = new AppUser { UserName = "trainer2@gmail.com", Email = "trainer2@gmail.com", IsActive = true },
                    Password = "P@ssw0rd123",
                    Role     = AppRoles.Trainer,
                    GymUser  = (User)new Trainer
                    {
                        Name        = "Mona Samy",
                        Email       = "trainer2@gmail.com",
                        Phone       = "01087654321",
                        DateOfBirth = new DateOnly(1996, 11, 8),
                        Gender      = Gender.Female,
                        HireDate    = DateTime.Now,
                        Speciality  = Speciality.Bodybuilding,
                        Address     = new Address { City = "Cairo", Street = "Heliopolis", BuildingNumber = 12 }
                    }
                },
            };

            foreach (var entry in seedData)
            {
                // 1. أنشئ AppUser أولاً عشان يتولّد الـ Id
                var result = await userManager.CreateAsync(entry.AppUser, entry.Password);
                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new Exception($"Failed to create AppUser '{entry.AppUser.UserName}': {errors}");
                }

                // 2. اربط الدور بالـ account
                var roleResult = await userManager.AddToRoleAsync(entry.AppUser, entry.Role);
                if (!roleResult.Succeeded)
                {
                    var errors = string.Join(", ", roleResult.Errors.Select(e => e.Description));
                    throw new Exception($"Failed to assign role '{entry.Role}' to '{entry.AppUser.UserName}': {errors}");
                }

                // 3. اربط الـ GymUser بالـ AppUser.Id اللي اتولّد
                entry.GymUser.AppUserId = entry.AppUser.Id;
                await context.GymUsers.AddAsync(entry.GymUser);
            }

            await context.SaveChangesAsync();
        }

        // الأدمن مالوش profile (Member/Trainer) — الـ FK على GymUsers مش على AppUsers
        // idempotent: بنسأل على إيميل الأدمن نفسه، فلو موجود بنتأكد بس إن الدور متسند ليه،
        // ولو مش موجود بينشأ حتى لو الـ GymUsers فيها ألف عضو ومدرب.
        private static async Task SeedAdminAsync(UserManager<AppUser> userManager)
        {
            var admin = await userManager.FindByEmailAsync(AdminEmail);

            if (admin is null)
            {
                admin = new AppUser
                {
                    UserName = AdminEmail,
                    Email    = AdminEmail,
                    IsActive = true
                };

                var result = await userManager.CreateAsync(admin, "P@ssw0rd123");
                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new Exception($"Failed to create admin account: {errors}");
                }
            }

            if (await userManager.IsInRoleAsync(admin, AppRoles.Admin))
                return;

            var roleResult = await userManager.AddToRoleAsync(admin, AppRoles.Admin);
            if (!roleResult.Succeeded)
            {
                var errors = string.Join(", ", roleResult.Errors.Select(e => e.Description));
                throw new Exception($"Failed to assign admin role: {errors}");
            }
        }
    }
}
