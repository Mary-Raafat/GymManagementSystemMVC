using GymManagementSystem.BLL.Common;
using GymManagementSystem.BLL.ViewModels.Identity;
using GymManagementSystem.DAL.Enums;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.DAL.Interfaces;
using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Models.ValueOfObjects;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GymManagementSystem.BLL.Services
{
    public class AccountService(
        UserManager<AppUser> userManager,
        RoleManager<AppRole> roleManager,
        IUnitOfWork unitOfWork,
        ILogger<AccountService> logger) : IAccountService
    {
        private readonly UserManager<AppUser> _userManager = userManager;
        private readonly RoleManager<AppRole> _roleManager = roleManager;
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly ILogger<AccountService> _logger = logger;

        public async Task<Result> RegisterMemberAsync(RegisterViewModel model, CancellationToken ct = default)
        {
            var email = model.Email.Trim().ToLowerInvariant();
            var phone = model.Phone.Trim();

            if (await _unitOfWork.Members.IsEmailTakenAsync(email, ct: ct))
            {
                _logger.LogWarning("Registration failed: Email {Email} already exists.", email);
                return Result.Failure("Email already exists.", nameof(RegisterViewModel.Email));
            }

            if (await _unitOfWork.Members.IsPhoneTakenAsync(phone, ct: ct))
            {
                _logger.LogWarning("Registration failed: Phone {Phone} already exists.", phone);
                return Result.Failure("Phone number already exists.", nameof(RegisterViewModel.Phone));
            }

            var member = new Member
            {
                Name = model.Name.Trim(),
                Email = email,
                Phone = phone,
                DateOfBirth = model.DateOfBirth,
                Gender = model.Gender,
                JoinDate = DateTime.UtcNow,
                // Address ملكية (owned type) وأعمدتها NOT NULL، فمن غيرها الـ INSERT بيفشل
                Address = new Address
                {
                    City = model.City.Trim(),
                    Street = model.Street.Trim(),
                    BuildingNumber = model.BuildingNumber
                }
            };

            return await CreateWithAccountAsync(
                member,
                AccountKind.Member,
                model.Password,
                ct);
        }

        public Task<Result> CreateMemberWithAccountAsync(Member member, string password, CancellationToken ct = default)
        {
            return CreateWithAccountAsync(member, AccountKind.Member, password, ct);
        }

        public Task<Result> CreateTrainerWithAccountAsync(Trainer trainer, string password, CancellationToken ct = default)
        {
            return CreateWithAccountAsync(trainer, AccountKind.Trainer, password, ct);
        }

        public async Task<Result> ChangeEmailAsync(int appUserId, string newEmail, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(appUserId.ToString());
            if (user == null)
            {
                _logger.LogWarning("Cannot change the email: AppUser {AppUserId} was not found.", appUserId);
                return Result.Failure("The linked login account was not found.");
            }

            var normalizedEmail = newEmail.Trim().ToLowerInvariant();
            if (string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))
                return Result.Success();

            user.Email = normalizedEmail;
            user.UserName = normalizedEmail;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                _logger.LogWarning("Failed to update the login email for AppUser {AppUserId}: {Errors}", appUserId, errors);
                return Result.Failure(errors, nameof(User.Email));
            }

            return Result.Success();
        }

        public async Task<Result> DisableAccountAsync(int appUserId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(appUserId.ToString());
            if (user == null)
            {
                _logger.LogWarning("Cannot disable the login: AppUser {AppUserId} was not found.", appUserId);
                return Result.Failure("The linked login account was not found.");
            }

            if (!user.IsActive)
                return Result.Success();

            user.IsActive = false;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                _logger.LogWarning("Failed to disable AppUser {AppUserId}: {Errors}", appUserId, errors);
                return Result.Failure(errors);
            }

            return Result.Success();
        }

        public async Task<Result> DeleteAccountAsync(int appUserId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(appUserId.ToString());
            if (user == null)
                return Result.Success();

            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                _logger.LogWarning("Failed to delete AppUser {AppUserId}: {Errors}", appUserId, errors);
                return Result.Failure(errors);
            }

            return Result.Success();
        }

      
        private async Task<Result> CreateWithAccountAsync(User profile, AccountKind kind, string password, CancellationToken ct)
        {
            var role = kind == AccountKind.Member ? AppRoles.Member : AppRoles.Trainer;
            var email = profile.Email;

            // إيميل الـ login مينفعش يتكرر حتى لو مش موجود في GymUsers
            if (await _userManager.FindByEmailAsync(email) != null)
            {
                _logger.LogWarning("Account creation failed: login {Email} already exists.", email);
                return Result.Failure("Email already exists.", nameof(User.Email));
            }

            // الـ AppUser والـ profile بيتعملوا جوه transaction واحدة.
            // UserManager بياخد نفس الـ GymContext (نفس الـ scope) فكل الـ SaveChanges
            // اللي بيعملها جوه العملية دي بتتحفظ جوه نفس الـ transaction،
            // ولو إنشاء البروفايل فشل بنرجّع الحساب كمان بدل ما يفضل Orphan Account.
            await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);

            AppUser? account = null;

            try
            {
                var accountResult = await CreateAccountAsync(email, password, role, ct);
                if (accountResult.IsFailure)
                {
                    await RollbackAsync(transaction, account, profile, ct);
                    return Result.Failure(accountResult.ErrorMessage!, accountResult.PropertyName);
                }

                account = accountResult.Data!;
                profile.AppUserId = account.Id;

                if (kind == AccountKind.Member)
                    await _unitOfWork.Members.AddAsync((Member)profile, ct);
                else
                    await _unitOfWork.Trainers.AddAsync((Trainer)profile, ct);

                var rowsAffected = await _unitOfWork.CompleteAsync(ct);
                if (rowsAffected == 0)
                {
                    _logger.LogError("Failed to persist the {Kind} profile for {Email}.", kind, email);
                    await RollbackAsync(transaction, account, profile, ct);
                    return Result.Failure($"Failed to create the {kind.ToString().ToLowerInvariant()} profile.");
                }

                if (transaction is not null)
                    await transaction.CommitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                await RollbackAsync(transaction, account, profile, CancellationToken.None);
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to persist the {Kind} profile for {Email}.", kind, email);
                await RollbackAsync(transaction, account, profile, ct);
                return Result.Failure($"Failed to create the {kind.ToString().ToLowerInvariant()} profile.");
            }

            _logger.LogInformation("{Kind} profile created for {Email} with AppUser ID {AppUserId}.", kind, email, account.Id);
            return Result.Success();
        }

        /// <summary>
        /// بيلغي العملية بأمان:
        /// 1) بيفصل الـ profile من الـ Change Tracker، لأن الـ entity لو فضلت Added
        ///    أي SaveChanges جاي (حتى جوه UserManager.DeleteAsync) هيحاول يعملها Insert تاني.
        /// 2) لو فيه transaction حقيقية بنعمل Rollback لكل الخطوات اللي نجحت.
        /// 3) لو الـ provider مش بيدعم الـ transactions (زي InMemory في الاختبارات)
        ///    بنمسح الحساب يدويًا كـ compensation.
        /// </summary>
        private async Task RollbackAsync(
            IDbContextTransaction? transaction,
            AppUser? account,
            User profile,
            CancellationToken ct)
        {
            try
            {
                _unitOfWork.Detach(profile);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Could not detach the pending profile from the change tracker.");
            }

            if (transaction is not null)
            {
                try
                {
                    await transaction.RollbackAsync(ct);
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "Could not roll back the account creation transaction.");
                }

                return;
            }

            if (account is not null)
                await DeleteAccountQuietlyAsync(account, ct);
        }

        private async Task<Result<AppUser>> CreateAccountAsync(string email, string password, string role, CancellationToken ct)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                var roleResult = await _roleManager.CreateAsync(new AppRole
                {
                    Name = role,
                    Description = $"{role} role"
                });

                if (!roleResult.Succeeded)
                {
                    var errors = string.Join(" ", roleResult.Errors.Select(e => e.Description));
                    _logger.LogError("Failed to create role {Role}: {Errors}", role, errors);
                    return Result.Failure<AppUser>("Failed to prepare the account role.");
                }
            }

            var account = new AppUser
            {
                UserName = email,
                Email = email,
                IsActive = true
            };

            var createResult = await _userManager.CreateAsync(account, password);
            if (!createResult.Succeeded)
            {
                var passwordError = createResult.Errors.FirstOrDefault(e => e.Code.StartsWith("Password", StringComparison.Ordinal));
                var errors = string.Join(" ", createResult.Errors.Select(e => e.Description));
                _logger.LogWarning("Failed to create the login for {Email}: {Errors}", email, errors);

                return passwordError != null
                    ? Result.Failure<AppUser>(passwordError.Description, nameof(RegisterViewModel.Password))
                    : Result.Failure<AppUser>(errors);
            }

            var roleAssignResult = await _userManager.AddToRoleAsync(account, role);
            if (!roleAssignResult.Succeeded)
            {
                var errors = string.Join(" ", roleAssignResult.Errors.Select(e => e.Description));
                _logger.LogError("Failed to assign role {Role} to {Email}: {Errors}", role, email, errors);
                await DeleteAccountQuietlyAsync(account, ct);
                return Result.Failure<AppUser>("Failed to assign the account role.");
            }

            return Result.Success(account);
        }

        private async Task DeleteAccountQuietlyAsync(AppUser account, CancellationToken ct)
        {
            try
            {
                await _userManager.DeleteAsync(account);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Could not roll back AppUser {AppUserId}.", account.Id);
            }
        }
    }
}
