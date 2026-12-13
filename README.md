# PharmaCore

PharmaCore is a Pharmacy Management System built with C# and .NET Framework 4.7.2 Windows Forms. It manages medicine inventory, sales, customers, suppliers, stock tracking, expiry dates and reports in a SQL Server database, and it includes a TCP stock server that branch stock screens connect to.

**Course:** CS312 - Modern Development Tools
**Team:** Group 16

---

## A. Problem Definition & Requirements

### Project Name
**PharmaCore** - Pharmacy Management System.

### Project Description
A Windows Forms desktop application for running a pharmacy: staff sign in, keep a medicine catalogue with prices, quantities and expiry dates, sell medicines through a cart that records each sale, manage customers and suppliers, read sales and expiry reports with a chart, and connect a branch stock screen to a pharmacy server over TCP to ask for the current quantity of a medicine.

### Problem Definition
Pharmacies that track stock, prices and expiry dates on paper or in separate spreadsheets run into three problems: quantities go stale because sales are not subtracted from stock in the same place, expired medicines stay on the shelf because nothing lists them by expiry date, and a stock room or second counter has no way to ask the main system what quantity is really available. PharmaCore keeps medicines, sales and quantities in one SQL Server database, writes each sale and its stock decrease in one transaction, lists expiring medicines before they expire, and answers branch stock questions over the network from the same database.

### Project Objectives
1. Keep one record of medicines, customers, suppliers and sales in SQL Server.
2. Record a sale and its line items in a single database transaction, and decrease stock in the same transaction.
3. Show stock levels and expiring medicines so staff restock and remove expired items in time.
4. Present sales figures as totals, tables and a bar chart drawn with GDI+.
5. Serve branch stock requests over TCP, with input validation and a clean connect and disconnect.
6. Keep the user interface responsive while database reads, report aggregation and network calls are running.
7. Fail safely and visibly: parameterized SQL, transactions around multi-row writes, validation before writing, and clear messages when the database or the network is unavailable.

### Target Users & Main Actors
| Actor | Role |
| --- | --- |
| Pharmacist / pharmacy staff | Signs in, manages medicines, sells medicines, manages customers and suppliers, reads reports. |
| Pharmacy owner / manager | Reads sales, stock and expiry reports; changes the account password in Settings. |
| Server operator | Starts the TCP stock server, chooses its bind address and port, reads the activity log. |
| Branch stock user | Opens **Branch stock** in the application, connects to the server, and asks for the quantity of a medicine by ID. |
| Database administrator | Creates the `PharmaCoreLab` database and runs the accounts upgrade script. |

### Main Functional Requirements
1. **Sign in** with a username and password stored as a salted PBKDF2 hash in `AppUsers`; wrong credentials are refused.
2. **Change password** from Settings with current-password confirmation.
3. **Medicines**: list, search by name, add, edit and delete medicines with price, quantity, expiry date and supplier; low-stock filtering.
4. **Sales**: add medicines to a cart, remove lines, check out; the sale, its line items and the stock decrease commit together.
5. **Customers**: list, search, add, edit and delete customers with name and phone.
6. **Suppliers**: list, add, edit and delete suppliers with name, phone and company.
7. **Reports**: total sales, today's sales, inventory and expiring medicines in tables plus a sales bar chart; progress, cancel and refresh.
8. **Branch stock over TCP**: connect to a server address and port, request a medicine by ID, and show the quantity, a "not found" reply, or an error.
9. **Server**: accept several branch connections at once, answer stock requests from the database, and write an activity log.
10. **Audit log**: timestamped log files under `%LocalAppData%\PharmaCore\Logs`.

---

## B. Technical Documentation

### Repository Contents
```
PharmaCore.slnx               Visual Studio solution (three projects)
PharmaCore/                   Windows Forms desktop application
PharmaCore.Server/            Windows Forms server: TCP stock server and its log
PharmaCore.Protocol/          Shared library: TCP message framing (Wire.cs)
database/Setup.sql            Creates the database, tables and seed data
database/UpgradeAccounts.sql  Adds the AppUsers account table to an existing database
packages/                     Committed NuGet packages
```

