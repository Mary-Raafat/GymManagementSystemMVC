using GymManagementSystem.Configurations;
using GymManagementSystem.DAL.Configurations;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.DAL.Interceptors;
using GymManagementSystem.DAL.Models;
using GymManagementSystem.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace GymManagementSystem.Dbcontexts
{ 
    public class GymContext:IdentityDbContext<AppUser, AppRole,int>
    {
       public GymContext(DbContextOptions<GymContext> options) : base(options)
        {
        }
       

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            //modelBuilder.ApplyConfiguration(new PlanConfiguration()); //object from the class configuration
            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
            base.OnModelCreating(modelBuilder);
        }
        public DbSet<Plan> Plans { get; set; }
        public DbSet<User> GymUsers { get; set; }
        public DbSet<Category> Categories { get; set; }

        public DbSet<Member> Members => Set<Member>();
        public DbSet<Trainer> Trainers => Set<Trainer>();

        public DbSet<HealthRecord> HealthRecords { get; set; }
        public DbSet<Session> Sessions { get; set; }

        public DbSet<Membership> Memberships { get; set; }
        public DbSet<Booking> Bookings { get; set; }

    }
}
