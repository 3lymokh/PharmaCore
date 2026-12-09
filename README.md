# PharmaCore

PharmaCore is a Pharmacy Management System built with C# and .NET Framework 4.7.2 Windows Forms. It manages medicine inventory, sales, customers, suppliers, stock tracking, expiry dates and reports, with a SQL Server database. CS 312 course project.

**Team:** Group 16 (member names: fill in before submitting)

## Solution layout

| Project | Type | Purpose |
|---|---|---|
| `PharmaCore` | Windows Forms app | Main pharmacy application (login, dashboard, medicines, sales, customers, suppliers, reports, settings) and the TCP stock client form (`StockClientForm.cs`) |
| `PharmaCore.Server` | Windows Forms app | TCP stock server (`ServerForm.cs`, `StockServer.cs`) |
| `PharmaCore.Protocol` | Class library | Shared message framing (`Wire.cs`) used by both client and server |

Solution file: `PharmaCore.slnx`.

## Requirements

- Windows with Visual Studio [TODO: confirm version; the `.slnx` format needs Visual Studio 2022 17.13 or newer]
- .NET Framework 4.7.2 developer pack
- SQL Server Express with instance `.\SQLEXPRESS`, and `sqlcmd`
- NuGet packages are included in the `packages` folder (Visual Studio can also restore them)

## Database setup

The database name is `PharmaCoreLab`. From the repository root:

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -b -i ".\database\Setup.sql"
```

This creates the database and tables. For an existing PharmaCoreLab installation, add the accounts table with:

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -b -i ".\database\UpgradeAccounts.sql"
```

Both applications read the connection string named `Pharma` from their `App.config` (`Server=.\SQLEXPRESS;Database=PharmaCoreLab;Integrated Security=True`). Change it there if your SQL Server instance has a different name.

Default application login: user `admin`, password `1234`. Passwords are stored as salted PBKDF2 hashes in the `AppUsers` table. Change the password in Settings.

## Build and run

1. Open `PharmaCore.slnx` in Visual Studio.
2. Build the solution (Build > Rebuild Solution).
3. Run the database setup above.
4. Start the main app: set `PharmaCore` as startup project and press F5, then log in.

## Network module: start the server

1. Run `PharmaCore.Server` (right-click the project > Debug > Start New Instance, or run its exe from `PharmaCore.Server\bin\Debug`).
2. Leave "Bind address" as `127.0.0.1` and "Port" as `5050` (defaults), or enter your own.
3. Click **Start**. The status shows "Listening" and the log shows the endpoint. Click **Stop** to stop the server.
4. The server must be able to reach the database (same `Pharma` connection string).

## Network module: connect the client

1. Open the main app, log in, and click **Branch stock** in the sidebar.
2. In the client form (`StockClientForm`), enter the server address (default `127.0.0.1`) and port (default `5050`).
3. Click **Connect**. The history list shows "Connected".
4. Enter a medicine ID and click **Get stock**. The Medicine ID column is visible in the Medicines grid. The server replies with the quantity from the `Medicines` table, or says the medicine was not found.
5. Click **Disconnect** when finished.

The client is opened from the main app: log in, then click **Branch stock** in the dashboard sidebar. The client opens inside the dashboard, and closing it (or closing the dashboard) disconnects it and stops its receive loop.

## IP address and port configuration

- Same computer: server address `127.0.0.1` (loopback), port `5050`.
- Different computers on the same network: start the server with the bind address set to the server PC's LAN IP (it must be an IP address, not a host name), enter that IP in the client, and allow the port through Windows Firewall.
- Port must be 1 to 65535 and the same on both sides. If the port is in use, the server shows an error in its log.

## Multithreading and asynchronous features

- **Reports** (`ReportsForm`, `ReportService`): the report is built with `async`/`await` and `Task.Run`, so the window stays responsive.
- A **ProgressBar** and status label show real progress and states (Ready, Reading database, Processing n%, Completed, Cancelled, Failed).
- A **Cancel** button uses `CancellationTokenSource`/`CancellationToken`; the report can be started again afterwards.
- UI updates from background work use `Progress<T>` (thread-safe).
- Server audit log (`AuditLog.cs`): a background thread writes the server log to a file in `%LocalAppData%\PharmaCore\Logs`.
- Errors in background work are caught and shown in the status label.

## Network features

- TCP client/server using `TcpListener`, `TcpClient`, `NetworkStream` and async methods (`AcceptTcpClientAsync`, `ConnectAsync`, `ReadAsync`, `WriteAsync`).
- Messages are UTF-8 text with a 4-byte length prefix (`PharmaCore.Protocol/Wire.cs`).
- Protocol: client sends `STOCK|<medicineId>`; server replies `QTY|<id>|<quantity>`, `MISSING|<id>`, or `ERR|...`.
- The server handles several clients at the same time, each in its own task. The connected-clients list is protected with `lock` and each connection has a write lock.
- The server shows connected clients and an activity log (Listening, Connected, Received, Sent, Disconnected, Server stopped, errors).
- Input validation (address, port, medicine ID), button states by connection state, and clean disconnect/shutdown.
- [TODO: add broadcast/alert feature here only if the team implements it. It does not exist in the code today.]

## Unverified (could not check from the code alone)

- Whether the solution builds and runs in Visual Studio.
- Exact Visual Studio version needed for `.slnx`.
- Member names for the Team line.
