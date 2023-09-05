using FluentValidation;
using System.Collections.Generic;

namespace ForeverNote.Core.Infrastructure.Validators
{
    public abstract class BaseForeverNoteValidator<T> : AbstractValidator<T> where T : class
    {
        protected BaseForeverNoteValidator(IEnumerable<IValidatorConsumer<T>> validators)
        {
            PostInitialize(validators);
        }

        private void PostInitialize(IEnumerable<IValidatorConsumer<T>> validators)
        {
            foreach (var item in validators)
            {
                item.AddRules(this);
            }
        }
    }
}
