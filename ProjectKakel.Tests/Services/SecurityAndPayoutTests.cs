using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using ProjectKakel.Services;

namespace ProjectKakel.Tests.Services
{
    public class SecurityAndPayoutTests : IDisposable
    {
        private readonly string _tempRoot;

        public SecurityAndPayoutTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "ProjectKakel_KycTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }

        private EncryptedLocalKycDocumentStorageService CreateKycStorage()
        {
            var envMock = new Mock<IWebHostEnvironment>();
            envMock.SetupGet(e => e.ContentRootPath).Returns(_tempRoot);
            envMock.SetupGet(e => e.WebRootPath).Returns(Path.Combine(_tempRoot, "wwwroot"));

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Storage:KycRootPath"] = Path.Combine(_tempRoot, "vault"),
                    ["Storage:EncryptionKey"] = "UnitTest_AES256GCM_SecretKey_32BytesMin!"
                })
                .Build();

            return new EncryptedLocalKycDocumentStorageService(envMock.Object, config);
        }

        [Fact]
        public async Task KycStorage_EncryptsFileAtRest_AndDecryptsRoundtrip()
        {
            var storage = CreateKycStorage();
            var secretContent = Encoding.UTF8.GetBytes("%PDF-1.4 PASSPORT_SECRET_999111_SENSITIVE");
            using var ms = new MemoryStream(secretContent);
            var formFile = new FormFile(ms, 0, secretContent.Length, "documentUpload", "../../evil_passport.pdf");

            var (ok, storageKey, err) = await storage.SaveAsync("user-1", formFile);

            Assert.True(ok, err);
            Assert.StartsWith("vault:", storageKey);
            Assert.DoesNotContain("..", storageKey);

            // Verify raw encrypted file on disk does NOT contain plaintext
            var rawFiles = Directory.GetFiles(Path.Combine(_tempRoot, "vault"));
            var encryptedBytes = await File.ReadAllBytesAsync(Assert.Single(rawFiles));
            var rawText = Encoding.UTF8.GetString(encryptedBytes);
            Assert.DoesNotContain("PASSPORT_SECRET_999111", rawText);

            // Verify authorized read decrypts exact original bytes
            var decrypted = await storage.ReadAsync(storageKey);
            Assert.NotNull(decrypted);
            Assert.Equal("application/pdf", decrypted.ContentType);
            Assert.Equal(secretContent, decrypted.Content);
        }

        [Fact]
        public async Task KycStorage_RejectsDisallowedExtension_AndPathTraversal()
        {
            var storage = CreateKycStorage();
            var payload = Encoding.UTF8.GetBytes("MZ_FAKE_EXE");
            using var ms = new MemoryStream(payload);
            var exeFile = new FormFile(ms, 0, payload.Length, "documentUpload", "malware.exe");

            var (ok, _, err) = await storage.SaveAsync("user-1", exeFile);
            Assert.False(ok);
            Assert.Contains("Only PDF, JPG, JPEG, and PNG", err);

            var traversal = await storage.ReadAsync("vault:../appsettings.json");
            Assert.Null(traversal);
        }

        [Fact]
        public async Task PayoutProvider_SandboxFiatAndEthPayouts_ReturnValidReferences()
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Payouts:EnableLiveStripePayouts"] = "false",
                    ["Crypto:EnableLiveEthBroadcast"] = "false"
                })
                .Build();

            var svc = new StripeAndCustodyPayoutService(
                config,
                new Mock<IHttpClientFactory>().Object,
                new Mock<ILogger<StripeAndCustodyPayoutService>>().Object);

            var fiat = await svc.ExecuteFiatPayoutAsync(42, 150m, "SE4550000000058398257466", "user@test.com");
            Assert.True(fiat.Succeeded);
            Assert.Equal("Sandbox", fiat.Mode);
            Assert.StartsWith("po_sandbox_42_", fiat.ReferenceId);

            var eth = await svc.BroadcastEthWithdrawalAsync("user-1", 0.25m, "0x742d35Cc6634C0532925a3b844Bc454e4438f44e");
            Assert.True(eth.Succeeded);
            Assert.Equal("Sandbox", eth.Mode);
            Assert.StartsWith("0x", eth.ReferenceId);
            Assert.Equal(66, eth.ReferenceId.Length);
        }

        [Fact]
        public async Task PayoutProvider_LiveEthBroadcast_CallsCustodySignerApi()
        {
            string? capturedApiKey = null;
            var handler = new StubHttpHandler(req =>
            {
                capturedApiKey = req.Headers.TryGetValues("X-Api-Key", out var vals) ? vals.FirstOrDefault() : null;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"txHash\":\"0xdeadbeef1234567890\"}", Encoding.UTF8, "application/json")
                };
            });

            var factoryMock = new Mock<IHttpClientFactory>();
            factoryMock.Setup(f => f.CreateClient("CustodySigner")).Returns(new HttpClient(handler));

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Crypto:EnableLiveEthBroadcast"] = "true",
                    ["Crypto:CustodySignerUrl"] = "https://signer.internal.test/v1/broadcast",
                    ["Crypto:CustodyApiKey"] = "custody_key_xyz",
                    ["Crypto:Network"] = "sepolia"
                })
                .Build();

            var svc = new StripeAndCustodyPayoutService(
                config,
                factoryMock.Object,
                new Mock<ILogger<StripeAndCustodyPayoutService>>().Object);

            var res = await svc.BroadcastEthWithdrawalAsync("user-1", 0.1m, "0x742d35Cc6634C0532925a3b844Bc454e4438f44e");
            Assert.True(res.Succeeded);
            Assert.Equal("CustodyLive", res.Mode);
            Assert.Equal("0xdeadbeef1234567890", res.ReferenceId);
            Assert.Equal("custody_key_xyz", capturedApiKey);
        }

        private sealed class StubHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;
            public StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(_handler(request));
        }
    }
}
