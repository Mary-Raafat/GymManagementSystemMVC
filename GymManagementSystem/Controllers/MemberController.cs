using GymManagementSystem.BLL.Images;
using GymManagementSystem.BLL.Services;
using GymManagementSystem.BLL.ViewModels;
using GymManagementSystem.BLL.ViewModels.Members;
using GymManagementSystem.DAL.Identity;
using GymManagementSystem.DAL.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementSystem.PL.Controllers
{
    [Authorize(Roles = AppRoles.Admin)]
    public class MemberController(IMemberService memberService) : Controller
    { 

        public async Task<IActionResult> Index()
        {
            var allMembers = await memberService.GetAllAsync();
            return View(allMembers);
        }

        [HttpGet]// عشان يعرض الفورم
        public async Task<IActionResult> Create() 
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            CreateMemberViewModel viewModel,
            IFormFile? photo,
            CancellationToken cancellationToken)
        {

            if (!ModelState.IsValid)
            {
                return View(viewModel);
            }

            // الـ BLL مش عارف ASP.NET، فالتحويل من IFormFile لـ ImageUpload بيحصل هنا
            await using var photoStream = photo?.OpenReadStream();

            var upload = photo is not null && photoStream is not null
                ? new ImageUpload
                {
                    Content = photoStream,
                    FileName = photo.FileName,
                    Length = photo.Length
                }
                : null;

            var result = await memberService.CreateAsync(viewModel, viewModel.Password, upload, cancellationToken);
            if (result.IsFailure)
            {
                ModelState.AddModelError(result.PropertyName ?? string.Empty, result.ErrorMessage ?? "An unexpected error occurred.");
                TempData["Error"] = "Cannot Create a member";

                return View(viewModel);
            }

            TempData["SuccessMessage"] = "Member created successfully!";
            return RedirectToAction(nameof(Index));
        }


        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var member = await memberService.GetDetailsAsync(id);
            if (member == null) return NotFound();

            return View(member);
        }


        [HttpGet]
        public async Task<IActionResult> HealthRecordDetails(int id)
        {
            var healthRecord = await memberService.GetHealthRecordDetailsAsync(id);
            if (healthRecord == null) return NotFound();
            return View(healthRecord);
        }



        [HttpGet]
        public async Task<IActionResult>Edit(int id)
        {
            var member =await memberService.GetForEditAsync(id);
            if(member == null) return NotFound();
            return View(member);    

        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            EditMemberViewModel viewModel,
            IFormFile? photo,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(viewModel);
            }

            // نفس تحويل IFormFile → ImageUpload اللي في Create
            await using var photoStream = photo?.OpenReadStream();

            var upload = photo is not null && photoStream is not null
                ? new ImageUpload
                {
                    Content = photoStream,
                    FileName = photo.FileName,
                    Length = photo.Length
                }
                : null;

            var result = await memberService.UpdateAsync(viewModel, upload, cancellationToken);
            if (result.IsFailure)
            {
                if (!string.IsNullOrEmpty(result.PropertyName))
                {
                    ModelState.AddModelError(result.PropertyName, result.ErrorMessage ?? "An unexpected error occurred.");
                }
                else
                {
                    TempData["Error"] = result.ErrorMessage ?? "Cannot Update a member";
                }
                return View(viewModel);
            }
            TempData["SuccessMessage"] = "Member updated successfully!";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task <IActionResult> Delete(int id, CancellationToken cancellationToken )
        {
            var member = await memberService.GetDetailsAsync(id, cancellationToken);

            if (member == null) return NotFound();
            ViewBag.id = member.Id;
            return View(member);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>DeleteConfirmed(int id, CancellationToken ct)
        {
            var result= await memberService.DeleteAsync(id, ct);
            if (!result.IsSuccess)
            {
                TempData["Error"] =  "Cannot delete the member.";
                ViewBag.id =id;
                return View();
            }
            TempData["SuccessMessage"] = "Member deleted successfully!";
            return RedirectToAction(nameof(Index));
        }
      


    }
}
