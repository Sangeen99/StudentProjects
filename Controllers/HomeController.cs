using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentProjectPapers.Data;
using StudentProjectPapers.Models;
using StudentProjectPapers.Services;
using System.Diagnostics;

namespace StudentProjectPapers.Controllers {
    public class HomeController : Controller {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context,
            IEmailService emailService, UserManager<ApplicationUser> userManager,
            IWebHostEnvironment webHostEnvironment)
        {
            _logger = logger;
            _context = context;
            _emailService = emailService;
            _userManager = userManager;
            _webHostEnvironment = webHostEnvironment;
        }

        public async Task<IActionResult> Index()
        {

            if (User.Identity.IsAuthenticated && User.IsInRole("Admin"))
            {
                return RedirectToAction("Dashboard", "Admin");
            }

            var recentProjects = await _context.StudentProjects
                .OrderByDescending(p => p.UploadedDate)
                .Take(10)
                .ToListAsync();
            return View(recentProjects);
        }

        [Authorize]
        public async Task<IActionResult> BrowseProjects(string searchString, string department, int? year)
        {
            var projects = _context.StudentProjects.AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                projects = projects.Where(p => p.ProjectTitle.Contains(searchString) ||
                                              p.StudentName.Contains(searchString) ||
                                              p.LCID.Contains(searchString));
            }

            if (!string.IsNullOrEmpty(department))
            {
                projects = projects.Where(p => p.Department == department);
            }

            if (year.HasValue)
            {
                projects = projects.Where(p => p.Year == year.Value);
            }

            ViewBag.Departments = await _context.StudentProjects
                .Select(p => p.Department).Distinct().ToListAsync();
            ViewBag.Years = await _context.StudentProjects
                .Select(p => p.Year).Distinct().OrderByDescending(y => y).ToListAsync();

