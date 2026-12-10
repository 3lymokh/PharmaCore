# PharmaCore
PharmaCore is a Pharmacy Management System built with C# and .NET Windows Forms to streamline pharmacy operations, including medicine inventory, sales, stock tracking, and expiration date management.

## Build on Windows

1. Install Visual Studio with support for `.slnx` solutions, the **.NET desktop development** workload, and the **.NET Framework 4.7.2 targeting pack**. Install SQL Server Express and the `sqlcmd` command-line tool for database setup.
2. Open `PharmaCore.slnx`. In Solution Explorer, right-click the solution and select **Restore NuGet Packages**.
3. Select **Release** and **Build → Build Solution**. This builds the pharmacy application (`PharmaCore`), its TCP stock server (`PharmaCore.Server`), and their shared message library (`PharmaCore.Protocol`).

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

Both executables use the connection string named `Pharma`. If your SQL Server instance differs from `.\SQLEXPRESS`, change the instance name in the setup command and in **both** `PharmaCore/App.config` and `PharmaCore.Server/App.config`, then rebuild. The default database is `PharmaCoreLab`. Windows authentication uses the account running each executable.

## Start the stock server and connect a branch

1. From the repository root, launch `.\PharmaCore.Server\bin\Release\PharmaCore.Server.exe`. In **Bind address**, keep `127.0.0.1` for a single-computer setup, leave **Port** at `5050`, and click **Start**. The server shows **Listening**.
2. Launch `.\PharmaCore\bin\Release\PharmaCore.exe` and sign in. In **Medicines**, find the **Medicine ID** for the stock row you want to query.
3. Open **Branch stock** in the sidebar. Enter the same server address and port, click **Connect**, enter the **Medicine ID**, and click **Get stock**. The history displays the quantity read from SQL, or a message if the ID does not exist. You can send another query over the same connection.
4. To use two branch clients, launch a second instance of `PharmaCore.exe`, sign in, and connect it to the same server. Both sessions appear in **Connected clients**. **Disconnect** closes one branch session. **Stop** on the server closes all active sessions and releases the port.

For computers on the same LAN, bind the server to its local network IP and enter that IP on each client. Use the same TCP port on both sides and allow inbound connections to it on the server's private-network firewall. Configure each pharmacy application to reach the same SQL database for sign-in and its other pharmacy screens.

### Broadcast a stock announcement

With at least one branch connected, enter a message in **Stock announcement** on the server and click **Broadcast**. Each currently connected branch sees **Stock announcement:** followed by the message in its history, even while idle. Clients can continue using **Get stock** on the same connection. The server log records how many connections were successfully written to. Branches that connect later receive future announcements.

## Background reports and network operations

**Reports** reads sales and expiry data asynchronously. A background task calculates the daily sales totals. The progress bar shows activity during the SQL reads and a percentage as sales rows are processed. **Cancel** stops the current operation and **Refresh** starts a new one. The screen updates its tables and chart on the WinForms UI thread.

**Branch stock** exchanges length-prefixed UTF-8 messages over TCP. Each connected branch has an independent receive loop and sends inventory requests to the server. The server queries stock by ID, replies to the requesting branch, and protects the active-client collection with a lock. A dedicated worker writes timestamped activity logs to `%LOCALAPPDATA%\PharmaCore\Logs`.
