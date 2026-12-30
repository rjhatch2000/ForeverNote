namespace ForeverNote.MVC.Models
{
    public class SidebarNavigationViewModel
    {
        public string CompanyName { get; set; } = null!;
        //TODO: Get from Settings
        public string CompanyLogo { get; set; } = "/img/ForeverNote_Logo.png";
    }
}
