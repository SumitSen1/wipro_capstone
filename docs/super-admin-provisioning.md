# One-time Super Admin provisioning

`EventManagement.SuperAdminProvisioningTool` is a separate .NET console utility for provisioning the `ankit@gmail.com` account. It is not called by API startup and does not expose an endpoint.

The utility reads `DatabaseProvider` and `ConnectionStrings__DefaultConnection` from the process environment and refuses any provider other than SQLite. It does not run migrations. It checks for the email first and exits without modifying an existing account. It also checks that the `SuperAdmin` role already exists; it never creates or duplicates roles.

If provisioning proceeds, it creates `Ankit` with the requested email/username, active and email-confirmed status, generates a 32-character password using the cryptographic random-number generator and the API's configured Identity password requirements, and assigns the existing SuperAdmin role. It verifies the account and role before printing the password once. The password is not written to a file, log, or source code. Do not pipe or redirect the command output.

## Linux x64 build and transfer

From the repository root on Linux Mint:

```bash
dotnet test backend/EventManagement.Tests/EventManagement.Tests.csproj
dotnet publish backend/EventManagement.SuperAdminProvisioningTool/EventManagement.SuperAdminProvisioningTool.csproj \
  --configuration Release \
  --runtime linux-x64 \
  --self-contained false \
  --output /tmp/event-management-superadmin-provisioning
```

Tests use disposable local SQLite databases. Publishing does not connect to EC2.

Transfer the published files over SSH/SCP. Replace `EC2_USER` with the SSH username for the instance:

```bash
ssh EC2_USER@32.237.21.254 'mkdir -p /tmp/event-management-superadmin-provisioning'
scp -r /tmp/event-management-superadmin-provisioning/. \
  EC2_USER@32.237.21.254:/tmp/event-management-superadmin-provisioning/
```

## EC2 execution

Before execution, confirm the API service user, verify that `/etc/event-management/api.env` contains the production SQLite provider and connection string, ensure the existing `SuperAdmin` role is present, and take a verified SQLite-consistent backup. **The production database remains untouched unless you explicitly run the command below.**

Find the API service name and user; replace the service-name placeholder:

```bash
sudo systemctl list-units --type=service --all | grep -i event
sudo systemctl show YOUR_API_SERVICE.service --property=User --value
```

After confirming the service user, run as that same OS user so SQLite permissions remain correct:

```bash
sudo systemd-run --wait --pty --collect \
  --property=EnvironmentFile=/etc/event-management/api.env \
  --property=User=YOUR_API_USER \
  /usr/bin/dotnet /tmp/event-management-superadmin-provisioning/EventManagement.SuperAdminProvisioningTool.dll
```

Replace `YOUR_API_USER` with the user reported by `systemctl`. If it is empty because the API runs as root, omit the `--property=User=...` line. The environment file is loaded by systemd and secrets are not command-line arguments. Do not redirect, pipe, or capture the utility's output: the generated password is shown once in the terminal after all checks pass. Keep it in an approved secret manager if it must be retained.

The operation does not alter the bootstrap admin or any existing account. It creates a new Identity user and assigns that new user to the existing role. If the email already exists, or the role is missing, it exits without creating the account.
