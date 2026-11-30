# ADR 0004: Dedicated .NET 10 Check Worker and Socket-Level SSRF Protection

- **Status:** Accepted
- **Date:** 2026-11-30

## Context

Yuzuy executes user-configured HTTP/HTTPS requests continuously from Azure. It must measure accurate per-phase timings (DNS, TCP, TLS, TTFB, Total), inspect SSL certificates directly, avoid duplicate executions across worker replicas, and prevent Server-Side Request Forgery (SSRF) against internal Azure or private networks.

## Decision

- Run checks in a dedicated **`Yuzuy.Worker`** .NET 10 host separate from `Yuzuy.Api`.
- Use a custom `SocketsHttpHandler` with `ConnectCallback` to:
  1. Resolve DNS explicitly and validate **every resolved IP** before opening a socket, rejecting loopback, RFC 1918 private networks, link-local, Azure IMDS (`169.254.169.254`), and IPv6 local/ULA ranges—even across HTTP redirects or DNS rebinding.
  2. Measure DNS, TCP, TLS handshake, TTFB (`ResponseHeadersRead`), and total latency accurately.
  3. Inspect `X509Certificate2.NotAfter` and issuer directly for SSL expiry alerts.
- Claim due monitors from SQL Server using `WITH (UPDLOCK, READPAST, ROWLOCK)` and `LockedUntilUtc` so multiple worker replicas never double-run a monitor.
- Encrypt sensitive monitor headers/bodies at rest (Key Vault-backed Data Protection / `AesGcm`) and never expose them in plaintext responses or logs.

## Consequences

- Strong defense-in-depth against SSRF and secret leakage.
- Clean separation of scaling and failure domains between the public API and the check engine.
