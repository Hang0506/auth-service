namespace AuthService.Core.Exceptions;

public class AccountLockedException : Exception
{
    public AccountLockedException(DateTime lockedUntil) : base($"Account is locked until {lockedUntil:O}")
    {
        LockedUntil = lockedUntil;
    }

    public DateTime LockedUntil { get; }
}
