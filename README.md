# EduQuiz - a quiz system with a SQL Server database

CS312 Modern Development Tools - project #87 (C# Windows Forms, .NET Framework 4.8).
This version of the project is the **ADO.NET \& Complete Database-Driven Application** assignment:
all the data (users, subjects, quizzes, questions, enrollments, results) lives in a real
SQL Server database called `EduQuizDB` and is read and written with ADO.NET.

## 1\. What you need

|Tool|Notes|
|-|-|
|Windows 10 / 11||
|Visual Studio 2022|workloads: ".NET desktop development" and "Data storage and processing" (this one gives SQL Server LocalDB and SQL Server Object Explorer)|
|SQL Server LocalDB|the server used is `(localdb)\\MSSQLLocalDB`|
|Internet (first build only)|NuGet downloads the package `Microsoft.Data.SqlClient`|

## 2\. Setup in 4 steps

**Tip:** clone the repository into a SHORT folder such as `C:\\dev\\EduQuiz`.
A long path makes the NuGet restore fail (Windows 260-character limit).

1. **Clone** the repository and open `QuizSystem.sln` in Visual Studio.
2. **Create the database.**

   * Menu **View -> SQL Server Object Explorer**.
   * Expand **SQL Server -> (localdb)\\MSSQLLocalDB**.
   * Right-click the server -> **New Query...**
   * Open `Database\\EduQuizDB.sql`, copy ALL of it into the query window and press **Execute**.
   * Refresh **Databases**: `EduQuizDB` appears with 7 tables.
The script can be run again at any time: it rebuilds the tables and restores the sample data.
3. **Check the connection string** in `App.config` (it is already there):

```xml
   <connectionStrings>
     <add name="EduQuizDB"
          connectionString="Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=EduQuizDB;Integrated Security=True;TrustServerCertificate=True"
          providerName="Microsoft.Data.SqlClient" />
   </connectionStrings>
   ```

   If you use another SQL Server, change only `Data Source`.

4. **Build and run:** right-click the solution -> **Restore NuGet Packages**, then press **F5**.
The left side of the login screen shows `Database connected | 8 users` when everything works.

## 3\. Demo accounts (the password is `1234` for all of them)

|Role|Username|
|-|-|
|Admin|`admin`|
|Teacher|`teacher`, `teacher2`|
|Student|`ahmed`, `sara`, `omar`, `mona`, `youssef`|

## 4\. The database (`Database\\EduQuizDB.sql`)

|Table|Primary key|Foreign keys / rules|
|-|-|-|
|`Users`|`Username`|`Email` UNIQUE, `Role` in (Admin, Teacher, Student), `LastLoginAt` can be NULL|
|`Subjects`|`SubjectName`||
|`TeacherSubjects`|(`TeacherUsername`, `SubjectName`)|-> `Users`, -> `Subjects`|
|`Enrollments`|(`StudentUsername`, `SubjectName`)|-> `Users`; (`TeacherUsername`, `SubjectName`) -> `TeacherSubjects`|
|`Quizzes`|(`TeacherUsername`, `SubjectName`)|-> `TeacherSubjects`, CHECK on counts, duration and pass mark|
|`Questions`|`QuestionID` (IDENTITY)|(`OwnerUsername`, `SubjectName`) -> `TeacherSubjects`|
|`Results`|`ResultID` (IDENTITY)|student and teacher -> `Users`, CHECK on score and total|

## 5\. Where each requirement is in the code

|Requirement|Where|
|-|-|
|Connection, `using`, connection errors|`Db.cs` (`CreateConnection`, `TestConnection`, `FriendlyMessage`)|
|`SELECT` + `ExecuteReader`, `IsDBNull`|`AppData.Users.cs` (`FindUser`, `GetByRole`), `AppData.Questions.cs`|
|`ExecuteScalar` (COUNT, AVG) and NULL|`AppData.Results.cs` (`CountResults`, `AverageResultPercent`), `AppData.Quizzes.cs`|
|Insert, update, delete (`ExecuteNonQuery`)|`AppData.Questions.cs` (`AddQuestion`, `UpdateQuestion`, `DeleteQuestion`), `AppData.Quizzes.cs`, `AppData.Enrollments.cs`, `AppData.Results.cs`|
|Parameterized SQL|every query: `@parameters` with `SqlDbType` and size (no text is glued into SQL); `LIKE` patterns are escaped by `LikePattern`|
|Search and filter in SQL|`SearchQuestions`, `SearchResults`, `CreateUserAdapter` (`WHERE ... LIKE @pattern`, role, subject, passed/failed)|
|`SqlDataAdapter`, `DataSet`, `DataTable`|`ManageUsersForm.cs`, `AppData.Users.cs` (`CreateUserAdapter`), `AppData.Reports.cs` (`GetReport`)|
|Data binding, `BindingSource`|`ManageUsersForm.cs` (grid and text boxes bound to the same `BindingSource`)|
|`DataGridView`, select -> edit -> save -> refresh|`ManageUsersForm.cs` (admin: **Manage users**), `ReportForm.cs`|
|Input validation|`ManageUsersForm.Problem`, `SignUpForm.cs`, `QuestionForm.cs`, `QuizSetupForm.cs`|
|`SqlException` handling|every screen catches `SqlException` and shows `Db.FriendlyMessage` (duplicate key 2627/2601, foreign key 547, login/connection errors)|
|Transactions (Begin / Commit / Rollback)|`AppData.Transactions.cs` (`RunInTransaction`, `RunTransactionDemo`), used by sign-up, add / remove subject and delete user|
|Reports / statistics|dashboard cards (`MainForm.cs`), `AppData.Reports.cs` + `ReportForm.cs` (GROUP BY, HAVING, LEFT JOIN)|

