using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using StudentProjectPapers.Data;
using StudentProjectPapers.Models;
using StudentProjectPapers.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace StudentProjectPapers.Controllers {
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public AdminController(
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext context,
            IEmailService emailService,
            IWebHostEnvironment webHostEnvironment)
        {
            _userManager = userManager;
            _context = context;
            _emailService = emailService;
            _webHostEnvironment = webHostEnvironment;
        }

        public async Task<IActionResult> Dashboard()
        {
            var totalProjects = await _context.StudentProjects.CountAsync();
            var pendingUsers = await _userManager.Users.CountAsync(u => !u.IsApproved);
            var approvedUsers = await _userManager.Users.CountAsync(u => u.IsApproved);
            var totalUsers = await _userManager.Users.CountAsync();
            var recentProjects = await _context.StudentProjects
                .OrderByDescending(p => p.UploadedDate)
                .Take(5)
                .ToListAsync();

            ViewBag.TotalProjects = totalProjects;
            ViewBag.PendingUsers = pendingUsers;
            ViewBag.ApprovedUsers = approvedUsers;
            ViewBag.TotalUsers = totalUsers;
            ViewBag.RecentProjects = recentProjects;

            return View();
        }

        public async Task<IActionResult> PendingUsers()
        {
            var pendingUsers = await _userManager.Users
                .Where(u => !u.IsApproved)
                .ToListAsync();
            return View(pendingUsers);
        }

        // POST: Admin/ApproveUser
        [HttpPost]
        public async Task<IActionResult> ApproveUser(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user != null)
            {
                user.IsApproved = true;
                user.ApprovedDate = DateTime.Now;


                user.IsEmailVerified = true;//Testing ... change it to false after completing
                user.OtpCode = null;
                user.OtpExpiry = null;

                var result = await _userManager.UpdateAsync(user);

                if (result.Succeeded)
                {
                    // Generate simple verification token
                    var verifyToken = Guid.NewGuid().ToString("N");
                    user.EmailVerificationToken = verifyToken;
                    await _userManager.UpdateAsync(user);

                    var verifyLink = Url.Action("VerifyEmail", "Account",
                        new { token = verifyToken, email = user.Email }, Request.Scheme);

                    var emailBody = $@"
        <div style='font-family:Arial,sans-serif;max-width:500px;margin:0 auto;background:#F6F7FB;padding:30px;border-radius:14px;'>
            <div style='text-align:center;margin-bottom:25px;'>
                <img src='~/image/logo.jpg'
                     alt='Student Projects Papers'
                     width='80'
                     style='border-radius:10px;margin-bottom:10px;' />
                <h1 style='color:#3A2DC4;margin:0;font-size:24px;'>Student Projects Paper</h1>
                
            </div>
            <div style='background:#fff;border-radius:14px;padding:30px;box-shadow:0 2px 8px rgba(36,29,140,0.08);'>
                <h2 style='color:#1F2333;margin-top:0;font-size:18px;'>Hello {user.FullName},</h2>
                <p style='color:#6B7180;font-size:14px;line-height:1.6;'>
                    Your account has been approved by the administrator!
                </p>
                <p style='color:#6B7180;font-size:14px;line-height:1.6;'>
                    Click the button below to verify your identity and access your account:
                </p>
                <div style='text-align:center;margin:30px 0;'>
                    <a href='{verifyLink}'
                       style='background:#0d6efd;
                              color:#fff;padding:14px 32px;border-radius:10px;
                              text-decoration:none;font-weight:700;font-size:15px;
                              display:inline-block;'>
                         Verify It's You
                    </a>
                </div>
                <hr style='border:none;border-top:1px solid #E7E8F1;margin:25px 0;'/>
                <p style='color:#9CA3AF;font-size:12px;'>
                    🔒 If you didn't register on Texas Library, you can safely ignore this email.
                </p>
            </div>
            <p style='text-align:center;color:#9CA3AF;font-size:11px;margin-top:20px;'>
                © 2026 Student Project Papers — All Rights Reserved
            </p>
        </div>";

                    await _emailService.SendEmailAsync(user.Email, "Account Approved - Texas Library", emailBody);
                    TempData["Success"] = $"User {user.Email} approved and verification email sent!";
                }
                else
                {
                    TempData["Error"] = "Error approving user.";
                }
            }
            return RedirectToAction("PendingUsers");
        }

        [HttpGet]
        public IActionResult UploadProject()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> UploadProject(UploadProjectViewModel model)
        {
            if (ModelState.IsValid)
            {
                if (model.PdfFile != null && model.PdfFile.Length > 0)
                {
                    var uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads");
                    if (!Directory.Exists(uploadsFolder))
                        Directory.CreateDirectory(uploadsFolder);

                    var uniqueFileName = Guid.NewGuid().ToString() + "_" + model.PdfFile.FileName;
                    var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await model.PdfFile.CopyToAsync(stream);
                    }

                    var project = new StudentProject
                    {
                        LCID = model.LCID,
                        StudentName = model.StudentName,
                        SubmittedDate = model.SubmittedDate,
                        ProjectTitle = model.ProjectTitle,
                        Description = model.Description,
                        FilePath = "/uploads/" + uniqueFileName,
                        OriginalFileName = model.PdfFile.FileName,
                        UploadedDate = DateTime.Now,
                        SupervisorName = model.SupervisorName,
                        Department = model.Department,
                        Year = model.Year
                    };

                    _context.StudentProjects.Add(project);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Project uploaded successfully!";
                    return RedirectToAction("Dashboard");
                }

                ModelState.AddModelError("PdfFile", "Please select a PDF file.");
            }
            return View(model);
        }

        public async Task<IActionResult> ManageProjects()
        {
            var projects = await _context.StudentProjects
                .OrderByDescending(p => p.UploadedDate)
                .ToListAsync();
            return View(projects);
        }

        [HttpPost]
        public async Task<IActionResult> DeleteProject(int id)
        {
            var project = await _context.StudentProjects.FindAsync(id);
            if (project != null)
            {
                var filePath = Path.Combine(_webHostEnvironment.WebRootPath, project.FilePath.TrimStart('/'));
                if (System.IO.File.Exists(filePath))
                    System.IO.File.Delete(filePath);

                _context.StudentProjects.Remove(project);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Project deleted successfully!";
            }
            return RedirectToAction("ManageProjects");
        }

        [HttpGet]
        public async Task<IActionResult> VerifyDocuments()
        {
            var documents = await _context.StudentDocuments
                .Where(d => d.Status == DocumentStatus.Pending)
                .OrderByDescending(d => d.UploadedDate)
                .ToListAsync();
            return View(documents);
        }

        [HttpPost]
        public async Task<IActionResult> VerifyDocument(int id)
        {
            var document = await _context.StudentDocuments.FindAsync(id);
            if (document != null)
            {
                document.Status = DocumentStatus.Verified;
                document.VerifiedDate = DateTime.Now;
                await _context.SaveChangesAsync();
                TempData["Success"] = "Document verified successfully.";
            }
            return RedirectToAction("VerifyDocuments");
        }

        [HttpPost]
        public async Task<IActionResult> RejectDocument(int id, string reason)
        {
            var document = await _context.StudentDocuments.FindAsync(id);
            if (document != null)
            {
                document.Status = DocumentStatus.Rejected;
                document.RejectionReason = reason;
                await _context.SaveChangesAsync();
                TempData["Success"] = "Document rejected.";
            }
            return RedirectToAction("VerifyDocuments");
        }

        [HttpGet]
        public async Task<JsonResult> GetPendingDocumentsCount()
        {
            try
            {
                var pendingCount = await _context.StudentDocuments
                    .CountAsync(d => d.Status == DocumentStatus.Pending);
                return Json(new { count = pendingCount });
            }
            catch (Exception ex)
            {
                return Json(new { count = 0, error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetPendingUsersCount()
        {
            try
            {
                var pendingCount = await _userManager.Users.CountAsync(u => !u.IsApproved);
                return Json(new { count = pendingCount });
            }
            catch (Exception ex)
            {
                return Json(new { count = 0, error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> Users()
        {
            var users = await _userManager.Users.ToListAsync();
            var userViewModels = new List<UserManagementViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                var role = roles.FirstOrDefault() ?? "User";

                var mustChangePassword = !await _userManager.HasPasswordAsync(user) ||
                                         await _userManager.GetAuthenticationTokenAsync(user, "Default", "MustChangePassword") == "true";

                userViewModels.Add(new UserManagementViewModel
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    UserName = user.UserName,
                    Email = user.Email,
                    PhoneNumber = user.PhoneNumber,
                    RegisteredDate = user.RegisteredDate,
                    ApprovedDate = user.ApprovedDate,
                    IsApproved = user.IsApproved,
                    Role = role,
                    PasswordStatus = await GetPasswordStatus(user),
                    LastLoginDate = null,
                    MustChangePassword = mustChangePassword
                });
            }

            ViewBag.TotalUsers = userViewModels.Count;
            ViewBag.ApprovedUsers = userViewModels.Count(u => u.IsApproved);
            ViewBag.PendingUsers = userViewModels.Count(u => !u.IsApproved);

            return View(userViewModels);
        }

        [HttpGet]
        public async Task<IActionResult> UserDetails(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "User";

            var mustChangePassword = !await _userManager.HasPasswordAsync(user) ||
                                     await _userManager.GetAuthenticationTokenAsync(user, "Default", "MustChangePassword") == "true";

            var model = new UserDetailsViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                UserName = user.UserName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                RegisteredDate = user.RegisteredDate,
                ApprovedDate = user.ApprovedDate,
                IsApproved = user.IsApproved,
                Role = role,
                EmailConfirmed = user.EmailConfirmed,
                PhoneNumberConfirmed = user.PhoneNumberConfirmed,
                TwoFactorEnabled = user.TwoFactorEnabled,
                AccessFailedCount = user.AccessFailedCount,
                LockoutEnd = user.LockoutEnd,
                PasswordStatus = await GetPasswordStatus(user),
                MustChangePassword = mustChangePassword
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> ResetUserPassword(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var model = new AdminResetPasswordViewModel
            {
                UserId = user.Id,
                UserEmail = user.Email,
                UserName = user.FullName,
                SendEmailNotification = true,
                MustChangePassword = true
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetUserPassword(AdminResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user == null) return NotFound();

            try
            {
                if (await _userManager.HasPasswordAsync(user))
                {
                    var removeToken = await _userManager.GeneratePasswordResetTokenAsync(user);
                    await _userManager.ResetPasswordAsync(user, removeToken, model.NewPassword);
                }
                else
                {
                    await _userManager.AddPasswordAsync(user, model.NewPassword);
                }

                if (model.MustChangePassword)
                    await _userManager.SetAuthenticationTokenAsync(user, "Default", "MustChangePassword", "true");

                if (model.SendEmailNotification)
                {
                    var emailBody = $@"
                        <h2>Password Reset Notification</h2>
                        <p>Dear {user.FullName},</p>
                        <p>Your password has been reset by the administrator.</p>
                        <p><strong>Your new password is:</strong> {model.NewPassword}</p>
                        {(model.MustChangePassword ? "<p><strong>Important:</strong> You will be required to change your password at your next login.</p>" : "")}
                        <p>Please keep this password secure.</p>
                        <hr />
                        <p>Best regards,<br/>Texas Library Team</p>";

                    await _emailService.SendEmailAsync(user.Email, "Password Reset - Texas Library", emailBody);
                }

                TempData["Success"] = $"Password for {user.Email} has been reset successfully!";

                var logPath = Path.Combine(Directory.GetCurrentDirectory(), "password_logs.txt");
                await System.IO.File.AppendAllTextAsync(logPath,
                    $"{DateTime.Now}: Password for {user.Email} reset to: {model.NewPassword}{Environment.NewLine}");

                return RedirectToAction(nameof(Users));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Error resetting password: {ex.Message}");
                return View(model);
            }
        }

        [HttpPost]
        public async Task<IActionResult> ToggleUserApproval(string userId, bool isApproved)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return Json(new { success = false, message = "User not found" });

            user.IsApproved = isApproved;
            if (isApproved) user.ApprovedDate = DateTime.Now;

            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                if (isApproved)
                {
                    var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                    var resetLink = Url.Action("ResetPassword", "Account",
                        new { token, email = user.Email }, Request.Scheme);

                    var emailBody = $@"
                        <h2>Account Approved!</h2>
                        <p>Dear {user.FullName},</p>
                        <p>Your account has been approved by the administrator.</p>
                        <p>Click <a href='{resetLink}'>here</a> to set your password and access the system.</p>";

                    await _emailService.SendEmailAsync(user.Email, "Account Approved - Texas Library", emailBody);
                }

                return Json(new { success = true, message = $"User {(isApproved ? "approved" : "suspended")} successfully" });
            }

            return Json(new { success = false, message = "Error updating user status" });
        }

        [HttpPost]
        public async Task<IActionResult> ForceChangePassword(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return Json(new { success = false, message = "User not found" });

            await _userManager.SetAuthenticationTokenAsync(user, "Default", "MustChangePassword", "true");
            return Json(new { success = true, message = "User will be forced to change password at next login" });
        }

        private async Task<string> GetPasswordStatus(ApplicationUser user)
        {
            if (!await _userManager.HasPasswordAsync(user))
                return "No Password Set";

            var mustChange = await _userManager.GetAuthenticationTokenAsync(user, "Default", "MustChangePassword");
            if (mustChange == "true")
                return "Must Change at Next Login";

            return "Active";
        }
    }
}