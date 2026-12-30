using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class RegisterViewModel
    {
        [Display(Name = "Email")]
        public string? Email { get; set; }

        [Display(Name = "Password")]
        [DataType(DataType.Password)]
        public string? Password { get; set; }

        [Display(Name = "Repeat the password")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The passwords are not the same.")]
        public string? ConfirmPassword { get; set; }
    }
}
