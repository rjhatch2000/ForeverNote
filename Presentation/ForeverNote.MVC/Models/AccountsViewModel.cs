using ForeverNote.Core.Domain.Users;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class AccountsViewModel
    {
        [Display(Name = "Email")]
        [Required(ErrorMessage = "Enter an email address.")]
        [EmailAddress(ErrorMessage = "Enter an email address.")]
        [StringLength(200, ErrorMessage = "Use at most {1} characters.")]
        public string? Email { get; set; }

        [Display(Name = "Password")]
        [Required(ErrorMessage = "Enter a password.")]
        [DataType(DataType.Password)]
        public string? Password { get; set; }

        [Display(Name = "Repeat the password")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The passwords are not the same.")]
        public string? ConfirmPassword { get; set; }

        [BindNever]
        public IList<User> Users { get; set; } = [];

        /// <summary>Who registered, and has to be approved</summary>
        [BindNever]
        public IList<User> Waiting { get; set; } = [];

        [BindNever]
        public RegistrationSettings Registration { get; set; } = new();
    }
}
