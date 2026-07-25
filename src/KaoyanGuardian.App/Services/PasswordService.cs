using System.Security.Cryptography;

namespace KaoyanGuardian.App.Services;

public sealed class PasswordService
{
    private readonly GuardianStore _store;

    public PasswordService(GuardianStore store)
    {
        _store = store;
    }

    public void SetPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 120_000, HashAlgorithmName.SHA256, 32);
        _store.SetSetting("unlock.salt", Convert.ToBase64String(salt));
        _store.SetSetting("unlock.hash", Convert.ToBase64String(hash));
    }

    public bool Verify(string password)
    {
        var saltValue = _store.GetSetting("unlock.salt");
        var hashValue = _store.GetSetting("unlock.hash");
        if (string.IsNullOrWhiteSpace(saltValue) || string.IsNullOrWhiteSpace(hashValue))
        {
            return true;
        }

        var salt = Convert.FromBase64String(saltValue);
        var expected = Convert.FromBase64String(hashValue);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 120_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}

