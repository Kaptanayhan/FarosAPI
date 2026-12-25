using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
#nullable enable
namespace FarosAPI.WebApi.Services
{
    public class UabVerificationService
    {
        private const string BaseUrl = "https://gemiadami.uab.gov.tr";
        private const string VerifyUrl = BaseUrl + "/api/documents/wallet-verification";

        private readonly HttpClient _httpClient;

        public UabVerificationService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<string> VerifyWalletRawAsync(
            string identityNumber,
            string walletNumber,
            CancellationToken ct = default,
            string? cookieOverride = null)
        {
            var id = identityNumber?.Trim() ?? string.Empty;
            var wallet = walletNumber?.Trim() ?? string.Empty;
            var path = $"/verification/{id}/{wallet}";
            var pageUrl = $"{BaseUrl}{path}";

            // 1. Önce sayfayı GET edip NSC_ESNS çerezini al
            string? cookieHeader = cookieOverride;
            int pageStatus = 0;

            if (string.IsNullOrWhiteSpace(cookieHeader))
            {
                using var pageReq = new HttpRequestMessage(HttpMethod.Get, pageUrl);
                pageReq.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
                pageReq.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Linux; Android 16; Pixel 10) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0.0.0 Mobile Safari/537.36");

                using var pageRes = await _httpClient.SendAsync(pageReq, ct);
                pageStatus = (int)pageRes.StatusCode;

                if (pageRes.Headers.TryGetValues("Set-Cookie", out var setCookies))
                {
                    var pairs = setCookies
                        .Select(c => c.Split(';', 2)[0].Trim())
                        .Where(c => !string.IsNullOrEmpty(c));
                    cookieHeader = string.Join("; ", pairs);
                }
            }

            // 2. JSON gövdesini charset'siz application/json + sabit Content-Length olarak hazırla
            var jsonBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
            {
                identityNumber = id,
                walletNumber = wallet
            }));

            var content = new ByteArrayContent(jsonBytes);
            content.Headers.Remove("Content-Type");
            content.Headers.TryAddWithoutValidation("Content-Type", "application/json");
            content.Headers.ContentLength = jsonBytes.Length;

            using var verifyReq = new HttpRequestMessage(HttpMethod.Post, VerifyUrl)
            {
                Content = content
            };

            verifyReq.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*");
            verifyReq.Headers.TryAddWithoutValidation("Accept-Language", "tr-TR,tr;q=0.9,en-US;q=0.8,en;q=0.7");
            verifyReq.Headers.TryAddWithoutValidation("Authorization", "");
            verifyReq.Headers.TryAddWithoutValidation("Origin", BaseUrl);
            verifyReq.Headers.TryAddWithoutValidation("Referer", pageUrl);
            verifyReq.Headers.TryAddWithoutValidation("Sec-Fetch-Dest", "empty");
            verifyReq.Headers.TryAddWithoutValidation("Sec-Fetch-Mode", "cors");
            verifyReq.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
            verifyReq.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Linux; Android 16; Pixel 10) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0.0.0 Mobile Safari/537.36");
            verifyReq.Headers.TryAddWithoutValidation("X-path-name", path);
            verifyReq.Headers.TryAddWithoutValidation("sec-ch-ua", "\"Google Chrome\";v=\"159\", \"Not/A)Brand\";v=\"8\", \"Chromium\";v=\"159\"");
            verifyReq.Headers.TryAddWithoutValidation("sec-ch-ua-mobile", "?1");
            verifyReq.Headers.TryAddWithoutValidation("sec-ch-ua-platform", "\"Android\"");

            if (!string.IsNullOrWhiteSpace(cookieHeader))
            {
                verifyReq.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
            }

            using var response = await _httpClient.SendAsync(verifyReq, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            var mediaType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
            var location = response.Headers.Location?.ToString();

            if (!response.IsSuccessStatusCode ||
                mediaType.Contains("html", StringComparison.OrdinalIgnoreCase) ||
                body.TrimStart().StartsWith("<", StringComparison.Ordinal))
            {
                var bodyPreview = body.Length > 200 ? body[..200] : body;

                throw new InvalidOperationException(
                    $"UAB JSON yerine beklenmeyen yanıt döndü. " +
                    $"PageStatus={pageStatus}, SentCookie={cookieHeader ?? "-"}, " +
                    $"Status={(int)response.StatusCode}, ContentType={mediaType}, " +
                    $"Location={location ?? "-"}, Body={bodyPreview}");
            }

            return body;
        }
    }
}