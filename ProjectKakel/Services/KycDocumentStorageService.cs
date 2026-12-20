using System.Security.Cryptography;
using System.Text;

namespace ProjectKakel.Services
{
    public sealed record KycDocumentData(byte[] Content, string ContentType, string DownloadFileName);

    public interface IKycDocumentStorageService
    {
        Task<(bool Succeeded, string StorageKey, string ErrorMessage)> SaveAsync(string userId, IFormFile file);
        Task<KycDocumentData?> ReadAsync(string storageKey);
    }

    /// <summary>
    /// Stores KYC identity documents outside wwwroot with AES-256-GCM encryption at rest.
    /// Swap this registration with an Azure Blob Storage or AWS S3 implementation in multi-node cloud deployments.
    /// </summary>
    public class EncryptedLocalKycDocumentStorageService : IKycDocumentStorageService
    {
        private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB
        private const int NonceSize = 12;
        private const int TagSize = 16;

        private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png"
        };

        private readonly string _vaultRoot;
        private readonly string _webRoot;
        private readonly byte[] _encryptionKey;

        public EncryptedLocalKycDocumentStorageService(
            IWebHostEnvironment env,
            IConfiguration config)
        {
            var customRoot = config["Storage:KycRootPath"];
            _vaultRoot = !string.IsNullOrWhiteSpace(customRoot)
                ? customRoot
                : Path.Combine(env.ContentRootPath, "App_Data", "KycVault");
            _webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");

            var keyMaterial = config["Storage:EncryptionKey"];
            if (string.IsNullOrWhiteSpace(keyMaterial) || keyMaterial.Contains("SET_VIA_"))
            {
                keyMaterial = config["Jwt:Key"] ?? "ProjectKakel-Dev-Fallback-Kyc-Encryption-Key-32B!";
            }

            _encryptionKey = SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial));
        }

        public async Task<(bool Succeeded, string StorageKey, string ErrorMessage)> SaveAsync(string userId, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return (false, string.Empty, "Please select a valid document file.");

            if (file.Length > MaxFileSizeBytes)
                return (false, string.Empty, "KYC document must be 10 MB or smaller.");

            var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
            if (!AllowedExtensions.ContainsKey(ext))
                return (false, string.Empty, "Only PDF, JPG, JPEG, and PNG documents are allowed.");

            Directory.CreateDirectory(_vaultRoot);

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var plaintext = ms.ToArray();

            var nonce = RandomNumberGenerator.GetBytes(NonceSize);
            var tag = new byte[TagSize];
            var ciphertext = new byte[plaintext.Length];

            using (var aes = new AesGcm(_encryptionKey, TagSize))
            {
                aes.Encrypt(nonce, plaintext, ciphertext, tag);
            }

            var safeFileId = $"{Guid.NewGuid():N}{ext}.enc";
            var fullPath = Path.Combine(_vaultRoot, safeFileId);

            await using (var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await fs.WriteAsync(nonce);
                await fs.WriteAsync(tag);
                await fs.WriteAsync(ciphertext);
            }

            return (true, $"vault:{safeFileId}", string.Empty);
        }

        public async Task<KycDocumentData?> ReadAsync(string storageKey)
        {
            if (string.IsNullOrWhiteSpace(storageKey)) return null;

            if (storageKey.StartsWith("vault:", StringComparison.Ordinal))
            {
                var safeName = storageKey["vault:".Length..];
                if (string.IsNullOrWhiteSpace(safeName) ||
                    safeName.Contains("..", StringComparison.Ordinal) ||
                    safeName.Contains('/') ||
                    safeName.Contains('\\'))
                {
                    return null;
                }

                var fullPath = Path.Combine(_vaultRoot, safeName);
                if (!File.Exists(fullPath)) return null;

                var blob = await File.ReadAllBytesAsync(fullPath);
                if (blob.Length < NonceSize + TagSize) return null;

                var nonce = blob.AsSpan(0, NonceSize);
                var tag = blob.AsSpan(NonceSize, TagSize);
                var ciphertext = blob.AsSpan(NonceSize + TagSize);
                var plaintext = new byte[ciphertext.Length];

                using (var aes = new AesGcm(_encryptionKey, TagSize))
                {
                    aes.Decrypt(nonce, ciphertext, tag, plaintext);
                }

                var originalName = safeName.EndsWith(".enc", StringComparison.OrdinalIgnoreCase)
                    ? safeName[..^4]
                    : safeName;
                var ext = Path.GetExtension(originalName);
                var contentType = AllowedExtensions.GetValueOrDefault(ext, "application/octet-stream");
                return new KycDocumentData(plaintext, contentType, $"kyc_{originalName}");
            }

            // Legacy fallback for pre-migration /uploads/kyc/* files (kept safe against traversal)
            if (storageKey.StartsWith("/uploads/kyc/", StringComparison.OrdinalIgnoreCase))
            {
                var legacyFolder = Path.GetFullPath(Path.Combine(_webRoot, "uploads", "kyc"));
                var fileName = Path.GetFileName(storageKey);
                var candidate = Path.GetFullPath(Path.Combine(legacyFolder, fileName));
                if (!candidate.StartsWith(legacyFolder, StringComparison.OrdinalIgnoreCase) || !File.Exists(candidate))
                    return null;

                var bytes = await File.ReadAllBytesAsync(candidate);
                var ext = Path.GetExtension(candidate);
                var contentType = AllowedExtensions.GetValueOrDefault(ext, "application/octet-stream");
                return new KycDocumentData(bytes, contentType, fileName);
            }

            return null;
        }
    }
}
