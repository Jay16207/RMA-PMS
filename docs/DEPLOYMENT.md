# DEPLOYMENT GUIDE — CA Firm Practice Management System (CA-PMS)

## 1. Local Prototype Launch (Zero-Setup SQLite Persistence)
For local demonstration and day-to-day testing without installing PostgreSQL:
- Double-click **`Start CA-PMS.lnk`** or **`Start-CA-PMS.cmd`** in the repository root (`c:\Antigravity Projects\RMA Automation\`).
- `Start-Backend.cmd` launches `CaPms.Api.dll --prototype --urls http://127.0.0.1:5000`.
- Data persists locally in `backend/data/capms_prototype_v2.db` (SQLite) and Document Vault files in `backend/data/vault/` outside any web root.
- To reset demo data cleanly, stop the backend window and delete `backend/data/capms_prototype_v2.db`.

---

## 2. Production Option A — Linux VPS (Internet-Hosted: Nginx + systemd + PostgreSQL)
Assets under `deploy/linux/`:
1. **Provision server & directories:**
   ```bash
   sudo bash deploy/linux/setup-linux.sh
   ```
2. **Publish Backend & Build Frontend SPA:**
   ```bash
   dotnet publish backend/src/CaPms.Api/CaPms.Api.csproj -c Release -o /opt/capms
   cd frontend && npm ci && npm run build
   sudo cp -r dist/* /var/www/capms/
   ```
3. **Database & TLS:**
   - Edit `/etc/capms/capms.env` (`chmod 600`) with PostgreSQL connection string (`Host=127.0.0.1;Database=capms_prod;Username=capms_app;Password=...`).
   - Run EF Core migrations or initial database schema apply via `dotnet ef database update`.
   - Issue Let's Encrypt TLS certificate (`sudo certbot --nginx -d pms.example.com`).
4. **Enable Services & Daily Backups:**
   - `sudo systemctl start capms-api && sudo systemctl reload nginx`
   - Schedule cron for `deploy/linux/backup-postgres.sh` (daily `pg_dump` + Document Vault tarball with 30-day retention).

---

## 3. Production Option B — Windows Server (IIS + Kestrel + PostgreSQL)
Assets under `deploy/windows/`:
1. Verify `.NET 10 Hosting Bundle`, `PostgreSQL`, IIS + URL Rewrite + ARR 3.0 via `deploy/windows/install-prerequisites.ps1`.
2. Build Frontend (`npm run build`) — `frontend/public/web.config` automatically copies into `dist/web.config` for IIS SPA routing, `/api` proxy, and HSTS/XFO security headers.
3. Run `deploy/windows/setup-iis.ps1` to configure the IIS AppPool, HTTPS binding, and strict NTFS ACLs on the Document Vault.
4. Configure Task Scheduler to run `deploy/windows/backup-postgres-and-vault.ps1` daily and verify recoverability with `deploy/windows/restore-verification.ps1`.
