using GymManagementSystem.DAL.Models;
using System.Threading;
using System.Threading.Tasks;

namespace GymManagementSystem.DAL.Interfaces
{
    public interface IMembershipRepo : IGenericRepo<Membership>
    {
        Task<bool> HasActiveMembershipAsync(int memberId, CancellationToken ct = default);

        /// <summary>
        /// هل الاشتراك فعّال في اللحظة دي تحديدًا (يغطي الوقت المطلوب)؟
        /// المقارنة على مستوى اليوم: الـ EndDate حصري (exclusive).
        /// </summary>
        Task<bool> HasActiveMembershipOnAsync(int memberId, DateTime moment, CancellationToken ct = default);

        /// <summary>
        /// هل فيه اشتراك متقاطع مع الفترة [startDate, endDate)؟
        /// بيمنع إن العضو يبقى عنده اشتراكين شغالين في نفس الوقت.
        /// </summary>
        Task<bool> HasOverlappingMembershipAsync(int memberId, DateTime startDate, DateTime endDate, CancellationToken ct = default);
    }
}
