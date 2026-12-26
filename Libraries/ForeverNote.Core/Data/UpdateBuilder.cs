using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace ForeverNote.Core.Data
{
    public class UpdateBuilder<T>
    {
        private readonly List<ExpressionFieldDefinition<T, object>> _expressionFieldDefinitions = new();

        protected UpdateBuilder() { }

        public static UpdateBuilder<T> Create()
        {
            return new();
        }

        public UpdateBuilder<T> Set<TProperty>(Expression<Func<T, TProperty>> selector, TProperty value)
        {
            _expressionFieldDefinitions.Add(new ExpressionFieldDefinition<T, object>(selector, value));

            return this;
        }

        public IEnumerable<ExpressionFieldDefinition<T, object>> ExpressionFields
        {
            get { return _expressionFieldDefinitions; }
        }
    }
}