            return View(await projects.ToListAsync());
        }

        [Authorize]
        public async Task<IActionResult> DownloadProject(int id)
        {
            var project = await _context.StudentProjects.FindAsync(id);
            if (project == null)
                return NotFound();

            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", project.FilePath.TrimStart('/'));
            var memory = new MemoryStream();

            using (var stream = new FileStream(filePath, FileMode.Open))
            {
                await stream.CopyToAsync(memory);
            }
            memory.Position = 0;

            return File(memory, "application/pdf", project.OriginalFileName);
        }

        [Authorize]
        public IActionResult InternReport()
        {
            return View();
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> UploadDocument(
            DocumentType documentType, string studentName, string lcid, string title,
            string companyName, int year, string supervisorName,
            string description, string extraInfo, IFormFile documentFile)
        {
            string redirectAction = "InternReport";

            if (documentFile == null || documentFile.Length == 0)
            {
                TempData["Error"] = "Please select a file to upload.";
                return RedirectToAction(redirectAction);
            }

            var allowedExtensions = new[] { ".pdf", ".jpg", ".jpeg", ".png" };
            var ext = Path.GetExtension(documentFile.FileName).ToLower();
            if (!allowedExtensions.Contains(ext))
            {
                TempData["Error"] = "Only PDF or image files (jpg, jpeg, png) are allowed.";
                return RedirectToAction(redirectAction);
            }

            if (documentFile.Length > 10 * 1024 * 1024)
            {
                TempData["Error"] = "File size must not exceed 10MB.";
                return RedirectToAction(redirectAction);
            }

            try
            {
                var uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "documents");
                if (!Directory.Exists(uploadsFolder))
                    Directory.CreateDirectory(uploadsFolder);

                var uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(documentFile.FileName)}";
                var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await documentFile.CopyToAsync(stream);
                }

                var currentUser = await _userManager.GetUserAsync(User);
                var document = new StudentDocument
                {
                    UserId = currentUser?.Id,
                    StudentName = studentName,
                    LCID = lcid,
                    Title = title,
                    DocumentType = documentType,
                    CompanyName = companyName,
                    SupervisorName = supervisorName,
                    ExtraInfo = extraInfo,
                    Description = description,
                    Year = year,
                    FilePath = "/uploads/documents/" + uniqueFileName,
                    OriginalFileName = documentFile.FileName,
                    UploadedDate = DateTime.Now,
                    Status = DocumentStatus.Pending
                };

                _context.StudentDocuments.Add(document);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Your document has been submitted successfully! It will be reviewed by admin.";
            }
            /* catch (Exception ex)
             {
                 _logger.LogError(ex, "Error uploading document");
                 var innerMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                 TempData["Error"] = "ERROR: " + innerMsg;
             }*/

            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading document");
                TempData["Error"] = "An error occurred while uploading. Please try again.";
            }

            return RedirectToAction(redirectAction);
        }

        [Authorize]
        public async Task<IActionResult> ViewDocument(int id)
        {
            var document = await _context.StudentDocuments.FindAsync(id);
            if (document == null)
                return NotFound();

            var filePath = Path.Combine(_webHostEnvironment.WebRootPath, document.FilePath.TrimStart('/'));
            if (!System.IO.File.Exists(filePath))
                return NotFound();

            var ext = Path.GetExtension(filePath).ToLower();
            var contentType = ext switch
            {
                ".pdf" => "application/pdf",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/octet-stream"
            };

            return PhysicalFile(filePath, contentType);
        }

        [Authorize]
        public async Task<IActionResult> DownloadDocument(int id)
        {
            var document = await _context.StudentDocuments.FindAsync(id);
            if (document == null)
                return NotFound();

            var filePath = Path.Combine(_webHostEnvironment.WebRootPath, document.FilePath.TrimStart('/'));
            var memory = new MemoryStream();

            using (var stream = new FileStream(filePath, FileMode.Open))
            {
                await stream.CopyToAsync(memory);
            }
            memory.Position = 0;

            return File(memory, "application/octet-stream", document.OriginalFileName);
        }

        [Authorize]
        public async Task<IActionResult> SearchProjects(string query)
        {
            if (string.IsNullOrEmpty(query) || query.Length < 2)
                return Json(new List<object>());

            var results = await _context.StudentProjects
                .Where(p => p.ProjectTitle.Contains(query) ||
                            p.StudentName.Contains(query) ||
                            p.LCID.Contains(query) ||
                            p.Department.Contains(query))
                .OrderByDescending(p => p.UploadedDate)
                .Take(6)
                .Select(p => new {
                    p.Id,
                    p.ProjectTitle,
                    p.StudentName,
                    p.Department,
                    p.Year
                })
                .ToListAsync();

            return Json(results);
        }

        [Authorize]
        public async Task<IActionResult> MyProfile()
        {
            var user = await _userManager.GetUserAsync(User);
            return View(user);
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> UploadProfilePicture(IFormFile profileImage)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            if (profileImage == null || profileImage.Length == 0)
            {
                TempData["Error"] = "Please select an image.";
                return RedirectToAction("MyProfile");
            }

            var allowed = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            var ext = Path.GetExtension(profileImage.FileName).ToLower();
            if (!allowed.Contains(ext))
            {
                TempData["Error"] = "Only image files are allowed (jpg, png, gif, webp).";
                return RedirectToAction("MyProfile");
            }

            if (profileImage.Length > 2 * 1024 * 1024)
            {
                TempData["Error"] = "Image must be under 2MB.";
                return RedirectToAction("MyProfile");
            }

            var folder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "profile-pictures");
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            if (!string.IsNullOrEmpty(user.ProfilePicture))
            {
                var oldPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot",
                    user.ProfilePicture.TrimStart('/'));
                if (System.IO.File.Exists(oldPath))
                    System.IO.File.Delete(oldPath);
            }

            var fileName = $"{user.Id}{ext}";
            var filePath = Path.Combine(folder, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await profileImage.CopyToAsync(stream);
            }

            user.ProfilePicture = "/profile-pictures/" + fileName;
            await _userManager.UpdateAsync(user);

            TempData["Success"] = "Profile picture updated successfully!";
            return RedirectToAction("MyProfile");
        }

        [Authorize]
        public async Task<IActionResult> MyActivity()
        {
            var user = await _userManager.GetUserAsync(User);
            var myDocuments = await _context.StudentDocuments
                .Where(d => d.UserId == user.Id)
                .OrderByDescending(d => d.UploadedDate)
                .ToListAsync();
            return View(myDocuments);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