| Project | Type | Target framework |
| --- | --- | --- |
| `PharmaCore` | Windows Forms application (`WinExe`) | .NET Framework 4.7.2 |
| `PharmaCore.Server` | Windows Forms application (`WinExe`) | .NET Framework 4.7.2 |
| `PharmaCore.Protocol` | Class library | .NET Framework 4.7.2 |

### Main Project Modules & Features
| Module | File(s) | What it does |
| --- | --- | --- |
| Login | `PharmaCore/LoginForm.cs` | Username and password sign-in against the `AppUsers` table. |
| Dashboard | `PharmaCore/DashboardForm.cs`, `DashboardForm.Navigation.cs` | Shell window with the navigation rail, overview statistics and every screen. |
| Medicines | `PharmaCore/MedicinesForm.cs`, `AddMedicineForm.cs` | Medicine grid, search, add, edit, delete, low-stock filter, supplier picker. |
| Sales | `PharmaCore/SalesForm.cs` | Medicine picker, cart, quantity checks, checkout. |
| Customers | `PharmaCore/CustomersForm.cs` | Customer grid and CRUD with name and phone. |
| Suppliers | `PharmaCore/SuppliersForm.cs` | Supplier grid and CRUD with name, phone and company. |
| Reports | `PharmaCore/ReportsForm.cs`, `ReportsForm.Work.cs`, `ReportService.cs` | Asynchronous report loading, totals, tables, sales bar chart, progress, cancel, refresh. |
| Settings | `PharmaCore/SettingsForm.cs` | Password change with confirmation. |
| Branch stock | `PharmaCore/StockClientForm.cs` | TCP client: connect, request stock by medicine ID, show replies and broadcasts. |
| Data access | `PharmaCore/Db.cs`, `Accounts.cs`, `Checkout.cs`, `Stock.cs`, `Models.cs` | Parameterized ADO.NET queries, account hashing, the sale transaction, stock lookup. |
| Server window | `PharmaCore.Server/ServerForm.cs` | Bind address and port, Start and Stop, connected clients, activity log. |
| TCP stock server | `PharmaCore.Server/StockServer.cs`, `StockQuery.cs`, `PharmaCore.Protocol/Wire.cs` | Listener, per-connection sessions, stock queries, message framing. |
| Audit log | `PharmaCore.Server/AuditLog.cs` | Background log writer. |
| Custom controls | `PharmaCore/SalesBarChart.cs`, `NavIconBox.cs`, `StatIconBox.cs`, `PageLayout.cs` | Owner-drawn chart and icon controls, shared page layout. |

### Technologies Used
- **C# on .NET Framework 4.7.2**, old-style `.csproj` projects with `packages.config`.
- **Windows Forms** for the whole user interface, including controls that draw themselves.
- **GDI+** (`System.Drawing`, `Graphics`, `GraphicsPath`, `OnPaint`) for the sales bar chart and the icon and card controls.
- **ADO.NET**: `Microsoft.Data.SqlClient` in the application (`Db.cs`), `System.Data.SqlClient` in the server; `SqlConnection`, `SqlCommand`, `SqlParameter`, `DataTable`, `SqlTransaction`.
- **SQL Server Express** (`.\SQLEXPRESS`) with the `PharmaCoreLab` database.
- **TCP sockets**: `TcpListener`, `TcpClient`, `NetworkStream` for the branch stock protocol.
- **Task-based asynchronous programming**: `async`/`await`, `Task`, `TaskCompletionSource`, `CancellationToken`, `SemaphoreSlim`, `Progress<T>`, `BlockingCollection`.
- **Data binding**: `DataGridView.DataSource` and `ComboBox.DataSource` bound to `DataTable` results and in-memory lists.

