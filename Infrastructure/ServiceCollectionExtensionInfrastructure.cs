using GymManagementSystem.BLL.Services;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Infrastructure
{
    public static class ServiceCollectionExtensionInfrastructure
    {
        public static IServiceCollection AddGymManagementSystemInfrastructure(this IServiceCollection services)
        {
            // الـ ImageService مفيش فيه state متغيّر (المسار بيتحسب مرة واحدة)، فـ Singleton أنسب وأخف.
            services.AddSingleton<IImageService, ImageService>();
            return services;
        }

    }
}
