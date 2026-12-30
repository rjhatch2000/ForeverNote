namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// What a role can limit
    /// </summary>
    public enum Limit
    {
        Notebooks,
        Notes,
        Projects,
        Tasks,
        /// <summary>The texts and the files together</summary>
        Megabytes,
    }
}
