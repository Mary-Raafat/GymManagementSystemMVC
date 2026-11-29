using GymManagementSystem.BLL.Common;
using GymManagementSystem.BLL.Images;
using GymManagementSystem.BLL.ViewModels.Members;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GymManagementSystem.BLL.Services
{
    public interface IMemberService
    {
         Task<IEnumerable<MemberViewModel>> GetAllAsync(CancellationToken ct = default);
        /// <param name="password">كلمة السر الأولية للـ login بتاع العضو (كل عضو لازم يكون له AppUser).</param>
        /// <param name="photo">صورة العضو (اختيارية) — الـ Controller هو اللي بيحوّل الـ IFormFile لـ ImageUpload.</param>
        Task<Result> CreateAsync(CreateMemberViewModel viewModel, string password, ImageUpload? photo = null, CancellationToken ct = default);

         Task<MemberDetailsViewModel?> GetDetailsAsync(int id, CancellationToken ct = default);
         Task<HealthRecordDetailsViewModel?> GetHealthRecordDetailsAsync(int memberId, CancellationToken ct = default);

        Task<EditMemberViewModel?> GetForEditAsync(int id, CancellationToken ct = default);
        /// <param name="photo">صورة جديدة (اختيارية) — لو اتبنعت بيتعمل استبدال بالصورة القديمة.</param>
        Task<Result> UpdateAsync(EditMemberViewModel viewModel, ImageUpload? photo = null, CancellationToken cancellationToken = default);
        Task<Result>DeleteAsync(int id, CancellationToken cancellationToken);
    }
}