### Build & Run Instructions
1. Install **Visual Studio 2022** with the **.NET desktop development** workload and the **.NET Framework 4.7.2 developer pack**. The solution file is `PharmaCore.slnx`, the XML solution format, so it needs a recent Visual Studio 2022 update (17.14 or later).
2. Install **SQL Server Express** with the instance `.\SQLEXPRESS`, and the `sqlcmd` command-line tool.
3. Open `PharmaCore.slnx` and run **Build -> Rebuild Solution**. All three projects build together.
4. Set up the database (next section).
5. Set `PharmaCore` as the startup project and press F5, then sign in.
6. Start the server project separately when you need the branch stock feature (see below).

Because these are .NET Framework projects, `dotnet build` is not the right tool for this solution; build it in Visual Studio or with `msbuild`.

### Database Setup Instructions
Run these from the repository root:

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -b -i ".\database\Setup.sql"
```

This creates the database `PharmaCoreLab` and the tables `Suppliers`, `Customers`, `Medicines`, `Sales` and `SaleItems`, with a `rowversion` column on `Medicines` for optimistic concurrency.

For an existing `PharmaCoreLab` installation, add the accounts table with:

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -b -i ".\database\UpgradeAccounts.sql"
```

`UpgradeAccounts.sql` creates `AppUsers` and seeds the first account.

Both applications read the connection string named `Pharma` from their own `App.config`:

```xml
<add name="Pharma" providerName="Microsoft.Data.SqlClient"
     connectionString="Server=.\SQLEXPRESS; Database=PharmaCoreLab; Integrated Security=True; Encrypt=True; TrustServerCertificate=True; Connect Timeout=5" />
```

The server's `App.config` uses `providerName="System.Data.SqlClient"` for the same database. Change the instance name there if your SQL Server instance is different. Integrated Security means the Windows account running each application needs access to `PharmaCoreLab`.

Default application login: user **admin**, password **1234**. Passwords are stored as salted PBKDF2 hashes in `AppUsers`. Change the password from **Settings** after the first sign-in.

### Server Startup Instructions
1. Set up the database first; the server reads stock from it.
2. Build the solution, then run the **PharmaCore.Server** project (right-click the project > Debug > Start New Instance).
3. Leave **Bind address** as `127.0.0.1` and **Port** as `5050`, or enter your own. The bind address must be an IP address, not a host name.
4. Click **Start**. The status shows **Listening** and the log shows the endpoint.
5. Leave the server running while branch clients are connected. Click **Stop** to shut it down; connected clients are closed cleanly.

### Client Connection Instructions
1. Start the server (above).
2. Run **PharmaCore** and sign in.
3. Click **Branch stock** in the dashboard sidebar. The form opens inside the dashboard.
4. Enter the server address (`127.0.0.1` by default) and port (`5050` by default) and click **Connect**. The history shows **Connected**.
5. Enter a medicine ID and click **Get stock**. The ID column is visible in the Medicines grid. The server replies with the quantity from the `Medicines` table, or says the medicine was not found.
6. Click **Disconnect** when finished. Closing the form or the dashboard disconnects it and stops its receive loop.

### Required IP Address & Port Configuration
| Setting | Default | Where | Meaning |
| --- | --- | --- | --- |
| Bind address | `127.0.0.1` | Server window | Address the stock server listens on. Must be an IP address. |
| Port | `5050` | Server window | TCP port of the stock server. Range 1-65535, the same on both sides. |
| Server address | `127.0.0.1` | Branch stock form | Address the client connects to. |
| Port | `5050` | Branch stock form | Must match the server port. |

- On one computer, the defaults work as they are.
- For another computer on the same network, start the server with its LAN IP as the bind address, enter that IP in the client, and allow port 5050 through Windows Firewall on the server machine.
- If the port is already in use, the server reports it in the activity log and does not start listening.
- The database connection is not a network port between the two applications: each process connects to SQL Server with its own `App.config` connection string.

