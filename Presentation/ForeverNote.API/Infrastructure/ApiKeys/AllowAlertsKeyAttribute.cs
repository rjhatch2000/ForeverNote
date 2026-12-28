namespace ForeverNote.API.Infrastructure.ApiKeys
{
    /// <summary>
    /// Marks what a key without full access can only do when it can see the alerts, see <see cref="ApiKeyFilter"/>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AllowAlertsKeyAttribute : Attribute
    {
    }
}
