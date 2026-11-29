using GymManagementSystem.BLL.Common;
using GymManagementSystem.BLL.ViewModels.Identity;
using GymManagementSystem.DAL.Models;
using System.Threading;
using System.Threading.Tasks;

namespace GymManagementSystem.BLL.Services
{
    /// <summary>
    /// القرار: كل Member وكل Trainer لازم يكون له AppUser (login)،
    /// والـ AppUserId مطلوب وعليه foreign key.
    /// فالـ service دي هي المكان الوحيد اللي بيعمل الاتنين مع بعض،
    /// ولو واحدة فشلت بنرجّع الحالة زي ما كانت.
    /// </summary>
    public interface IAccountService
    {
        /// <summary>تسجيل عضو جديد من الشاشة العامة: AppUser + Member + دور Member.</summary>
        Task<Result> RegisterMemberAsync(RegisterViewModel model, CancellationToken ct = default);

        /// <summary>إنشاء عضو من لوحة الإدارة: AppUser + Member + دور Member.</summary>
        Task<Result> CreateMemberWithAccountAsync(Member member, string password, CancellationToken ct = default);

        /// <summary>إنشاء مدرب من لوحة الإدارة: AppUser + Trainer + دور Trainer.</summary>
        Task<Result> CreateTrainerWithAccountAsync(Trainer trainer, string password, CancellationToken ct = default);

        /// <summary>بيخلي الـ AppUser.Email/UserName متطابقين مع بروفايل العضو/المدرب بعد تعديل الإيميل.</summary>
        Task<Result> ChangeEmailAsync(int appUserId, string newEmail, CancellationToken ct = default);

        /// <summary>تعطيل الدخول (بيتنداه الحذف الـ soft delete عشان الـ login ميفضلش شغال).</summary>
        Task<Result> DisableAccountAsync(int appUserId, CancellationToken ct = default);

        /// <summary>حذف الـ login نفسه (بيتنداه الـ rollback لو إنشاء البروفايل فشل).</summary>
        Task<Result> DeleteAccountAsync(int appUserId, CancellationToken ct = default);
    }
}
