using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class SettingsViewModel
    {
        public const int MAX_IMAGE_MEGABYTES = 100;

        /// <summary>The heights of the images below a note that can be chosen, with their names</summary>
        public static readonly IReadOnlyDictionary<int, string> ImageHeights = new Dictionary<int, string>
        {
            [90] = "Small",
            [140] = "Medium",
            [240] = "Large",
        };

        [Required(ErrorMessage = "The app needs a name.")]
        [StringLength(40, ErrorMessage = "Use at most {1} characters.")]
        [Display(Name = "Name of the app")]
        public string AppName { get; set; } = null!;

        [Display(Name = "A notebook also shows the notes in the notebooks inside it")]
        public bool ShowNotesOfNotebooksInside { get; set; }

        [Required(ErrorMessage = "Enter a number from 1 to 100.")]
        [Range(1, MAX_IMAGE_MEGABYTES, ErrorMessage = "Enter a number from {1} to {2}.")]
        [Display(Name = "Largest image, in MB")]
        public int? MaxImageMegabytes { get; set; }

        [Display(Name = "Size of the images below a note")]
        public int ImageHeight { get; set; }
    }
}
