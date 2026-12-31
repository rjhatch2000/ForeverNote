using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class DeleteAccountViewModel
    {
        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Your password")]
        public string Password { get; set; } = null!;
    }
}
