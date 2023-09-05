namespace ForeverNote.Core.Infrastructure.Validators
{
    public interface IValidatorConsumer<T> where T : class
    {
        void AddRules(BaseForeverNoteValidator<T> validator);
    }
}
