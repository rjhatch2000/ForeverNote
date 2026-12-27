using ForeverNote.Core.Configuration;

namespace ForeverNote.Core.Domain.Common
{
    public class BackupSettings : ISettings
    {
        /// <summary>
        /// Gets or sets the folder that gets a copy of every backup, or null
        /// </summary>
        public string SecondFolder { get; set; }
    }
}
