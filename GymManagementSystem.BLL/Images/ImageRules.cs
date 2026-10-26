using System;

namespace GymManagementSystem.BLL.Images
{
    /// <summary>
    /// قواعد الصور الوحيدة في المشروع (حجم، امتدادات، نوع المحتوى الحقيقي).
    /// أي خدمة أو validator لازم يقرأ من هنا مش يكرّر القيم.
    /// </summary>
    public static class ImageRules
    {
        public const long MaxFileSize = 5 * 1024 * 1024; // 5 MB
        public const int MaxFileSizeInMegabytes = 5;

        /// <summary>عدد البايتات اللي محتاجينها عشان نعرف نوع الصورة (أطول توقيع هو WebP = 12).</summary>
        public const int HeaderSize = 12;

        private static readonly HashSet<string> _allowedExtensions =
            new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };

        public static IReadOnlyCollection<string> AllowedExtensions => _allowedExtensions;

        public static bool IsValidSize(long size) => size > 0 && size <= MaxFileSize;

        public static bool IsAllowedExtension(string? extension) =>
            !string.IsNullOrWhiteSpace(extension) && _allowedExtensions.Contains(extension);

        // التوقيعات الحقيقية للملفات (magic bytes) — مش الامتداد اللي المستخدم كتبه.
        private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        private static ReadOnlySpan<byte> RiffSignature => "RIFF"u8;
        private static ReadOnlySpan<byte> WebpSignature => "WEBP"u8;

        /// <summary>
        /// بيتأكد إن أول بايتات الملف فعلاً صورة مسموحة، ويرجّع الامتداد والـ content type الصح.
        /// </summary>
        public static bool TryDetectFormat(ReadOnlySpan<byte> header, out string extension, out string contentType)
        {
            extension = string.Empty;
            contentType = string.Empty;

            if (header.Length >= PngSignature.Length && header[..PngSignature.Length].SequenceEqual(PngSignature))
            {
                extension = ".png";
                contentType = "image/png";
                return true;
            }

            // JPEG: FF D8 FF
            if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            {
                extension = ".jpg";
                contentType = "image/jpeg";
                return true;
            }

            // WebP: "RIFF" .... "WEBP"
            if (header.Length >= 12 &&
                header[..4].SequenceEqual(RiffSignature) &&
                header[8..12].SequenceEqual(WebpSignature))
            {
                extension = ".webp";
                contentType = "image/webp";
                return true;
            }

            return false;
        }

        public static string? GetContentType(string? extension) =>
            extension?.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => null
            };
    }
}
