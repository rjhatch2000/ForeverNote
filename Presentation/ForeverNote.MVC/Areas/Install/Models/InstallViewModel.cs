using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Areas.Install.Models
{
    /// <summary>
    /// The first values are those of docker-compose.yml
    /// </summary>
    public class InstallViewModel
    {
        [Required(ErrorMessage = "Enter the name of the server.")]
        [Display(Name = "Server")]
        public string? Host { get; set; } = "127.0.0.1";

        [Required(ErrorMessage = "Enter the port.")]
        [Range(1, 65535, ErrorMessage = "Enter a number between 1 and 65535.")]
        [Display(Name = "Port")]
        public int? Port { get; set; } = 5434;

        [Required(ErrorMessage = "Enter the name of the database.")]
        [Display(Name = "Database")]
        public string? Database { get; set; } = "forevernote";

        [Required(ErrorMessage = "Enter the username of the database.")]
        [Display(Name = "Username of the database")]
        public string? DatabaseUser { get; set; } = "forevernote";

        [Display(Name = "Password of the database")]
        public string? DatabasePassword { get; set; }

        // Not required here: a database that already has an account doesn't need these
        [Display(Name = "Email")]
        public string? Email { get; set; }

        [Display(Name = "Password")]
        public string? Password { get; set; }

        [Display(Name = "Repeat the password")]
        public string? ConfirmPassword { get; set; }
    }
}
