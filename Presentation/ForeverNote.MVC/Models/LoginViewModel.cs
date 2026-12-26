namespace ForeverNote.MVC.Models
{
    public class LoginViewModel
    {
        public bool LoginSuccess { get; set; }
        public string ErrorMessage { get; set; }
        
        //TODO: Don't set to production
        public string Email { get; set; } = "admin@forevernote.com";

        //TODO: Don't set to production
        public string Password { get; set; } = "foreverNote1";
        public bool RememberMe { get; set; } = true;
    }
}