### Multithreading & Asynchronous Programming Features
- **Asynchronous reports.** `ReportService.BuildAsync` reads the report tables with `await` and runs the sales aggregation with `Task.Run`, so the window stays responsive while SQL reads run.
- **Progress reporting.** A `Progress<T>` callback reports the current state and a percentage (Ready, Reading database, Processing n%, Completed, Cancelled, Failed); the progress bar and status label update on the UI thread.
- **Cancellation.** Every report load takes a `CancellationToken` from a `CancellationTokenSource`. **Cancel** stops the current load, and **Refresh** starts a new one.
- **Asynchronous TCP client.** `StockClientForm` connects with `ConnectAsync`, receives with `Wire.ReceiveAsync` and writes through a `SemaphoreSlim` gate, using `async`/`await` and cancellation tokens instead of blocking the UI thread. The connect has a 5-second timeout, and disconnect is bounded with a 2 to 3 second wait, so a dead server cannot freeze the window.
- **Asynchronous TCP server.** `StockServer` accepts clients with `AcceptTcpClientAsync` and gives every connection its own task, so one slow or disconnected branch does not block the others.
- **Parallel broadcast.** `StockServer.BroadcastAsync` writes the announcement to every connected client with `Task.WhenAll`, under a 3-second linked cancellation limit, and reports how many writes succeeded.
- **Synchronization.** The connected-client collection and the activity log are protected with `lock`; each connection has its own `SemaphoreSlim` write gate so two writes cannot interleave on one socket; `TaskCompletionSource` signals a session when it is done.
- **Producer/consumer logging.** `AuditLog` uses a `BlockingCollection<string>` with one dedicated background thread that writes timestamped log files under `%LocalAppData%\PharmaCore\Logs`, keeping disk I/O off the UI thread.

### Network Application Features
- **TCP client and server** on a configurable address and port (default `127.0.0.1:5050`).
- **Framing** (`PharmaCore.Protocol/Wire.cs`): every message is a 4-byte big-endian length prefix followed by UTF-8 bytes, with a hard limit of 4096 bytes per frame. Messages are not newline-delimited, so any text content is safe.
- **Request and reply protocol**: the client sends `STOCK|<medicineId>`; the server replies `QTY|<id>|<quantity>`, `MISSING|<id>`, `ERR|BAD_REQUEST` or `ERR|DB`.
- **Several clients at once**: each connection has its own receive loop and its own task; the connected-client list is shown in the server window and updated under a lock.
- **Broadcast**: the server can send a `MSG|<text>` frame to every connected client at the same time; a client shows it in its history as a server broadcast and can keep using **Get stock** on the same connection.
- **Activity log**: the server records Listening, Connected, Received, Sent, Disconnected, broadcast results, server stopped and errors, with timestamps, both in the window and in the log file.
- **Input validation and clean shutdown**: address and port are validated before connecting, the medicine ID must be a positive number, buttons enable and disable by connection state, and stopping the server or closing a client closes the sockets instead of leaving them open.

### Reliability, Validation & Error Handling
- The sale is written inside a `SqlTransaction` (`Checkout.cs`): sale header, line items and stock decrease commit together or roll back together.
- Every SQL statement uses parameters (`SqlParameter`), not string concatenation.
- Medicine edits and deletes carry the `rowversion` value, so a stale edit cannot silently overwrite a newer one.
- Input is validated before it is written: empty names, malformed phone numbers and non-numeric quantities are rejected with a message.
- Database, network and timeout failures are caught in named `catch` blocks and shown to the user, and server-side failures are written to the activity log instead of closing the server.

### Testing Checklist Before Submission
- [ ] Solution opens in Visual Studio and builds with no errors.
- [ ] `Setup.sql` creates `PharmaCoreLab`; `UpgradeAccounts.sql` adds `AppUsers`.
- [ ] Sign-in works with the seeded account; a wrong password is refused.
- [ ] Medicines: add, search, edit, delete, low-stock filter.
- [ ] Sale: add to cart, check out, stock decreases by the sold quantity.
- [ ] Customers and suppliers: add, edit, delete.
- [ ] Reports: load, progress, cancel, refresh, chart drawn.
- [ ] Server: starts listening, shows clients, logs activity.
- [ ] Branch stock: connect, request a medicine, see the quantity, disconnect.
- [ ] Broadcast: a connected branch receives the announcement.
- [ ] Log files appear under `%LocalAppData%\PharmaCore\Logs`.
