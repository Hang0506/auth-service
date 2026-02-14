namespace AuthService.Core.Exceptions;

public class AccountSuspendedException : Exception
{
    public AccountSuspendedException() : base("Account is suspended")
    {
    }

    public AccountSuspendedException(string message) : base(message)
    {
    }
}
