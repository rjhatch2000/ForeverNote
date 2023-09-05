using System.Collections.Generic;

namespace ForeverNote.Core.Domain.Localization
{
    /// <summary>
    /// Represents a translation entity
    /// </summary>
    public interface ITranslationEntity
    {
        IList<TranslationEntity> Locales { get; set; }
    }
}
