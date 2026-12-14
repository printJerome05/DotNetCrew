# Linux VPS Deployment: systemd, Nginx / Caddy Reverse Proxy & Docker Compose

## 1. Hardened Linux `systemd` Unit for `.NET 8/9/10`
- Run Kestrel on loopback (`ASPNETCORE_URLS=http://127.0.0.1:5000`) under a dedicated non-login system account (`dotnetapp`):
  ```ini
  [Unit]
  Description=MyErp ASP.NET Core API
  After=network.target

  [Service]
  WorkingDirectory=/var/www/myerp
  ExecStart=/usr/bin/dotnet /var/www/myerp/MyErp.Api.dll
  Restart=always
  RestartSec=5
  KillSignal=SIGINT
  SyslogIdentifier=myerp-api
  User=dotnetapp
  Environment=ASPNETCORE_ENVIRONMENT=Production
  Environment=ASPNETCORE_URLS=http://127.0.0.1:5000
  EnvironmentFile=/etc/myerp/secrets.env
  NoNewPrivileges=true
  PrivateTmp=true

  [Install]
  WantedBy=multi-user.target
  ```
- Restrict `/etc/myerp/secrets.env` to `chmod 600` owned by `dotnetapp`.

## 2. Nginx Reverse Proxy + ASP.NET Core `ForwardedHeaders`
- Terminate TLS (Let's Encrypt / Certbot) in Nginx, redirect HTTP -> HTTPS (`return 301 https://$host$request_uri;`), and forward real client scheme/IP:
  ```nginx
  proxy_set_header Host $host;
  proxy_set_header X-Real-IP $remote_addr;
  proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
  proxy_set_header X-Forwarded-Proto $scheme;
  ```
- In `Program.cs`, register `UseForwardedHeaders()` **before** `UseAuthentication()` and restrict `KnownProxies` to `127.0.0.1` so untrusted clients cannot spoof headers.

## 3. Production Docker Compose Hardening
- Never use `:latest` tags; pin exact SemVer tags (`myerp-api:2.1.0`).
- Define `healthcheck`, `restart: unless-stopped`, `mem_limit` / `deploy.resources.limits`, and inject secrets via gitignored `.env` or Docker `secrets:` rather than plaintext `environment:` literals.
