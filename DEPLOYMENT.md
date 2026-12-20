# ProjectKakel — Production & Local Operations Guide

## 1. Local Stripe Webhook Forwarding (Stripe CLI)
Stripe CLI (`stripe`) is used to forward live webhook events to your local server (`http://localhost:5293/Payment/Webhook`):

```powershell
# 1. Authenticate Stripe CLI in your browser
stripe login

# 2. Forward webhooks to local ProjectKakel
stripe listen --forward-to http://localhost:5293/Payment/Webhook

# 3. Copy the whsec_... signing secret printed above into .NET User Secrets
dotnet user-secrets set "Stripe:WebhookSecret" "whsec_YOUR_SECRET_HERE" --project ProjectKakel
```

### Rotating Old Test Keys
Revoke any test keys previously shared or pasted in logs/chat from **Stripe Dashboard → Developers → API keys**, then store the new key only in `.NET User Secrets` (dev) or your cloud secret manager (prod):
```powershell
dotnet user-secrets set "Stripe:SecretKey" "rk_test_..." --project ProjectKakel
dotnet user-secrets set "Stripe:PublishableKey" "pk_test_..." --project ProjectKakel
```

---

## 2. Ethereum Sepolia / Mainnet Configuration
By default in Development, `EthereumVerificationService` queries `https://ethereum-sepolia-rpc.publicnode.com` and falls back to Sandbox Mode when a synthetic tx hash isn't on Sepolia.

For production (`appsettings.Production.json`), strict on-chain verification is enabled (`Crypto:RequireOnChainVerification = true`):
- `Crypto__Network`: `sepolia` (staging) or `mainnet` (production)
- `Crypto__EthereumRpcUrl`: Your Alchemy / Infura / QuickNode JSON-RPC endpoint
- `Crypto__PlatformEthDepositAddress`: Your multisig / custody deposit address (`0x...`)
- `Crypto__EnableLiveEthBroadcast`: Set to `true` only once `Crypto__CustodySignerUrl` & `Crypto__CustodyApiKey` (Fireblocks / KMS / signing service) are wired.

---

## 3. Outbound Fiat Payouts (Stripe Payouts)
- **Sandbox (default):** Approving a Fiat Withdrawal in `/Manager` records a sandbox reference (`po_sandbox_...`), marks the transaction `Completed`, and queues an async approval email via the Outbox.
- **Live (`Payouts__EnableLiveStripePayouts=true`):** Calls Stripe's `PayoutService` with idempotency key `fiat_payout_tx_{id}` so retries can never duplicate a payout.

---

## 4. Encrypted KYC Document Storage
User ID documents uploaded via `/Verification/Verify` are encrypted at rest with **AES-256-GCM** outside `wwwroot` (`App_Data/KycVault` locally, `/var/projectkakel/kyc-vault` in Docker) and are served exclusively through the Admin-only audited endpoint `GET /Admin/DownloadKycDocument?userId=...` (`Cache-Control: no-store`).

- Set a dedicated 32+ character `Storage__EncryptionKey` in production.
- For multi-node cloud hosting, implement `IKycDocumentStorageService` backed by private Azure Blob Storage or AWS S3 with SSE-KMS.

---

## 5. Production Email (SMTP)
Replace the Mailtrap sandbox settings with a real transactional provider (Resend, Postmark, SendGrid, or AWS SES) via environment variables:
- `Smtp__Host`, `Smtp__Port`, `Smtp__Username`, `Smtp__Password`

---

## 6. Database Migrations (Clean Baseline)
EF Core migrations have been re-baselined into a single complete `InitialCreate` migration. On startup, `InitializeAndSeedDatabaseAsync()` automatically runs `Database.MigrateAsync()` on relational databases. You can also run manually:
```powershell
dotnet ef database update --project ProjectKakel
```

---

## 7. Docker Production Deployment
Copy `.env.example` values into a server-side `.env` file (never committed to Git) and run behind a TLS reverse proxy (Caddy, Nginx, or Azure Container Apps ingress):
```powershell
docker compose -f docker-compose.prod.yml up -d --build
```
