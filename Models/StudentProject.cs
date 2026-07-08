using System.ComponentModel.DataAnnotations;

namespace StudentProjectPapers.Models
{
    public class StudentProject
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [Display(Name = "LCID")]
        public string LCID { get; set; }

        [Required]
        [Display(Name = "Student Name")]
        public string StudentName { get; set; }

        [Required]
        [Display(Name = "Submitted Date")]
        [DataType(DataType.Date)]
        public DateTime SubmittedDate { get; set; }

        [Required]
        [Display(Name = "Project Title")]
        public string ProjectTitle { get; set; }

        [Display(Name = "Project Description")]
        public string Description { get; set; }

        [Required]
        public string FilePath { get; set; }

        [Required]
        public string OriginalFileName { get; set; }

        public DateTime UploadedDate { get; set; }

        [Display(Name = "Supervisor Name")]
        public string SupervisorName { get; set; }

        [Display(Name = "Department")]
        public string Department { get; set; }

        [Display(Name = "Year")]
        public int Year { get; set; }

        public string? UserId { get; set; }
    }
}
