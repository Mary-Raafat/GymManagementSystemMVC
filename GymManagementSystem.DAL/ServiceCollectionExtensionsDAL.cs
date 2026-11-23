using GymManagementSystem.DAL.Implementation;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.DAL.Interceptors;
using GymManagementSystem.DAL.Repositories;
using GymManagementSystem.Dbcontexts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using GymManagementSystem.DAL.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace GymManagementSystem.DAL
{
    public static  class ServiceCollectionExtensionsDAL
    {
        public static IServiceCollection AddGymManagementSystemDAL(this IServiceCollection services,string connectionString)
        {
            services.AddSingleton<AuditColumnsInterceptor>();
            services.AddDbContext<GymContext>((serviceProvider, optionsBuilder) =>
            {
                var interceptor = serviceProvider.GetRequiredService<AuditColumnsInterceptor>();
                optionsBuilder.AddInterceptors(interceptor);
                optionsBuilder.UseSqlServer(connectionString);
            });

            services.AddIdentity<AppUser, AppRole>(options =>
            {
                options.Password.RequireDigit           = true;
                options.Password.RequiredLength         = 8;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireUppercase       = true;
            })
            .AddEntityFrameworkStores<GymContext>()
            .AddDefaultTokenProviders();

            //Dependency Injection
            services.AddScoped<IPlanRepository, PlanRepository>();
            services.AddScoped<IMemberRepository, MemberRepository>();
            services.AddScoped<ITrainerRepo, TrainerRepo>();
            services.AddScoped<ISessionRepo, SessionRepo>();
            services.AddScoped<IMembershipRepo, MembershipRepo>();
            services.AddScoped<IBookingRepo, BookingRepo>();

            services.AddScoped(typeof(IGenericRepo<>), typeof(GenericRepo<>));
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            return services;
        }
    }
}
