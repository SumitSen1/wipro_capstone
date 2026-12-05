# One-time Super Admin password rotation

`EventManagement.SuperAdminPasswordRotationTool` is a separate console utility for rotating the password of an existing SuperAdmin account selected by email at runtime. It is not called during API startup and does not expose an endpoint.

The utility reads `DatabaseProvider` and `ConnectionStrings__DefaultConnection` from the process environment and refuses providers other than SQLite. It reuses the API's `AddEventManagementIdentity` registration, does not run migrations, and uses `UserManager.GeneratePasswordResetTokenAsync` followed by `UserManager.ResetPasswordAsync`.

Before attempting a reset, it requires the selected account to exist, be active, and have the `SuperAdmin` role. It generates a cryptographically random password that meets the configured Identity password policy. After reset, it verifies the same account ID and email, active status, SuperAdmin role, and new password. Only then does it print the new password once. It never outputs the old password, reset token, or generated password in an error message.

## Linux x64 build and transfer

From the repository root on Linux Mint:

```bash
dotnet test backend/EventManagement.Tests/EventManagement.Tests.csproj
dotnet publish backend/EventManagement.SuperAdminPasswordRotationTool/EventManagement.SuperAdminPasswordRotationTool.csproj \
  --configuration Release \
  --runtime linux-x64 \
  --self-contained false \
  --output /tmp/event-management-superadmin-password-rotation
```

Tests use disposable local SQLite databases. Build and publish do not connect to EC2 or change the production database.

Transfer the published files over SSH/SCP. Replace `EC2_USER` with the SSH username for the instance:

```bash
ssh EC2_USER@32.237.21.254 'mkdir -p /tmp/event-management-superadmin-password-rotation'
scp -r /tmp/event-management-superadmin-password-rotation/. \
  EC2_USER@32.237.21.254:/tmp/event-management-superadmin-password-rotation/
```

## Explicit EC2 execution

Before execution, confirm the API service user and verify that `/etc/event-management/api.env` points to the production SQLite database. Make a verified, SQLite-consistent backup. **No production data changes until you explicitly run the command below.**

Find the API service name and user; replace the service-name placeholder:

```bash
sudo systemctl list-units --type=service --all | grep -i event
sudo systemctl show YOUR_API_SERVICE.service --property=User --value
```

After confirming the service user, run the rotation as that same OS user to preserve SQLite permissions:

```bash
sudo systemd-run --wait --pty --collect \
  --property=EnvironmentFile=/etc/event-management/api.env \
  --property=User=YOUR_API_USER \
  /usr/bin/dotnet /tmp/event-management-superadmin-password-rotation/EventManagement.SuperAdminPasswordRotationTool.dll
```

Replace `YOUR_API_USER` with the API service user. If it is empty because the service runs as root, omit the `--property=User=...` line. The environment file is loaded by systemd; secrets are not passed as command-line arguments. Do not pipe or redirect the command output. Store the generated password only in an approved secret manager; it is not saved by this utility.

The utility changes the password/security stamp of the selected existing account through Identity. It does not change account roles, other users, business records, or schema.
