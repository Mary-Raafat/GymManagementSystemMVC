using GymManagementSystem.BLL.Common;
using GymManagementSystem.BLL.Images;
using GymManagementSystem.BLL.Mapping;
using GymManagementSystem.BLL.ViewModels.Members;
using GymManagementSystem.DAL.Interfaces;
using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Models.ValueOfObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GymManagementSystem.BLL.Services
{
    public class MemberService(
        IUnitOfWork unitOfWork,
        IImageService imageService,
        IAccountService accountService,
        ILogger<MemberService> logger) : IMemberService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IImageService _imageService = imageService;
        private readonly IAccountService _accountService = accountService;
        private readonly ILogger<MemberService> _logger = logger;

        public async Task<IEnumerable<MemberViewModel>> GetAllAsync(CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving all members.");
            var members = await _unitOfWork.Members.GetAllAsync(cancellationToken: ct);
            return members.Select(m => m.ToViewModel());
        }
        public async Task<Result> CreateAsync(
            CreateMemberViewModel viewModel,
            string password,
            ImageUpload? photo = null,
            CancellationToken ct = default)
        {
            var email = viewModel.Email.Trim().ToLowerInvariant();
            var phone = viewModel.Phone.Trim();
            var name = viewModel.Name.Trim();

            _logger.LogInformation("Attempting to create a new member with email: {Email}", email);

            if (await _unitOfWork.Members.IsEmailTakenAsync(email, ct: ct))
            {
                _logger.LogWarning("Member creation failed: Email {Email} already exists.", email);
                return Result.Failure("Email already exists.", nameof(CreateMemberViewModel.Email));
            }

            if (await _unitOfWork.Members.IsPhoneTakenAsync(phone, ct: ct))
            {
                _logger.LogWarning("Member creation failed: Phone {Phone} already exists.", phone);
                return Result.Failure("Phone number already exists.", nameof(CreateMemberViewModel.Phone));
            }
            var member = viewModel.ToEntity(name, email, phone); // ربط ال member بال view model

            // هل معانا صورة؟ لو أيوه بنحفظها الأول وناخد المفتاح النسبي
            string? savedImageKey = null;
            if (photo is not null)
            {
                var saveResult = await _imageService.SaveAsync(photo, ImageCategories.Members, ct);

                if (saveResult.IsFailure)
                {
                    _logger.LogWarning(
                        "Member creation failed while saving the photo: {Error}",
                        saveResult.ErrorMessage);

                    return Result.Failure(
                        saveResult.ErrorMessage ?? "Failed to save the photo.",
                        "Photo");
                }

                savedImageKey = saveResult.Data;
                member.Photo = savedImageKey;
            }

            // الـ AppUser والـ Member بيتعملوا مع بعض في service واحدة،
            // ولو البروفايل فشل الـ account بيترجع (rollback) جوه الـ service.
            var createResult = await _accountService.CreateMemberWithAccountAsync(member, password, ct);
            if (createResult.IsFailure)
            {
                // الصورة اتحفظت والـ DB فشل → نمسحها فورًا بدل ما تفضل ملف يتيم
                await DeleteImageQuietlyAsync(savedImageKey, ct);
                return createResult;
            }

            _logger.LogInformation("Member created successfully with ID: {MemberId}", member.ID);
            return Result.Success();

        }

        public async Task<MemberDetailsViewModel?> GetDetailsAsync(int id, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving details for member ID: {MemberId}", id);

            //عشان يعرف يجيب ال plans 
            var member = await _unitOfWork.Members.GetByIdAsync(
                id: id,
                include: query => query.Include(m => m.Memberships).ThenInclude(ms => ms.Plan),
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (member == null)
            {
                _logger.LogWarning("Member with ID {MemberId} not found.", id);
                return null;
            }

            // اشتراك فعّال = بدأ بالفعل ولسه مخلصش دلوقتي (الـ EndDate حصري)
            var now = DateTime.UtcNow;
            Membership? activeMembership = member.Memberships
                .FirstOrDefault(m => m.StartDate <= now && m.EndDate > now);

            return member.ToDetailsViewModel(activeMembership);
           
        }

        public async Task<HealthRecordDetailsViewModel?> GetHealthRecordDetailsAsync(int memberId, CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving health record for member ID: {MemberId}", memberId);

            var member = await _unitOfWork.Members.GetByIdAsync(
                id: memberId,
                trackChanges: false,
                includes: [m => m.HealthRecord],
                cancellationToken: ct);

            if (member?.HealthRecord == null)
            {
                _logger.LogWarning("Health record for member ID {MemberId} not found.", memberId);
                return null;
            }

            return member.HealthRecord.ToHealthRecordDetailsViewModel();
        }

        public async Task<EditMemberViewModel?> GetForEditAsync(int id, CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving edit data for member ID: {MemberId}", id);

            var member = await _unitOfWork.Members.GetByIdAsync(id: id, trackChanges: false, cancellationToken: ct);
            if (member == null)
            {
                _logger.LogWarning("Member with ID {MemberId} not found for editing.", id);
                return null;
            }

            return member.ToEditViewModel();
        }

        public async Task<Result> UpdateAsync(
            EditMemberViewModel viewModel,
            ImageUpload? photo = null,
            CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Attempting to update member ID: {MemberId}", viewModel.Id);

            var member = await _unitOfWork.Members.GetByIdAsync(viewModel.Id, cancellationToken: cancellationToken);
            if (member == null)
            {
                _logger.LogWarning("Member update failed: Member ID {MemberId} not found.", viewModel.Id);
                return Result.Failure("Member Not Found", nameof(viewModel.Id));
            }

            var normalizedEmail = viewModel.Email.Trim().ToLowerInvariant();
            var normalizedPhone = viewModel.Phone.Trim();
            var normalizedCity = viewModel.City.Trim();
            var normalizedStreet = viewModel.Street.Trim();

            bool isEmailChanged = member.Email != normalizedEmail;
            bool isPhoneChanged = member.Phone != normalizedPhone;
            bool isAddressChanged = member.Address == null ||
                                   member.Address.City != normalizedCity ||
                                   member.Address.Street != normalizedStreet ||
                                   member.Address.BuildingNumber != viewModel.BuildingNumber;

            if (!isEmailChanged && !isPhoneChanged && !isAddressChanged && photo is null)
            {
                _logger.LogInformation("No changes detected for member ID: {MemberId}", viewModel.Id);
                return Result.Failure("No changes were made.");
            }

            if (isEmailChanged && await _unitOfWork.Members.IsEmailTakenAsync(normalizedEmail, excludeId: viewModel.Id, ct: cancellationToken))
            {
                _logger.LogWarning("Member update failed: Email {Email} is already taken.", normalizedEmail);
                return Result.Failure("Email already exists.", nameof(viewModel.Email));
            }

            if (isPhoneChanged && await _unitOfWork.Members.IsPhoneTakenAsync(normalizedPhone, excludeId: viewModel.Id, ct: cancellationToken))
            {
                _logger.LogWarning("Member update failed: Phone number {Phone} is already taken.", normalizedPhone);
                return Result.Failure("Phone number already exists.", nameof(viewModel.Phone));
            }

            // لو في صورة جديدة: نحفظها أولًا (قبل ما نغيّر أي حاجة في الداتابيز)،
            // ولو فشل الحفظ نرجع فورًا والعضو القديم زي ما هو.
            string? newImageKey = null;
            if (photo is not null)
            {
                var saveResult = await _imageService.SaveAsync(photo, ImageCategories.Members, cancellationToken);

                if (saveResult.IsFailure)
                {
                    _logger.LogWarning(
                        "Member update failed while saving the new photo for {MemberId}: {Error}",
                        viewModel.Id,
                        saveResult.ErrorMessage);

                    return Result.Failure(
                        saveResult.ErrorMessage ?? "Failed to save the photo.",
                        nameof(EditMemberViewModel.PhotoUrl));
                }

                newImageKey = saveResult.Data;
            }

            var previousImageKey = member.Photo;

            // الـ login بيستخدم نفس الإيميل، فلازم يتغيّر مع البروفايل بدل ما الدخول يتكسر
            if (isEmailChanged)
            {
                var emailResult = await _accountService.ChangeEmailAsync(member.AppUserId, normalizedEmail, cancellationToken);
                if (emailResult.IsFailure)
                {
                    await RestoreImageAfterFailedUpdateAsync(newImageKey, cancellationToken);
                    return emailResult;
                }
            }

            member.Email = normalizedEmail;
            member.Phone = normalizedPhone;
            member.Address = new Address
            {
                City = normalizedCity,
                Street = normalizedStreet,
                BuildingNumber = viewModel.BuildingNumber
            };

            // الصورة الجديدة متتخزّنة في الـ entity قبل الحفظ، والقديمة لسه محفوظة في previousImageKey
            if (newImageKey is not null)
                member.Photo = newImageKey;

            try
            {
                _unitOfWork.Members.Update(member);
                var rowsAffected = await _unitOfWork.CompleteAsync(cancellationToken);

                if (rowsAffected == 0)
                {
                    _logger.LogError("Failed to persist updates for member ID: {MemberId}", viewModel.Id);
                    await RestoreImageAfterFailedUpdateAsync(newImageKey, cancellationToken);
                    return Result.Failure("Failed to update member.");
                }
            }
            catch (OperationCanceledException)
            {
                await RestoreImageAfterFailedUpdateAsync(newImageKey, CancellationToken.None);
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to persist updates for member ID: {MemberId}", viewModel.Id);
                await RestoreImageAfterFailedUpdateAsync(newImageKey, cancellationToken);
                return Result.Failure("Failed to update member.");
            }

            // الـ DB اتحدّث بنجاح → نمسح الصورة القديمة (best-effort، والتنظيف الدوري شبكة الأمان)
            if (newImageKey is not null && !string.IsNullOrWhiteSpace(previousImageKey))
                await DeleteImageQuietlyAsync(previousImageKey, cancellationToken);

            _logger.LogInformation("Member ID: {MemberId} updated successfully.", viewModel.Id);
            return Result.Success();
        }

        public async Task<Result> DeleteAsync(int id, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Attempting to delete member ID: {MemberId}", id);

            var member = await _unitOfWork.Members.GetByIdAsync(
                id,
                include: query => query.Include(m => m.HealthRecord)
                                       .Include(m => m.Bookings).ThenInclude(b => b.Session),
                cancellationToken: cancellationToken);

            if (member == null)
            {
                _logger.LogWarning("Member deletion failed: Member ID {MemberId} not found.", id);
                return Result.Failure("Member not found.", nameof(id));
            }

            bool hasActiveBookings = member.Bookings.Any(b => b.Session != null && b.Session.EndDate >= DateTime.UtcNow);
            if (hasActiveBookings)
            {
                _logger.LogWarning("Member deletion rejected: Member ID {MemberId} has active bookings.", id);
                return Result.Failure("Cannot delete member with active bookings.");
            }

            var imageKey = member.Photo;

            if (member.HealthRecord != null)
            {
                member.HealthRecord.IsDeleted = true;
                member.HealthRecord.DeletedAt = DateTime.UtcNow;
            }

            // الـ soft delete لسه بيسيب الصف في الداتابيز، فبنفضّي مرجع الصورة
            // عشان ميفضلش مؤشر على ملف هنحذفه في نفس العملية.
            member.Photo = null;

            await _unitOfWork.Members.SoftDeleteAsync(member, cancellationToken);
            var rowsAffected = await _unitOfWork.CompleteAsync(cancellationToken);
            if (rowsAffected == 0)
            {
                _logger.LogError("Failed to soft delete member ID: {MemberId}", id);
                member.Photo = imageKey; // رجّعنا الـ in-memory state لأن مفيش حاجة اتغيّرت فعليًا
                return Result.Failure("Failed to delete member.");
            }

            // البروفايل اتمسح (soft delete) → لازم نقفل الـ login بتاعه كمان
            var disableResult = await _accountService.DisableAccountAsync(member.AppUserId, cancellationToken);
            if (disableResult.IsFailure)
                _logger.LogWarning("Could not disable the login for member ID: {MemberId}", id);

            // الصورة مبقاش ليها صاحب → نمسحها من القرص
            await DeleteImageQuietlyAsync(imageKey, cancellationToken);

            _logger.LogInformation("Member ID: {MemberId} deleted successfully.", id);
            return Result.Success();
        }

        // لو الـ DB فشل بعد حفظ الصورة الجديدة، نرجّع الحالة القديمة ونمسح الملف الجديد
        // بدل ما يفضل ملف يتيم على القرص.
        private async Task RestoreImageAfterFailedUpdateAsync(string? newKey, CancellationToken ct)
        {
            await DeleteImageQuietlyAsync(newKey, ct);
        }

        // تنظيف best-effort: لو الحذف فشل بنسجّل وبنكمل، والتنظيف الدوري هو شبكة الأمان
        private async Task DeleteImageQuietlyAsync(string? storageKey, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
                return;

            try
            {
                var deleteResult = await _imageService.DeleteAsync(storageKey, ct);
                if (deleteResult.IsFailure)
                {
                    _logger.LogWarning(
                        "Could not remove image {StorageKey} after a failed member save: {Error}",
                        storageKey,
                        deleteResult.ErrorMessage);
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Exception while removing image {StorageKey} after a failed member save.",
                    storageKey);
            }
        }
    }
}
