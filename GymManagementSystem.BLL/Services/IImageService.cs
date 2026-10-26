using GymManagementSystem.BLL.Common;
using GymManagementSystem.BLL.Images;

namespace GymManagementSystem.BLL.Services
{
    public interface IImageService
    {
        /// <summary>بيحفظ الصورة ويرجّع المفتاح النسبي اللي يتخزّن في الداتابيز (category/fileName).</summary>
        Task<Result<string>> SaveAsync(ImageUpload upload, string category, CancellationToken cancellationToken);

        /// <summary>بيفتح الصورة للقراءة مع الـ content type بتاعها.</summary>
        Task<Result<ImageFile>> GetAsync(string storageKey, CancellationToken cancellationToken);

        /// <summary>بيحذف الصورة (idempotent: لو مش موجودة بيرجّع نجاح).</summary>
        Task<Result> DeleteAsync(string storageKey, CancellationToken cancellationToken);
    }
}
