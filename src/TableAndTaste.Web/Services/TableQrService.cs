using System.Net;
using Microsoft.AspNetCore.DataProtection;
using QRCoder;

namespace TableAndTaste.Web.Services;

public sealed class TableQrService
{
    private readonly IDataProtector _protector;
    private readonly string? _publicBaseUrl;

    public TableQrService(IDataProtectionProvider dataProtectionProvider, IConfiguration configuration)
    {
        _protector = dataProtectionProvider.CreateProtector("TableAndTaste.TableQr.v1");
        _publicBaseUrl = configuration["Qr:PublicBaseUrl"]?.Trim().TrimEnd('/');
    }

    public string CreateToken() => SecureTokens.Create();

    public string Hash(string token) => SecureTokens.Hash(token);

    public string Protect(string token) => _protector.Protect(token);

    public string? Unprotect(string? protectedToken)
    {
        if (string.IsNullOrWhiteSpace(protectedToken))
        {
            return null;
        }

        try
        {
            return _protector.Unprotect(protectedToken);
        }
        catch
        {
            return null;
        }
    }

    public string BuildPublicUrl(HttpRequest request, string token)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_publicBaseUrl)
            ? $"{request.Scheme}://{request.Host}"
            : _publicBaseUrl;

        return $"{baseUrl}/Customer/Menu?table={Uri.EscapeDataString(token)}";
    }

    public bool UsesLoopbackBaseUrl(HttpRequest request)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_publicBaseUrl)
            ? $"{request.Scheme}://{request.Host}"
            : _publicBaseUrl;

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
               (IPAddress.TryParse(uri.Host, out var address) && IPAddress.IsLoopback(address));
    }

    public byte[] CreatePng(string content, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule);
    }
}

