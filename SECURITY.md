# Security policy

Syzygy holds sign-in tokens with full access to your cloud drives, so security reports are taken seriously.

## Reporting a vulnerability

Please **do not open a public issue**. Report it privately through GitHub:
**Security → Report a vulnerability** on this repository ([direct link](https://github.com/MysticManVP/syzygy/security/advisories/new)).

Include what you found, how to reproduce it, and the impact you expect. You'll get a reply as soon as possible.

## Scope

- The server (`src/Syzygy.Server`): admin web UI, device pairing and token API, scheduled mirror.
- The Windows client (`src/Syzygy.Client`): sync engine and Cloud Files integration.
- The provider connectors (`src/Syzygy.Core`).
- The Docker image and deployment files.

## Hardening notes for self-hosters

- Set `BIND_ADDRESS` to the server's Tailscale IP so port 8787 is not reachable from your LAN.
- Use a long random `SYZYGY_ADMIN_PASSWORD` (at least 12 characters is enforced).
- Treat the `syzygy-data` and `syzygy-keys` volumes as secret, and keep their backups apart: the first holds the encrypted refresh tokens, the second the keys to them. Setups made with an older compose file keep both in `syzygy-data` until you add the `syzygy-keys` volume and `SYZYGY_KEYS_DIR`.
- If you think the server was compromised, revoke Syzygy's access at account.microsoft.com and myaccount.google.com (Security → third-party apps), not only in the Syzygy UI.
