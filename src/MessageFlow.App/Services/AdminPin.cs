using System.IO;
using System.Security.Cryptography;
using System.Text;
using MessageFlow.Data;

namespace MessageFlow.App.Services;

/// <summary>
/// 1.0.13 phase 5: the administration (library import, sources, backups, repairs) is behind a PIN.
/// Josué sets it the first time Administration is opened and can change it; the brothers he trusts
/// get it from him. Only a salted PBKDF2 hash is kept (admin-pin.txt), never the PIN itself.
/// </summary>
public static class AdminPin
{
    public const int MinimumLength = 4;
    public const int MaximumLength = 8;
    private const int Iterations = 120_000;

    /// <summary>Settings file; tests point it elsewhere.</summary>
    public static string SettingsPath { get; set; } =
        Path.Combine(MessageFlowDatabase.UserSettingsDirectory, "admin-pin.txt");

    /// <summary>True once a PIN was chosen.</summary>
    public static bool IsSet => Read() is not null;

    /// <summary>4 to 8 digits.</summary>
    public static bool IsValidFormat(string? pin) =>
        pin is { Length: >= MinimumLength and <= MaximumLength } && pin.All(char.IsAsciiDigit);

    /// <summary>Chooses or changes the PIN. Returns false when it is not 4 to 8 digits or cannot be saved.</summary>
    public static bool Set(string pin)
    {
        if (!IsValidFormat(pin))
        {
            return false;
        }

        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Hash(pin, salt, Iterations);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, $"v1:{Iterations}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>True when <paramref name="pin"/> is the PIN chosen.</summary>
    public static bool Verify(string? pin)
    {
        var stored = Read();
        if (stored is null || pin is null)
        {
            return false;
        }

        var (iterations, salt, expected) = stored.Value;
        return CryptographicOperations.FixedTimeEquals(Hash(pin, salt, iterations), expected);
    }

    private static (int Iterations, byte[] Salt, byte[] Hash)? Read()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return null;
            }

            var parts = File.ReadAllText(SettingsPath).Trim().Split(':');
            if (parts.Length != 4 || parts[0] != "v1" || !int.TryParse(parts[1], out var iterations) || iterations < 1000)
            {
                return null;
            }

            return (iterations, Convert.FromBase64String(parts[2]), Convert.FromBase64String(parts[3]));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            return null;
        }
    }

    private static byte[] Hash(string pin, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pin), salt, iterations, HashAlgorithmName.SHA256, 32);
}
