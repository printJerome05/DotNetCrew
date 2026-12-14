# Windows Server On-Premise Deployment: IIS Blue-Green, Windows Services & LAN Rollout

## 1. Windows Server IIS Blue-Green / Atomic Cutover
1. Verify the **ASP.NET Core Hosting Bundle** matching the app's major `.NET` version is installed.
2. Enforce **one `InProcess` app per IIS Application Pool** (`No Managed Code`, `StartMode=AlwaysRunning`).
3. **Blue-Green Directory Swap (Zero File-Lock Errors):**
   - Publish immutable release folders `C:\Sites\MyApi\releases\2.1.0` alongside `2.0.0`.
   - Smoke-test on an internal staging port or switch IIS site physical path (`Set-ItemProperty IIS:\Sites\MyApi -Name physicalPath -Value ...`), then recycle the pool cleanly.
   - Rollback in <30 seconds by pointing `physicalPath` back to `releases\2.0.0`.

## 2. Windows Service Rollout (`BackgroundService` / Legacy `ServiceBase`)
- Enable `.UseWindowsService()` in modern `.NET` Worker Services.
- Run under a **group Managed Service Account (gMSA)** or dedicated least-privilege AD service account—never `LocalSystem`.
- Register with automatic crash recovery:
  ```powershell
  sc.exe create "MyErpWorker" binPath= "C:\Services\MyErpWorker\MyErpWorker.exe" start= delayed-auto obj= "DOMAIN\gMSA_ErpWorker$"
  sc.exe failure "MyErpWorker" reset= 86400 actions= restart/5000/restart/15000/restart/30000
  ```
- Safe update sequence: `Stop-Service` -> wait until `Stopped` -> backup old folder -> mirror new binaries -> `Start-Service` -> verify `Status -eq 'Running'` and check Windows Event Viewer Application logs.

## 3. Pre-Deploy SQL Server Backup & Migration Execution
- Always run a verified copy-only backup before schema changes:
  ```sql
  BACKUP DATABASE [ErpProd] TO DISK = N'D:\Backups\ErpProd_pre_2.1.0.bak' WITH COPY_ONLY, COMPRESSION, CHECKSUM, STATS = 10;
  ```
- Execute the CI-built EF Core Migration Bundle (`.\efbundle.exe --connection "..."`) or idempotent SQL script from a dedicated deployment job using a migration-only SQL login—never from app startup.

## 4. Enterprise LAN / Intranet Desktop Rollout
- Host ClickOnce manifests or Velopack release feeds over HTTPS (or signed internal UNC share `\\fileserver\Deploy\MyErp\`).
- For machine-wide MSI installs via Intune/SCCM/GPO, test silent unattended installation (`msiexec /i MyErp-2.1.0.msi /qn /l*v install.log`) and rollback uninstall before broad rollout.
