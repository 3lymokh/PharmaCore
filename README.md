# PharmaCore
PharmaCore is a Pharmacy Management System built with C# and .NET Windows Forms to streamline pharmacy operations, including medicine inventory, sales, stock tracking, and expiration date management.

## Build on Windows

1. Install Visual Studio with support for `.slnx` solutions, the **.NET desktop development** workload, and the **.NET Framework 4.7.2 targeting pack**. Install SQL Server Express and the `sqlcmd` command-line tool for database setup.
2. Open `PharmaCore.slnx` and select **Release** and **Build → Build Solution**. This builds the pharmacy application (`PharmaCore`), its TCP stock server (`PharmaCore.Server`), and their shared message library (`PharmaCore.Protocol`).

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

## Running the client and server

Start `PharmaCore.Server` and click **Start** before signing in to `PharmaCore`. The server reads its SQL connection from `PharmaCore.Server/App.config`. Its Windows account needs access to the pharmacy database.

The desktop client reads `ServerHost`, `ServicePort` (5051) and `StockPort` (5050) from `PharmaCore/App.config`. Port 5051 carries pharmacy operations over a Windows-authenticated, encrypted WCF connection. For a client on another machine, set the host to the server's Windows network name, use Windows credentials recognized by the server, and select the server's LAN address for the stock listener.

In **Branch stock**, connect and send a medicine ID with **Get stock**. In the server window, select the matching client and medicine under **Pending stock requests**. **Accept** looks up the current quantity and replies to that client. **Reject** sends a rejection immediately. Disconnecting the client or stopping the server clears its pending requests.

### Broadcast a stock announcement

With at least one branch connected, enter a message in **Stock announcement** on the server and click **Broadcast**. Each currently connected branch sees **Stock announcement:** followed by the message in its history, even while idle. Clients can continue using **Get stock** on the same connection. The server log records how many connections were successfully written to. Branches that connect later receive future announcements.

## Background reports and network operations

**Reports** reads sales and expiry data asynchronously. A background task calculates the daily sales totals. The progress bar shows activity during the SQL reads and a percentage as sales rows are processed. **Cancel** stops the current operation and **Refresh** starts a new one. The screen updates its tables and chart on the WinForms UI thread.

**Branch stock** exchanges length-prefixed UTF-8 messages over TCP. Each connected branch has an independent receive loop and sends inventory requests to the server. After approval, the server queries stock by ID, replies to the requesting branch, and protects the active-client collection with a lock. A dedicated worker writes timestamped activity logs to `%LOCALAPPDATA%\PharmaCore\Logs`.
