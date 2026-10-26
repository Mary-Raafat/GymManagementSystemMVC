using GymManagementSystem.BLL.Common;
using GymManagementSystem.BLL.Images;
using GymManagementSystem.BLL.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Buffers;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure
{
    public sealed class ImageService : IImageService
    {
        private const int BufferSize = 81920;
        private const string StoragePathConfigurationKey = "ImageStorage:Path";

        // المفاتيح بتتخزّن بـ "/" وممكن تيجي بـ "\" من ويندوز.
        private static readonly char[] KeySeparators = ['/', '\\'];

        private readonly string _storagePath;
        private readonly string _storageRoot;
        private readonly ILogger<ImageService> _logger;

        public ImageService(
            IConfiguration configuration,
            IHostEnvironment environment,
            ILogger<ImageService> logger)
        {
            _logger = logger;

            var configuredPath = configuration[StoragePathConfigurationKey];
            if (string.IsNullOrWhiteSpace(configuredPath))
                throw new InvalidOperationException(
                    $"'{StoragePathConfigurationKey}' is not configured.");

            _storagePath = Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : Path.Combine(environment.ContentRootPath, configuredPath)));

            _storageRoot = _storagePath.EndsWith(Path.DirectorySeparatorChar)
                ? _storagePath
                : _storagePath + Path.DirectorySeparatorChar;
        }



        //Get
        public Task<Result<ImageFile>> GetAsync(string storageKey, CancellationToken cancellationToken)
        {
            if (!TryResolvePath(storageKey, out var fullPath))
                return Task.FromResult(Result<ImageFile>.Failure("Invalid storage key."));

            var contentType = ImageRules.GetContentType(Path.GetExtension(fullPath));
            if (contentType is null)
                return Task.FromResult(Result<ImageFile>.Failure("Invalid storage key."));

            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                // FileShare.Delete: يسمح بالحذف/الاستبدال على ويندوز طول ما الـ stream مفتوح.
                var stream = new FileStream(
                    fullPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read | FileShare.Delete,
                    BufferSize,
                    FileOptions.Asynchronous | FileOptions.SequentialScan);

                return Task.FromResult(Result<ImageFile>.Success(new ImageFile(stream, contentType)));
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                // مفيش File.Exists قبلها: الملف ممكن يتمسح بين اللحظتين، فالفتح نفسه هو الفحص.
                return Task.FromResult(Result<ImageFile>.Failure("Image not found."));
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to open the image {StorageKey}.", storageKey);
                return Task.FromResult(Result<ImageFile>.Failure("Failed to read the image."));
            }
        }



        //Save
        public async Task<Result<string>> SaveAsync(
            ImageUpload upload,
            string category,
            CancellationToken cancellationToken)
        {
            // 1) التحقق الأولي
            if (upload is null)
                return Result<string>.Failure("File is required.");

            if (!ImageCategories.IsValid(category))
                return Result<string>.Failure(
                    $"Image category is not allowed. Allowed categories: {string.Join(", ", ImageCategories.All)}.");

            if (!ImageRules.IsValidSize(upload.Length))
                return Result<string>.Failure(
                    $"File size must be between 1 byte and {ImageRules.MaxFileSizeInMegabytes} MB.");

            if (!ImageRules.IsAllowedExtension(Path.GetExtension(upload.FileName)))
                return Result<string>.Failure(
                    $"File type is not allowed. Allowed extensions: {string.Join(", ", ImageRules.AllowedExtensions)}.");

            if (upload.Content is null || !upload.Content.CanRead)
                return Result<string>.Failure("File content is not readable.");

            cancellationToken.ThrowIfCancellationRequested();

            // الـ category مضمون إنه من الـ whitelist، فالمسار هنا آمن.
            var categoryPath = Path.Combine(_storagePath, category);
            var temporaryPath = Path.Combine(categoryPath, $"{Guid.NewGuid():N}.tmp");
            var moved = false;

            try
            {
                Directory.CreateDirectory(categoryPath);

                long written;
                bool withinLimit;

                // 2) نكتب على ملف مؤقت أول، فالملف النهائي بيتظهر مرة واحدة بس وبمحتوى كامل.
                await using (var destination = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    BufferSize,
                    FileOptions.Asynchronous))
                {
                    withinLimit = await CopyWithLimitAsync(
                        upload.Content,
                        destination,
                        ImageRules.MaxFileSize,
                        cancellationToken);

                    written = destination.Length;
                }

                // الطول المعلن ممكن يكون كذب، فبنقيس اللي اتكتب فعلاً.
                if (!withinLimit)
                    return Result<string>.Failure(
                        $"File size must be between 1 byte and {ImageRules.MaxFileSizeInMegabytes} MB.");

                if (written == 0)
                    return Result<string>.Failure("File is empty.");

                // 3) تحقق من المحتوى الحقيقي (magic bytes) مش من الامتداد
                if (!TryDetectFormatFromFile(temporaryPath, out var extension, out _))
                {
                    _logger.LogWarning(
                        "Rejected uploaded content that is not a supported image. Declared file name: {FileName}",
                        upload.FileName);

                    return Result<string>.Failure("File content is not a supported image.");
                }

                var fileName = $"{Guid.NewGuid():N}{extension}";
                var fullPath = Path.Combine(categoryPath, fileName);

                // 4) Move على نفس الفوليوم = atomic، مفيش ملف نصفي هيظهر للقراءة.
                File.Move(temporaryPath, fullPath, overwrite: false);
                moved = true;

                // 5) المفتاح النسبي اللي يتخزّن في الداتابيز
                return Result<string>.Success($"{category}/{fileName}");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                // التفاصيل للسيرفر بس، العميل بياخد رسالة عامة.
                _logger.LogError(exception, "Failed to save an image in category {Category}.", category);
                return Result<string>.Failure("Failed to save the image.");
            }
            finally
            {
                if (!moved)
                {
                    TryDeleteFile(temporaryPath);

                    // لو الفولدر اتعمل في الاستدعاء ده ومكانش فيه حاجة، نرجّع التخزين زي ما كان
                    TryDeleteEmptyDirectory(categoryPath);
                }
            }
        }
        



        //Delete
        public Task<Result> DeleteAsync(string storageKey, CancellationToken cancellationToken)
        {
            if (!TryResolvePath(storageKey, out var fullPath))
                return Task.FromResult(Result.Failure("Invalid storage key."));

            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                // idempotent: لو الملف مش موجود File.Delete مش بيعمل حاجة
                File.Delete(fullPath);

                // تنظيف فولدر الـ category لو بقى فاضي
                TryDeleteEmptyDirectory(Path.GetDirectoryName(fullPath));

                return Task.FromResult(Result.Success());
            }
            catch (DirectoryNotFoundException)
            {
                // الفولدر نفسه مش موجود (أو اتمسح قبل كده) → مفيش حاجة نحذفها، والنية idempotent.
                return Task.FromResult(Result.Success());
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to delete the image {StorageKey}.", storageKey);
                return Task.FromResult(Result.Failure("Failed to delete the image."));
            }
        }

        /// <summary>
        /// بيحوّل مفتاح نسبي لمسار كامل جوّه فولدر التخزين، أو بيرفض لو المفتاح مش آمن.
        /// </summary>
        private bool TryResolvePath(string? storageKey, out string fullPath)
        {
            fullPath = string.Empty;

            if (string.IsNullOrWhiteSpace(storageKey))
                return false;

            // مسار مطلق أو drive (C:\ أو /etc) مرفوض من الأول
            if (Path.IsPathRooted(storageKey))
                return false;

            var segments = storageKey.Split(KeySeparators, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0)
                return false;

            foreach (var segment in segments)
            {
                if (segment is "." or "..")
                    return false;

                // ':' مرفوض على كل الأنظمة (Alternate Data Streams على ويندوز)
                if (segment.Contains(':') || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    return false;
            }

            fullPath = Path.GetFullPath(Path.Combine(_storagePath, Path.Combine(segments)));

            // دفاع إضافي: المسار النهائي لازم يكون جوّه الـ root.
            return fullPath.StartsWith(_storageRoot, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryDetectFormatFromFile(string path, out string extension, out string contentType)
        {
            extension = string.Empty;
            contentType = string.Empty;

            Span<byte> header = stackalloc byte[ImageRules.HeaderSize];
            var read = 0;

            using (var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                ImageRules.HeaderSize,
                FileOptions.None))
            {
                while (read < header.Length)
                {
                    var current = stream.Read(header[read..]);
                    if (current <= 0)
                        break;

                    read += current;
                }
            }

            return read > 0 && ImageRules.TryDetectFormat(header[..read], out extension, out contentType);
        }

        /// <summary>بينسخ بحد أقصى، ولو العميل بعت أكتر بيرجّع false بدل ما يملأ الديسك.</summary>
        private static async Task<bool> CopyWithLimitAsync(
            Stream source,
            Stream destination,
            long limit,
            CancellationToken cancellationToken)
        {
            var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);

            try
            {
                long total = 0;
                int read;

                while ((read = await source.ReadAsync(
                    buffer.AsMemory(0, buffer.Length),
                    cancellationToken)) > 0)
                {
                    total += read;

                    if (total > limit)
                        return false;

                    await destination.WriteAsync(
                        buffer.AsMemory(0, read),
                        cancellationToken);
                }

                return true;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        private void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception exception)
            {
                // best-effort: ملف مؤقت مش خطير، بس بنسجّله
                _logger.LogWarning(exception, "Could not remove the temporary image file {Path}.", path);
            }
        }

        private void TryDeleteEmptyDirectory(string? directory)
        {
            if (string.IsNullOrEmpty(directory))
                return;

            if (string.Equals(
                Path.TrimEndingDirectorySeparator(directory),
                _storagePath,
                StringComparison.Ordinal))
            {
                return; // متلمسش فولدر التخزين نفسه
            }

            try
            {
                if (Directory.Exists(directory) &&
                    !Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory);
                }
            }
            catch (Exception exception)
            {
                _logger.LogDebug(exception, "Could not remove the empty image directory {Directory}.", directory);
            }
        }
    }
}
