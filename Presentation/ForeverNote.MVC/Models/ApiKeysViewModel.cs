using ForeverNote.Core.Domain.Users;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class ApiKeysViewModel
    {
        [Display(Name = "Name")]
        [Required(ErrorMessage = "Enter a name, so you know later which program has the key.")]
        [StringLength(100, ErrorMessage = "Use at most {1} characters.")]
        public string? Name { get; set; }

        public bool HasFullAccess { get; set; }

        public bool CanSeeAlerts { get; set; }

        [BindNever]
        public IList<ApiKey> Keys { get; set; } = [];

        /// <summary>The key that was just made, or null</summary>
        [BindNever]
        public string? NewKey { get; set; }
    }
}
