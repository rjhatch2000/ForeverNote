using ForeverNote.Core.Domain.Common;
using ForeverNote.MVC.Models;
using Microsoft.AspNetCore.Mvc;
using System.Reflection;

namespace ForeverNote.MVC.Components
{
    public class FooterViewComponent : ViewComponent
    {
        private static readonly string _version = GetVersion();

        private readonly NoteAppSettings _noteAppSettings;

        public FooterViewComponent(NoteAppSettings noteAppSettings)
        {
            _noteAppSettings = noteAppSettings;
        }

        public IViewComponentResult Invoke()
        {
            return View(new FooterViewModel(_noteAppSettings.AppName, _version));
        }

        /// <summary>
        /// The version in the project file, and the start of the git commit that it was built from, such as "1.0.0 (15ec71a)"
        /// </summary>
        private static string GetVersion()
        {
            var parts = typeof(FooterViewComponent).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+');
            return parts.Length > 1 && parts[1].Length >= 7 ? $"{parts[0]} ({parts[1][..7]})" : parts[0];
        }
    }
}
