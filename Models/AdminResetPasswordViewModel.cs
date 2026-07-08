using System.ComponentModel.DataAnnotations;

namespace StudentProjectPapers.Models
{
    public class AdminResetPasswordViewModel
    {
        public string UserId { get; set; }
        public string UserEmail { get; set; }
        public string UserName { get; set; }

        [Required(ErrorMessage = "New password is required")]
        [StringLength(100, ErrorMessage = "Password must be at least {2} characters long.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "New Password")]
        public string NewPassword { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Confirm Password")]
        [Compare("NewPassword", ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; }

        [Display(Name = "Send Email Notification")]
        public bool SendEmailNotification { get; set; } = true;

        [Display(Name = "User Must Change Password at Next Login")]
        public bool MustChangePassword { get; set; } = true;
    }
}