namespace ForeverNote.API.Infrastructure.ApiKeys
{
    /// <summary>
    /// Marks what a key without full access can do: add notes and tasks. Everything else is refused, see <see cref="ApiKeyFilter"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class AllowAddNotesKeyAttribute : Attribute
    {
    }
}
