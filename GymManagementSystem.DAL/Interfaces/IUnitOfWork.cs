using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Repositories;
using GymManagementSystem.Models;
using Microsoft.EntityFrameworkCore.Storage;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GymManagementSystem.DAL.Interfaces
{
    public interface IUnitOfWork : IAsyncDisposable, IDisposable
    {
        IMemberRepository Members { get; }
        ITrainerRepo Trainers { get; }
        IPlanRepository Plans { get; }
        ISessionRepo Sessions { get; }
        IMembershipRepo Memberships { get; }
        IBookingRepo Bookings { get; }
        IGenericRepo<Category> Categories { get; }
        IGenericRepo<HealthRecord> HealthRecords { get; }

        IGenericRepo<TEntity> Repository<TEntity>() where TEntity : BaseEntity;

        Task<int> CompleteAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// بيشيل الـ entity من الـ Change Tracker، عشان EF Core ميحاولش يحفظها
        /// في أي SaveChanges جاي (زي بروفايل فشل حفظه جوه عملية إنشاء حساب).
        /// </summary>
        void Detach(object entity);

        /// <summary>
        /// بيفتح transaction على الـ database.
        /// بيرجع null لو الـ provider مش relational (زي الـ InMemory اللي في الاختبارات)
        /// لأن الـ InMemory مش بيدعم الـ transactions.
        /// </summary>
        Task<IDbContextTransaction?> BeginTransactionAsync(CancellationToken cancellationToken = default);
    }
}
