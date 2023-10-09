using ForeverNote.Core.Domain.Common;
using MongoDB.Bson.Serialization.Attributes;
using System.Collections.Generic;

namespace ForeverNote.Core
{
    /// <summary>
    /// Base class for entities
    /// </summary>
    [BsonIgnoreExtraElements]
    public abstract partial class BaseEntity : ParentEntity
    {
        protected BaseEntity()
        {
            GenericAttributes = new List<GenericAttribute>();
        }

        public IList<GenericAttribute> GenericAttributes { get; set; }
    }
}
