using GymManagementSystem.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementSystem.PL.Controllers
{
    /// <summary>
    /// بيقدّم الصور المحفوظة في فولدر التخزين (uploads).
    /// المسار المتوقع: /images/{category}/{fileName} مثال: /images/members/abc123.png
    /// الفحص ضد path traversal كله جوّه ImageService، فالمفتاح هنا بيتمرّ له كما هو.
    /// </summary>
    [Route("images")]
    [Authorize]
    public class ImageController(IImageService imageService) : Controller
    {
        /// <summary>
        /// بيفتح الصورة من التخزين ويبعتها بـ content type الصحيح.
        /// أسماء الملفات GUID فالمحتوى ثابت، والتخزين المؤقت للمتصفح آمن.
        /// </summary>
        [HttpGet("{**storageKey}")]
        [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)]
        public async Task<IActionResult> Get(string? storageKey, CancellationToken cancellationToken)
        {
            var result = await imageService.GetAsync(storageKey ?? string.Empty, cancellationToken);

            if (result.IsFailure || result.Data is null)
                return NotFound();

            // الـ FileStreamResult هو اللي بيقرا وبيسكّر الـ stream بعد الإرسال.
            var image = result.Data;
            return File(image.Content, image.ContentType, enableRangeProcessing: true);
        }
    }
}
