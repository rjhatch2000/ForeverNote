namespace ForeverNote.MVC.Models
{
    public class LoginViewModel
    {
        public bool LoginSuccess { get; set; }
        public string? ErrorMessage { get; set; }

        public string? Email { get; set; }

        public string? Password { get; set; }
        public bool RememberMe { get; set; } = true;
    }
}
