using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    /// <summary>
    /// With a link from an email
    /// </summary>
    public class NewPasswordViewModel
    {
        [Required(ErrorMessage = "Enter a password.")]
        [DataType(DataType.Password)]
        [Display(Name = "New password")]
        public string? NewPassword { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Repeat the new password")]
        [Compare(nameof(NewPassword), ErrorMessage = "The new passwords are not the same.")]
        public string? ConfirmPassword { get; set; }
    }
}
