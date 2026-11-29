using GymManagementSystem.DAL.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GymManagementSystem.DAL.Interfaces
{
    public interface ISessionRepo : IGenericRepo<Session>
    {
        Task<bool> HasTrainerConflictAsync(int trainerId, DateTime startDate, DateTime endDate, int? excludeSessionId = null, CancellationToken ct = default);

        /// <summary>
        /// بيقفل صف الحصة (UPDLOCK + HOLDLOCK) لحد ما الـ transaction تخلص،
        /// عشان طلبين على آخر كرسي ما يعدوش السعة. لازم تتنادى جوه transaction.
        /// </summary>
        Task LockSessionRowAsync(int sessionId, CancellationToken ct = default);
    }
}
