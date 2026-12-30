using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class ResetPasswordViewModel
    {
        [Required]
        [Display(Name = "Code")]
        public string Code { get; set; } = null!;

        [Required]
        [Display(Name = "Email")]
        public string Email { get; set; } = null!;

        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "New password")]
        public string NewPassword { get; set; } = null!;

        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Repeat the new password")]
        [Compare(nameof(NewPassword), ErrorMessage = "The new passwords are not the same.")]
        public string ConfirmPassword { get; set; } = null!;
    }
}
