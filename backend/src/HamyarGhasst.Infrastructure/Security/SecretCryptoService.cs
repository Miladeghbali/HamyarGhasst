using System.Security.Cryptography;
using System.Text;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Options;
using Microsoft.Extensions.Options;

namespace HamyarGhasst.Infrastructure.Security;

public sealed class SecretCryptoService : ISecretCryptoService
{
    private readonly byte[] _otpPepperBytes;

    public SecretCryptoService(IOptions<OtpOptions> otpOptions)
    {
        var pepper = otpOptions.Value.Pepper;
        if (string.IsNullOrWhiteSpace(pepper))
        {
            // Fallback ephemeral process key if not set in dev; production validates Pepper at startup.
            pepper = "HamyarGhasst_Ephemeral_Dev_Pepper";
        }
        _otpPepperBytes = Encoding.UTF8.GetBytes(pepper);
    }

    public string GenerateNumericOtp(int length)
    {
        var effectiveLength = Math.Clamp(length, 4, 10);
        Span<char> chars = stackalloc char[effectiveLength];
        for (var i = 0; i < effectiveLength; i++)
        {
            chars[i] = (char)('0' + RandomNumberGenerator.GetInt32(0, 10));
        }
        return new string(chars);
    }

    public string HashOtp(string otpCode, Guid challengeId)
    {
        var payload = Encoding.UTF8.GetBytes($"{challengeId:N}:{otpCode.Trim()}");
        var hash = HMACSHA256.HashData(_otpPepperBytes, payload);
        return Convert.ToHexString(hash);
    }

    public bool VerifyOtp(string otpCode, Guid challengeId, string expectedHash)
    {
        if (string.IsNullOrWhiteSpace(otpCode) || string.IsNullOrWhiteSpace(expectedHash))
            return false;

        try
        {
            var actualBytes = Convert.FromHexString(HashOtp(otpCode, challengeId));
            var expectedBytes = Convert.FromHexString(expectedHash);
            return actualBytes.Length == expectedBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public (string ClientId, string RawApiKey, string KeyPrefix, string KeyHash) GenerateApiKeyPair()
    {
        var clientIdBytes = RandomNumberGenerator.GetBytes(12);
        var clientId = "hg_cli_" + Base64UrlEncode(clientIdBytes);

        var secretBytes = RandomNumberGenerator.GetBytes(32);
        var rawApiKey = "hg_sec_" + Base64UrlEncode(secretBytes);
        var prefix = rawApiKey[..Math.Min(14, rawApiKey.Length)];
        var hash = HashApiKey(rawApiKey);

        return (clientId, rawApiKey, prefix, hash);
    }

    public string HashApiKey(string rawApiKey)
    {
        var bytes = Encoding.UTF8.GetBytes(rawApiKey.Trim());
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }

    public bool VerifyApiKey(string rawApiKey, string expectedHash)
    {
        if (string.IsNullOrWhiteSpace(rawApiKey) || string.IsNullOrWhiteSpace(expectedHash))
            return false;

        try
        {
            var actualBytes = Convert.FromHexString(HashApiKey(rawApiKey));
            var expectedBytes = Convert.FromHexString(expectedHash);
            return actualBytes.Length == expectedBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string Base64UrlEncode(byte[] data)
        => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