### Transactions in one minute

* **Sign-up of a teacher** inserts the user and every subject he or she teaches in ONE transaction. If one insert fails, nothing is saved.
* **Remove a subject** deletes questions, enrollments, quiz and the link in ONE transaction.
* **Delete a user** (admin) deletes the results, enrollments, questions, quizzes and subject links of that user, then the user, in ONE transaction. Admin accounts are refused (Rollback).
* **Transaction demo** button (Manage users screen) runs a visible Commit and a visible Rollback and prints a report.

## 6\. Testing checklist

Run the app, do each test, then tick the box. (Admin = `admin`, Teacher = `teacher`, Student = `ahmed`.)

|#|Item|How to test|Expected result|Done|
|-|-|-|-|-|
|1|Database created / opened|Run `Database\\EduQuizDB.sql`, expand `EduQuizDB` in SQL Server Object Explorer|7 tables with sample data|\[x]|
|2|Connects|Start the app|Login screen shows `Database connected \| 8 users`|\[x]|
|3|Data loads|Sign in as `admin`|Dashboard shows 2 teachers, 5 students, 5 questions, 5 attempts and 63.3% average (right after running the script)|\[x]|
|4|Insert|Sign up a new student; as `teacher` add a question|The account can sign in; the question appears in the list with a new ID|\[x]|
|5|Update|Admin -> **Manage users** -> change a full name -> **Save changes**|Green message; the grid shows the new name|\[x]|
|6|Delete|Admin -> **Manage users** -> select a student -> **Delete user** -> Yes; as `teacher` delete a question|The row disappears from the grid / list|\[x]|
|7|Search|**Manage users**: type part of a name; **Results**: type a student name; **Questions**: type a word|Only the matching rows remain|\[x]|
|8|Filter|**Manage users**: role dropdown; **Results**: Passed / Failed and subject|Only the matching rows remain|\[x]|
|9|Parameterized SQL|In a search box type `' OR 1=1 --` and then `%`|No row for the first; no error; `%` matches only a real `%`|\[x]|
|10|Invalid input rejected|**Manage users**: name `ab` or email `abc`; sign up with an existing email|A clear message; nothing is saved|\[x]|
|11|DataGridView correct|**Manage users**|Columns Username, Full name, Email, Role, Created, Last login; "never" for a user who never signed in|\[x]|
|12|Refresh after CRUD|Save, delete, then click **Refresh**|The grid always shows what is in the database|\[x]|
|13|DB errors handled|Sign up with a username that already exists|A friendly message, the app does not crash|\[x]|
|14|Transaction Commit|**Manage users** -> **Transaction demo**|Part 1 ends with `COMMIT` and 2 users; query `SELECT \* FROM dbo.Users WHERE Username LIKE 'demo\[\_]%'` shows both|\[x]|
|15|Transaction Rollback|Same demo, part 2|`SQL error 2627`, `ROLLBACK`, 0 `demo\_rollback` users in the table|\[x]|
|16|Reports from DB|Results -> **Reports**|Per subject / per student / per teacher tables calculated by SQL Server (with the sample data: C# 3 attempts, 88.9%; Networking 2 attempts, 25.0%)|\[x]|
|17|Data persists after closing and reopening|Make a change, close the app completely, start it again|The change is still there|\[x]|

## 7\. Troubleshooting

|Problem|Fix|
|-|-|
|`Database connected` is replaced by a red message|Run `Database\\EduQuizDB.sql` (step 2). Make sure the **Data storage and processing** workload is installed.|
|`Cannot open database "EduQuizDB"`|The database does not exist yet: run the script.|
|NuGet restore fails with a "path too long" error|Move the repository to a short folder such as `C:\\dev\\EduQuiz`.|
|`A connection was successfully established ... certificate chain`|Keep `TrustServerCertificate=True` in the connection string.|
|Demo data was changed and you want it back|Run `Database\\EduQuizDB.sql` again.|




## 8. Multithreading, asynchronous programming and the Live Hub (network)

CS312 assignment 3: **Multithreading, Asynchronous Programming & Network Application Development**.
Everything from the earlier assignments still works. The new parts are optional: if the server is not running,
EduQuiz behaves exactly as before.

### What was added

| Part | What it does | Who uses it |
|-|-|-|
| **Import results** (Results screen, `Import` button) | Imports quiz attempts from a CSV file in a background task, with a progress bar, status text, a Cancel button and a list of skipped lines | Admin (any teacher), Teacher (only his or her own lines) |
| **Lock on shared state** | `AppData.nameCache` is protected by a `lock`; the server's client list uses a `lock` as well | all |
| **EduQuizServer** (new program) | The *Live Hub*: a TCP server with a window (Start/Stop, port, client list, log, announcements) | whoever runs the demo |
| **Live hub** (button in every dashboard) | A TCP client window: Connect/Disconnect, status, test messages, list of messages | Admin, Teacher, Student |
| **Live quiz notices** | A teacher opens/closes a quiz: enrolled students are told and their dashboard refreshes. A student finishes a quiz: that quiz's teacher and the admins are told and their screens refresh | all |

### Projects in the solution

| Project | Type | Purpose |
|-|-|-|
| `QuizSystem` | Windows Forms app | the EduQuiz application (client side) |
| `EduQuizNet` | class library | shared by both programs: message format, framing of the byte stream, friendly network errors |
| `EduQuizServer` | Windows Forms app | the Live Hub server |

### Build and run (step by step)

1. **Database:** nothing new. Create it once with `Database\EduQuizDB.sql` as described in section 2.
2. Open `QuizSystem.sln` in Visual Studio 2022 and choose **Build -> Rebuild Solution** (needs internet the first time for NuGet). Expect `3 succeeded, 0 failed`.
3. **Start the server:** run `EduQuizServer\bin\Debug\net48\EduQuizServer.exe` (or right-click the project, *Set as Startup Project*, Ctrl+F5). The default **port is 5050** on `127.0.0.1`. Click **Start server**. The status shows `Running - listening on 127.0.0.1:5050`.
4. **Start one or more clients:** run `bin\Debug\QuizSystem.exe` as many times as you like (for example three windows: `admin`, `teacher`, `ahmed`; password `1234`).
5. In each program click **Live hub** in the sidebar, keep `127.0.0.1` and `5050`, and click **Connect**. The status turns to `Connected` and the server list shows the user.
6. To use two computers: tick **Allow other computers (LAN)** in the server, allow it in Windows Firewall, and type the server computer's IP address in the client's *Server* box. The port is the same on both sides.

If the port is already used, the server says so and you can type another port; type the same port in the clients.

### The import (requirements 1 to 8)

File format (one attempt per line, header optional): `student,teacher,subject,score,total,passPercent,takenAt`, for example `ahmed,teacher,C#,8,10,50,2025-03-14 09:30`.

1. Log in as `admin`, open **Results**, click **Import**, **Browse...** and choose `Database\SampleResults.csv` (4,000 good lines and 5 deliberately bad ones).
2. Click **Start import**. The status goes `Processing`, `In Progress` (line x of y, percent), then `Completed - 4000 results imported, 5 lines skipped`. The window can be moved and other buttons used while it runs.
3. Click **Cancel** during a run: the status says `Cancelled - nothing from this run was saved`; the table is unchanged (one transaction) and Start works again.
4. A missing student, a score larger than the total, a wrong date, a wrong field count, or a line of another teacher is skipped and listed with its line number. A database or file error shows `Failed - ...`.
5. To remove the imported data run `Database\CleanupImportedResults.sql` (it deletes the rows dated before 2026; the original sample results are dated today).

### The Live Hub protocol (requirements 9 to 25)

One message is one line of UTF-8 text ending with a newline; fields are separated by `|`.

| Client sends | Server answers / does |
|-|-|
| `HELLO\|username\|role\|full name` | `WELCOME\|number online` |
| `PING\|text` / `ECHO\|text` / `WHO` | `PONG\|text\|time` / `ECHO\|text` / `ONLINE\|count\|names` |
| `QUIZ_OPENED\|teacher\|subject`, `QUIZ_CLOSED\|...` (teachers) | forwarded to every student, `ACK\|command\|how many` to the sender |
| `RESULT_SUBMITTED\|student\|teacher\|subject\|score\|total` (students) | forwarded to that teacher and the admins only |
| `ANNOUNCE\|text` (admins; the server window can also announce) | sent to everyone |
| `BYE` | `ACK\|BYE`, then the connection is closed |
| anything wrong | `ERR\|command\|reason` and the server keeps running |

The server never touches the database. Each EduQuiz program still reads and writes the database itself; the hub only says "something changed, look again".

### Where each requirement is in the code

| # | Requirement | Where |
|-|-|-|
| 1 | Multithreading, background work | `ImportResultsForm.btnStart_Click` runs `AppData.ImportResults` with `Task.Run`; the server runs the accept loop and one receive loop per client with `Task.Run` (`HubServer`). No manual `Thread` is used: Tasks run on the thread pool |
| 2 | Asynchronous programming | `async`/`await` in `ImportResultsForm`, `LiveClient`, `HubServer`, `ServerForm`, `LiveConnectionForm` |
| 3 | Responsive GUI | the import and all network work run off the UI thread |
| 4 | Thread-safe GUI updates | `UiThread.Post` (`InvokeRequired` + `BeginInvoke`) in `QuizSystem` and in `EduQuizServer`; `Progress<T>` for the import |
| 5 | Progress reporting | `Progress<ImportProgress>`, `ProgressBar`, percent and status text; the numbers are real lines processed |
| 6 | Cancellation | `CancellationTokenSource` in `ImportResultsForm` (new one per run, disposed in `finally`), `ThrowIfCancellationRequested` in `AppData.ImportResults`; also in the server and the client loops |
| 7 | Synchronization | `lock (nameCacheLock)` in `AppData.Users.cs`; `lock (sessionsLock)` and a per-client `SemaphoreSlim` write gate in `HubServer` / `ClientSession` |
| 8 | Exceptions in async code | `try/catch/finally` in `btnStart_Click` (cancel, `SqlException`, `IOException`, general) and in every network loop |
| 9 | Client/server architecture | `EduQuizServer` (server) and `LiveClient` in `QuizSystem` (client) |
| 10 | TCP/IP | `TcpListener` / `TcpClient`, IP `127.0.0.1` (or any with LAN mode), port 5050 |
| 11 | TCP server | `HubServer.Start`, `AcceptLoopAsync`, `StopAsync` |
| 12 | TCP client | `LiveClient.ConnectAsync` and `DisconnectAsync` |
| 13 | NetworkStream and data | UTF-8 text, `ReadAsync` / `WriteAsync`, `LineFramer` (puts message borders back into the byte stream) |
| 14 | Bidirectional | client requests get replies; the server also sends on its own (notices, announcements, shutdown) |
| 15 | Continuous communication | receive loops run until disconnect (`HandleClientAsync`, `LiveClient.ReceiveLoopAsync`) |
| 16 | Async network | `AcceptTcpClientAsync`, `ConnectAsync`, `ReadAsync`, `WriteAsync` |
| 17 | Multi-client | one `ClientSession` and one receive loop per connected client |
| 18 | Client synchronization | the client list is copied under the lock and the sending happens outside it (`Snapshot`, `BroadcastAsync`) |
| 19 | Echo and broadcast | `ECHO`; quiz notices to students; results to the teacher and admins; announcements to everyone |
| 20 | GUI network app | `ServerForm` and `LiveConnectionForm` |
| 21 | Thread-safe network GUI | all network callbacks go through `UiThread.Post` |
| 22 | Status and logging | status labels, time-stamped server log, message list in the client window |
| 23 | Cancellation and shutdown | **Stop server** sends `SERVER_STOPPING` and closes everything; clients send `BYE`; **Disconnect selected**; closing the dashboard or logging out disconnects |
| 24 | Network input validation | `Protocol.IsValidUsername`, `Protocol.NormalizeRole`, `Message.Parse`, maximum line length 4096 bytes, port and address checks, score checks, role checks |
| 25 | Network exception handling | `NetErrors.FriendlyMessage`; `SocketException`, `IOException`, `ObjectDisposedException`, cancellation; one bad client never stops the server |

### Testing checklist (all done on the author's machine)

| Test | Result |
|-|-|
| Import `SampleResults.csv` (about 2 seconds) | 4000 imported, 5 skipped |
| Cancel during the import, then Start again | nothing saved by the cancelled run, Start works again |
| Three clients connected, teacher closes/opens a quiz | the student sees a notice and the dashboard refreshes |
| Student finishes a quiz | teacher and admin see the result notice |
| Stop the server with clients attached | every client shows `The server is stopping.` |
| Start the server again on the same port | clients connect again at once |
| Connect to a wrong port / `abc` as port / `bad host!` as address | clear messages, no crash |
| Second server on port 5050 | `This port is already used by another program.` |
| Disconnect selected / log out / close a client | the server log and list update, the others stay connected |

### Limits

* The hub does not authenticate: it trusts the username and role a client announces. This is acceptable for a course demo.
* The hub keeps nothing: the database remains the single source of truth.
* By default only the same computer can connect (`127.0.0.1`).
