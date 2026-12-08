# FND-03 — Development infrastructure
Copy .env.example to .env in the repository root and set POSTGRES_PASSWORD to a strong unique secret.
```sh
docker compose --env-file .env -f infra/compose.yaml up --build -d
curl -fsS http://127.0.0.1:5080/health/live
curl -fsS http://127.0.0.1:5080/health/ready
docker compose --env-file .env -f infra/compose.yaml down
```
The one-shot migrate service applies EF migrations before API startup. FND-03 introduces only a baseline; FND-04 adds real domain tables. Liveness does not query DB; readiness checks connectivity and pending migrations. DB is not published; API is non-root and host-loopback-bound.
## Environment isolation
Development Compose is not a production deployment. Staging/production must use separate databases and credentials, least-privilege runtime and migration roles, a deployment secret manager, private network, TLS VerifyFull and trusted root. No production deployment is included.
Required: Database__Host, Database__Name, Database__User, Database__Password. Optional: Database__Port, Database__SslMode, Database__RootCertificate. Never put passwords in appsettings or command arguments. Docker administrators can inspect environment; local .env is not a production secret store.
## Backup/restore
Use pg_dump custom format, restore to an isolated new database and verify before replacing any data. CI tests a synthetic sentinel row and migration history. Production recovery policies belong to QA-06.
