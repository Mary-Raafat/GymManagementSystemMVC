using GymManagementSystem.DAL.Implementation;
using GymManagementSystem.DAL.Interfaces;
using GymManagementSystem.DAL.Models;
using GymManagementSystem.Dbcontexts;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GymManagementSystem.DAL.Repositories
{
    /// <summary>
    /// سياسة التواريخ في الاشتراكات (متستخدمة في كل المقارنات):
    /// StartDate = أول لحظة في الاشتراك (inclusive).
    /// EndDate   = أول لحظة بعد نهاية الاشتراك (exclusive).
    /// يعني اشتراك 30 يوم بدأ 1 نوفمبر بينتهي 1 ديسمبر 00:00، وبيغطي لحد
    /// آخر لحظة في 30 نوفمبر. عشان كده كل المقارنات بتستخدم  start &lt;= x &lt; end
    /// ومفيش أي AddDays/&gt;= عشوائية في مكان تاني.
    /// </summary>
    public class MembershipRepo(GymContext context) : GenericRepo<Membership>(context), IMembershipRepo
    {
        private readonly GymContext _context = context;

        public Task<bool> HasActiveMembershipAsync(int memberId, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;

            // StartDate <= now: الاشتراك اللي هيبدأ الشهر الجاي مش "فعّال" دلوقتي.
            return _context.Memberships
                .AnyAsync(m => m.MemberId == memberId
                            && m.StartDate <= now
                            && m.EndDate > now, ct);
        }

        public Task<bool> HasActiveMembershipOnAsync(int memberId, DateTime moment, CancellationToken ct = default)
        {
            // المقارنة على مستوى اليوم مش اللحظة: الاشتراك بيتحسب بالأيام،
            // فحصة الساعة 6 مساءً يوم آخر يوم لازم تتحسب مغطاة.
            var dayStart = moment.Date;
            var dayEnd = dayStart.AddDays(1);

            return _context.Memberships
                .AnyAsync(m => m.MemberId == memberId
                            && m.StartDate < dayEnd
                            && m.EndDate > dayStart, ct);
        }

        public Task<bool> HasOverlappingMembershipAsync(
            int memberId,
            DateTime startDate,
            DateTime endDate,
            CancellationToken ct = default)
        {
            // تقاطع فترتين [start, end) و [m.StartDate, m.EndDate)
            return _context.Memberships
                .AnyAsync(m => m.MemberId == memberId
                            && m.StartDate < endDate
                            && m.EndDate > startDate, ct);
        }
    }
}
