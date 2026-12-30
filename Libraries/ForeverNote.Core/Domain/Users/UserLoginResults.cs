namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// Represents the user login result enumeration
    /// </summary>
    public enum UserLoginResults
    {
        /// <summary>
        /// Login successful
        /// </summary>
        Successful = 1,
        /// <summary>
        /// User dies not exist (email or username)
        /// </summary>
        UserNotExist = 2,
        /// <summary>
        /// Wrong password
        /// </summary>
        WrongPassword = 3,
        /// <summary>
        /// Account have not been activated
        /// </summary>
        NotActive = 4,
        /// <summary>
        /// User has been deleted 
        /// </summary>
        Deleted = 5,
        /// <summary>
        /// User not registered 
        /// </summary>
        NotRegistered = 6,
        /// <summary>
        /// Locked out
        /// </summary>
        LockedOut = 7,
        /// <summary>
        /// Requires 2fa
        /// </summary>
        RequiresTwoFactor = 8,
        /// <summary>
        /// The password is right, but the administrator didn't approve the account yet
        /// </summary>
        WaitingForApproval = 9
    }
}
