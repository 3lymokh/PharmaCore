# PharmaCore
PharmaCore is a Pharmacy Management System built with C# and .NET Windows Forms to streamline pharmacy operations, including medicine inventory, sales, stock tracking, and expiration date management.

## Database setup

Run these commands from the repository root with SQL Server Express and `sqlcmd` installed.
For a new database, run:

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -b -i ".\database\Setup.sql"
```

For an existing PharmaCoreLab installation, add the application account table with:

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -b -i ".\database\UpgradeAccounts.sql"
```

The initial application login is `admin` with password `1234`. Changes made in Settings persist in SQL Server. Rerunning the upgrade preserves the current password and pharmacy records.
