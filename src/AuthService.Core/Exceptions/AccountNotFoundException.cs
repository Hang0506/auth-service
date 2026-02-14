namespace AuthService.Core.Exceptions;

public class AccountNotFoundException : Exception
{
    public AccountNotFoundException(string email) : base($"Account with email '{email}' not found")
    {
        Email = email;
    }

    public string Email { get; }
}
