# Super Admin password recovery

## What the bootstrap code does

`DbInitializer` finds the bootstrap user by email and creates the user, password hash, and SuperAdmin role only when that email is not already present. It does not update the password on an existing user when `BootstrapAdmin__Password` changes.

The login implementation verifies the submitted password with `UserManager.CheckPasswordAsync` and also requires `IsActive`. In the reported case, where the account is already active and has the SuperAdmin role, a changed bootstrap password can therefore fail because the existing stored hash was never changed. Email confirmation and lockout are not checked by this login method.

This explains the likely failure from source code; the production password has not been checked by this repository change. The utility below first compares the configured password with the existing Identity hash, without modifying the database. If they already match, it exits without a reset.

## Build on Linux Mint

From the repository root, run the tests and publish the separate Linux x64 utility:

```bash
dotnet test backend/EventManagement.Tests/EventManagement.Tests.csproj
dotnet publish backend/EventManagement.PasswordResetTool/EventManagement.PasswordResetTool.csproj \
  --configuration Release \
  --runtime linux-x64 \
  --self-contained false \
  --output /tmp/event-management-password-reset
```

The test command uses temporary SQLite test databases. Publishing creates a .NET 10 utility; it does not connect to EC2 or change any database.

Copy the published files to EC2 over SSH/SCP. Replace `EC2_USER` with the SSH account used for that instance:

```bash
ssh EC2_USER@32.237.21.254 'mkdir -p /tmp/event-management-password-reset'
scp -r /tmp/event-management-password-reset/. \
  EC2_USER@32.237.21.254:/tmp/event-management-password-reset/
```

## Before running on EC2

**Do not run the reset utility until you have explicitly approved changing the production password.** Before running it:

1. Make a verified, SQLite-consistent backup using your approved production backup process.
2. Confirm the API service's runtime user and service unit name. The utility must run as the same OS user that can access the database.
3. Confirm `/etc/event-management/api.env` contains the correct `DatabaseProvider=Sqlite`, `ConnectionStrings__DefaultConnection`, `BootstrapAdmin__Email`, and `BootstrapAdmin__Password` values. Do not paste or print the password.
4. Confirm the published utility is for the same Linux architecture and that EC2 has the .NET 10 ASP.NET Core runtime (`dotnet --list-runtimes`).

Find the actual API service name and user; service names vary by installation:

```bash
sudo systemctl list-units --type=service --all | grep -i event
sudo systemctl show YOUR_API_SERVICE.service --property=User --value
```

Replace `YOUR_API_SERVICE.service` with the service unit found above. Use that service's `User` value in the command below. If the output is empty, the service's configured user is root and the `User` property can be omitted. Do not guess the service user; SQLite file permissions matter.

## Run the one-time utility on EC2

After you have approved the production change, run:

```bash
sudo systemd-run --wait --pty --collect \
  --property=EnvironmentFile=/etc/event-management/api.env \
  --property=User=YOUR_API_USER \
  /usr/bin/dotnet /tmp/event-management-password-reset/EventManagement.PasswordResetTool.dll
```

Replace `YOUR_API_USER` with the service user. If it is root, omit the `--property=User=...` line. The environment file supplies the SQLite path and bootstrap email/password to the utility; secrets are not command-line arguments and are never printed.

The utility:

- refuses any database provider other than SQLite;
- does not run EF migrations, seed data, start the API, or expose an endpoint;
- finds the configured email with `UserManager`, then requires the account to be active and assigned the SuperAdmin role;
- checks the configured bootstrap password against the stored hash first and exits without changes if they match;
- only after a mismatch, requires you to type the exact account email to confirm the reset;
- uses `GeneratePasswordResetTokenAsync` and `ResetPasswordAsync`, checks the Identity result, and verifies the password, active status, role, and unchanged account ID;
- never prints the password or the reset token.

The reset changes the existing user's password through ASP.NET Core Identity. It does not delete or recreate the user, modify role assignments, or update events, bookings, or other application records. Do not run the API's normal startup seeding as a password-reset procedure.

## Verify after an actual reset

If the utility reports that the configured password already matches, it did not reset anything; investigate the submitted email, deployed API version, and client request instead of resetting the password.

After a reported successful reset:

1. Open `http://32.237.21.254` and log in through the normal UI using the configured bootstrap email and password. Do not put the password in a shell command or URL.
2. Open the Super Admin area and load a protected admin page (for example, the user administration page). This verifies that the normal login issued a role-bearing token and that protected admin authorization succeeds.
3. Check API health:

   ```bash
   curl --fail --show-error http://32.237.21.254/api/health
   ```

4. Confirm that the Super Admin account ID and role are unchanged. Compare application records with the verified pre-reset backup using your normal read-only data checks. This utility only calls Identity password-reset operations; it does not write business tables.

The reset utility does not enable HTTPS, change HTTP login behavior, or change the password-reset web links. It is an offline, explicitly invoked administrative action.
