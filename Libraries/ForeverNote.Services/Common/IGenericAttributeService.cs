using ForeverNote.Core;
using System.Threading.Tasks;

namespace ForeverNote.Services.Common
{
    /// <summary>
    /// Generic Attributes service interface
    /// </summary>
    public interface IGenericAttributeService
    {
        Task SaveAttribute<TPropType>(BaseEntity entity, string key, TPropType value);
        Task<TPropType> GetAttributesForEntity<TPropType>(BaseEntity entity, string key);
    }
}