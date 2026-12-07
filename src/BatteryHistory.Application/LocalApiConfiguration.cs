using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BatteryHistory.Contracts;

namespace BatteryHistory.Application;

public sealed record LocalApiConfiguration(bool Enabled = false, int Port = 48761,
    bool AllowApplications = false, string? TokenHash = null)
{
    public bool IsValid() => Port is >= 1024 and <= 65535 && (TokenHash is null ||
        TokenHash.Length == 64 && TokenHash.All(char.IsAsciiHexDigit)) && (!Enabled || TokenHash is not null);

    public static (string Token, string Hash) NewCredential()
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return (token, Hash(token));
    }

    public bool Authorizes(string? token)
    {
        if (TokenHash is not { Length: 64 } hash || token is not { Length: 43 } ||
            token.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')) || !hash.All(char.IsAsciiHexDigit))
            return false;
        return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash), SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static LocalApiConfiguration Read(string path)
    {
        if (!File.Exists(path))
            return new();
        var input = new FileInfo(path);
        if (input.Length > 16384)
            throw new InvalidDataException("Local API configuration exceeds its size limit.");
        using var stream = File.OpenRead(path);
        var config = JsonSerializer.Deserialize<LocalApiConfiguration>(stream, CollectorProtocol.Json);
        return config is not null && config.IsValid() ? config : throw new InvalidDataException("Invalid local API configuration.");
    }

    public void Save(string path)
    {
        if (!IsValid())
            throw new ArgumentException("Local API configuration is outside its supported limits.", nameof(path));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(pending, JsonSerializer.Serialize(this, CollectorProtocol.Json));
            File.Move(pending, path, overwrite: true);
        }
        finally { File.Delete(pending); }
    }
}
