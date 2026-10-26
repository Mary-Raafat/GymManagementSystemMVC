namespace GymManagementSystem.BLL.Images
{
    /// <summary>
    /// صورة جاهزة للحفظ، مستقلة عن ASP.NET (مفيش IFormFile في طبقة الـ BLL).
    /// الـ Controller هو اللي بيحوّل الـ IFormFile لـ ImageUpload.
    /// </summary>
    public sealed class ImageUpload
    {
        public required Stream Content { get; init; }

        public required string FileName { get; init; }

        /// <summary>الطول المعلن من العميل — بنستخدمه كتحقق أولي، والطول الحقيقي بيتقاس وقت النسخ.</summary>
        public long Length { get; init; }
    }
}
