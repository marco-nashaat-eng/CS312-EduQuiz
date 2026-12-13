# EduQuiz - Client-Server Quiz System

CS312 Modern Development Tools - project #87 - Group 36
C# Windows Forms (.NET Framework 4.8), SQL Server LocalDB, ADO.NET, GDI+, multithreading and TCP networking.

**Contents:**
[A. Problem Definition & Requirements](#a-problem-definition--requirements) |
[B. Technical Documentation](#b-technical-documentation) |
[Setup](#3-setup-in-5-minutes) |
[Server and clients](#5-server-startup-and-client-connection) |
[Testing](#9-testing-checklist) |
[Troubleshooting](#10-troubleshooting)

---

# A. Problem Definition & Requirements

## 1. Project Name

**EduQuiz** - a role-based quiz system with a database, a live notification hub and a statistics module.

## 2. Project Description

EduQuiz is a Windows desktop application in which **teachers** create subjects, quizzes and questions,
**students** enroll in subjects and take timed quizzes, and **administrators** manage users and watch
statistics. All data is stored in a SQL Server database (`EduQuizDB`) and is read and written with ADO.NET.
A separate TCP program, the **Live Hub server** (`EduQuizServer`), lets several running copies of EduQuiz
exchange live notices (a quiz was opened, a student finished a quiz) at the same time.

## 3. Problem Definition

Quizzes in a course are often handled on paper or in spreadsheets. This makes them slow to prepare,
slow to correct and hard to analyse. Teachers do not see results immediately, students do not know when
a quiz becomes available, and nobody can easily answer questions such as "which subject has the lowest
average?". EduQuiz solves this with one application that stores everything in a database, grades
automatically, produces reports and charts, and notifies the people involved in real time.

## 4. Project Objectives

1. Let teachers build quizzes (subject, number of questions, duration, pass mark, shuffle) from a question bank.
2. Let students take timed quizzes only for the subjects they are enrolled in, with automatic grading.
3. Store users, subjects, quizzes, questions, enrollments and results permanently in SQL Server.
4. Give teachers and administrators searchable results, reports, statistics and charts.
5. Keep the interface responsive during long operations (importing thousands of results).
6. Notify teachers, students and administrators live through a TCP server when quizzes open, close or are finished.
7. Handle errors (database, file, network, invalid input) with clear messages instead of crashes.

## 5. Target Users & Main Actors

| Actor | What they do in EduQuiz |
|-|-|
| **Admin** | Sees dashboard cards and statistics, manages all users (**Manage users**), sees every result, runs reports and analytics, imports results, can announce messages through the Live Hub |
| **Teacher** | Manages own subjects, creates one quiz per subject, manages the question bank, opens or closes quizzes, sees the results of own students only, imports own results |
| **Student** | Creates an account, enrolls in a subject with a chosen teacher, takes an open quiz and gets the score at the end |
| **Live Hub server (system actor)** | Accepts TCP connections from all running EduQuiz programs and forwards notices between them |

Students and teachers create their own accounts with the **Create an account** link on the login screen;
the administrator account comes from the database script.

## 6. Main Functional Requirements

| # | Requirement |
|-|-|
| FR1 | Login with username and password; the role is detected from the account and opens the matching dashboard |
| FR2 | Create an account as a student or a teacher, with validation (username format, e-mail, password strength, confirmation) |
| FR3 | Teacher: add and remove subjects; create, edit, open and close one quiz per subject |
| FR4 | Teacher: add, edit, delete, search and filter questions (4 options, difficulty, correct answer) |
| FR5 | Student: enroll in a subject with one teacher, leave a subject, see quiz availability |
| FR6 | Student: take a quiz with a whole-quiz countdown timer; unanswered questions count as wrong; the result is saved |
| FR7 | Results screen: search, filter (passed / failed / subject), sort, statistics, export to a text file, analytics charts |
| FR8 | Admin: manage users in a grid (search, role filter, edit, delete) with data binding |
| FR9 | Reports computed by SQL (per subject, per student, per teacher) and dashboard statistics |
| FR10 | Import quiz attempts from a CSV file in the background, with progress, cancel and a list of skipped lines |
| FR11 | Live Hub: TCP server and clients; test messages, live quiz notices, result notices, announcements |
| FR12 | Reliable error handling: database, file and network errors and invalid input show a message and never crash the program |

---

# B. Technical Documentation

## 1. Main Project Modules & Features

| Module | What it contains | Main files |
|-|-|-|
| **Windows Forms GUI** | Login, account creation, three role dashboards, quiz screens, About; shared look (`Theme`), keyboard shortcuts, event handlers | `LoginForm`, `SignUpForm`, `MainForm`, `TeacherForm`, `StudentForm`, `QuizSetupForm`, `QuizInfoForm`, `QuizForm`, `AboutForm`, `Theme.cs` |
| **Custom controls (advanced GUI)** | Rounded buttons and panels, text boxes, chip selectors, KPI cards, sidebar buttons, answer cards, avatars | `ModernButton`, `ModernTextBox`, `RoundedPanel`, `ChipSelector`, `MultiChipSelector`, `KpiCard`, `SidebarButton`, `AnswerCard`, `AvatarPainter` |
| **GDI+ graphics** | Animated score chart, donut chart, quiz timer ring, photo editor canvas, chart saved as an image | `ScoreChart`, `DonutChart`, `AnalyticsForm`, `PhotoCanvas`, `PhotoEditorForm`, `QuizForm` |
| **OOP model and data layer** | Entity classes and one data-access class split over several files | `UserAccount`, `Question`, `Student`, `ClassroomModels`, `Person`, `AppData.*.cs` |
| **Database (ADO.NET)** | Connection helper, parameterized queries, readers, adapters, transactions | `Db.cs`, `AppData.Users / Questions / Quizzes / Enrollments / Results / Reports / Transactions.cs` |
| **Data binding and DataGridView** | **Manage users** grid and text boxes on one `BindingSource`; report grids | `ManageUsersForm`, `ReportForm` |
| **Reports and statistics** | `GROUP BY`, `HAVING`, `LEFT JOIN` reports; dashboard cards; charts | `AppData.Reports.cs`, `ReportForm`, `AdminStatsForm`, `AnalyticsForm`, `MainForm` |
| **Multithreading / async** | Background CSV import with progress and cancel; thread-safe UI helper; locks | `ImportResultsForm`, `AppData.Import.cs`, `UiThread.cs` |
| **TCP network** | Live Hub server, client, protocol library, live notices in the dashboards | `EduQuizServer/*`, `EduQuizNet/*`, `LiveClient`, `LiveLink`, `LiveConnectionForm` |
| **Setup and resources** | SQL script, sample CSV, cleanup script, connection string | `Database/EduQuizDB.sql`, `Database/SampleResults.csv`, `Database/CleanupImportedResults.sql`, `App.config` |

## 2. Technologies Used

| Technology | Use |
|-|-|
| C# 7.3, .NET Framework 4.8 | the whole solution |
| Windows Forms | user interface |
| GDI+ (`System.Drawing`) | charts, custom controls, timer ring, photo editor |
| SQL Server LocalDB (`(localdb)\MSSQLLocalDB`) | database `EduQuizDB` |
| ADO.NET with `Microsoft.Data.SqlClient` (NuGet) | `SqlConnection`, `SqlCommand`, `SqlDataReader`, `SqlDataAdapter`, `DataTable`, `SqlTransaction` |
| `Task`, `async` / `await`, `CancellationToken`, `Progress<T>` | background work |
| `System.Net.Sockets` (`TcpListener`, `TcpClient`, `NetworkStream`) | Live Hub |
| Visual Studio 2022, Git / GitHub | development and delivery |

## 3. Setup in 5 minutes

**Requirements:** Windows 10 or 11, Visual Studio 2022 with the workloads **.NET desktop development** and
**Data storage and processing** (this gives SQL Server LocalDB and SQL Server Object Explorer), and internet
access for the first build (NuGet downloads `Microsoft.Data.SqlClient`).

**Tip:** clone into a SHORT folder such as `C:\dev\EduQuiz`. A long path makes the NuGet restore fail (Windows 260-character limit).

### 3.1 Database setup instructions

1. Clone the repository and open `QuizSystem.sln` in Visual Studio.
2. Menu **View -> SQL Server Object Explorer**.
3. Expand **SQL Server -> (localdb)\MSSQLLocalDB**, right-click the server and choose **New Query...**.
4. Open `Database\EduQuizDB.sql`, copy ALL of it into the query window and press **Execute** (green arrow).
5. Refresh **Databases**: `EduQuizDB` appears with 7 tables and sample data.

The script can be run again at any time: it rebuilds the tables and restores the sample data.

The connection string is already in `App.config`. If you use another SQL Server, change only `Server`:

```xml
<connectionStrings>
  <add name="EduQuizDB"
       connectionString="Server=(localdb)\MSSQLLocalDB;Database=EduQuizDB;Integrated Security=True;TrustServerCertificate=True;"
       providerName="Microsoft.Data.SqlClient" />
</connectionStrings>
```

### 3.2 Build and run instructions

1. In Visual Studio choose **Build -> Rebuild Solution** (first time: needs internet for NuGet). Expect `3 succeeded, 0 failed`.
2. Set `QuizSystem` as the startup project and press **F5**.
3. The left side of the login screen shows `Database connected | 8 users` when everything works.

## 4. Demo accounts (the password is `1234` for all of them)

| Role | Username |
|-|-|
| Admin | `admin` |
| Teacher | `teacher`, `teacher2` |
| Student | `ahmed`, `sara`, `omar`, `mona`, `youssef` |

## 5. Server startup and client connection

The solution has three projects:

| Project | Type | Purpose |
|-|-|-|
| `QuizSystem` | Windows Forms application | the EduQuiz application (the client side) |
| `EduQuizNet` | class library | shared by both programs: message format, framing of the byte stream, friendly network errors |
| `EduQuizServer` | Windows Forms application | the Live Hub (TCP server) |

### 5.1 Server startup instructions

1. After **Rebuild Solution**, run `EduQuizServer\bin\Debug\net48\EduQuizServer.exe`
   (or right-click the `EduQuizServer` project -> **Set as Startup Project** -> **Ctrl+F5**).
2. Keep the default port `5050` and click **Start server**.
3. The status shows `Running - listening on 127.0.0.1:5050`. The window shows the connected clients and a time-stamped log, and has **Disconnect selected** and **Send to everyone** (announcement).
4. **Stop server** sends `SERVER_STOPPING` to every client and closes everything.

### 5.2 Client connection instructions

1. Run `bin\Debug\QuizSystem.exe` as many times as you like (for example three windows: `admin`, `teacher`, `ahmed`; password `1234`).
2. In each window click **Live hub** in the sidebar.
3. Keep `127.0.0.1` and `5050` and click **Connect**. The status turns to `Connected` and the server list shows the user.
4. Use **Ping**, **Who is online**, **Send echo** (and **Announce** as admin) to exchange messages. **Disconnect** or logging out leaves the hub.

The Live Hub is optional: if the server is not running, EduQuiz works exactly as before.

### 5.3 Required IP address and port configuration

| Setting | Value |
|-|-|
| Default address | `127.0.0.1` (only the same computer can connect) |
| Default port | `5050` (the same number in the server window and in every client) |
| Two computers | on the server tick **Allow other computers (LAN)**, allow the program in Windows Firewall, and type the server computer's IP address in the client's *Server* box |
| Port already used | the server says `This port is already used by another program.`; type another port in the server and in the clients |
| Wrong address or port | the client shows a clear message (`abc` as port, `bad host!` as address, closed port) and does not crash |

## 6. Description of Multithreading and Asynchronous Programming Features

The long-running feature is **Import results** (admin or teacher: **Results -> Import**).

File format (one attempt per line, header optional): `student,teacher,subject,score,total,passPercent,takenAt`,
for example `ahmed,teacher,C#,8,10,50,2025-03-14 09:30`.

1. Log in as `admin`, open **Results**, click **Import**, **Browse...** and choose `Database\SampleResults.csv` (4,000 good lines and 5 deliberately bad ones).
2. Click **Start import**. The status goes `Processing`, `In Progress` (line x of y, percent), then `Completed - 4000 results imported, 5 lines skipped`. The window can be moved and other buttons used while it runs.
3. Click **Cancel** during a run: `Cancelled - nothing from this run was saved`. The table is unchanged (one transaction) and Start works again.
4. A missing student, a score larger than the total, a wrong date, a wrong field count, or a line of another teacher is skipped and listed with its line number. A database or file error shows `Failed - ...`.
5. To remove the imported data run `Database\CleanupImportedResults.sql` (it deletes the rows dated before 2026; the original sample results are dated today).

| Topic | How it is done | Where |
|-|-|-|
| Background work | `Task.Run` reads the file and runs the import off the UI thread. No manual `Thread` is used: Tasks run on the thread pool | `ImportResultsForm.btnStart_Click` |
| async / await | an `async void` event handler (the correct form for an event handler) awaits the tasks; the UI thread stays free | `ImportResultsForm`, `LiveClient`, `HubServer`, `ServerForm`, `LiveConnectionForm` |
| Responsive GUI | the import and all network work run off the UI thread | same |
| Progress reporting | `Progress<ImportProgress>` created on the UI thread reports every 25 lines (real counts) to a progress bar, percent and status text | `AppData.ImportResults`, `ImportResultsForm.OnProgress` |
| Cancellation | a new `CancellationTokenSource` for every run, `ThrowIfCancellationRequested` before each line, token disposed in `finally`; closing the window also cancels | `ImportResultsForm`, `AppData.Import.cs` |
| Thread-safe GUI updates | `UiThread.Post` (`InvokeRequired` + `BeginInvoke`) for the skipped-lines list and for every network callback | `UiThread.cs` (in both programs) |
| Synchronization | `lock (nameCacheLock)` protects the shared name cache; `lock (sessionsLock)` protects the server's client list; a per-client `SemaphoreSlim` write gate keeps two messages from being mixed | `AppData.Users.cs`, `HubServer`, `ClientSession` |
| Exceptions in async code | `try / catch / finally` for cancel, `SqlException`, `IOException`, access errors and general errors; every network loop has its own handler | `btnStart_Click`, `HubServer`, `LiveClient` |
| Transaction | the whole import is one database transaction: cancel or error = rollback | `AppData.RunInTransaction` |

## 7. Description of Network Application Features

One message is one line of UTF-8 text ending with a newline; fields are separated by `|`.
`LineFramer` puts message borders back into the TCP byte stream (maximum line length 4096 bytes).

| Client sends | Server answers / does |
|-|-|
| `HELLO\|username\|role\|full name` | `WELCOME\|number online` |
| `PING\|text` / `ECHO\|text` / `WHO` | `PONG\|text\|time` / `ECHO\|text` / `ONLINE\|count\|names` |
| `QUIZ_OPENED\|teacher\|subject`, `QUIZ_CLOSED\|...` (teachers) | forwarded to every student, `ACK\|command\|how many` to the sender |
| `RESULT_SUBMITTED\|student\|teacher\|subject\|score\|total` (students) | forwarded to that teacher and the admins only |
| `ANNOUNCE\|text` (admins; the server window can also announce) | sent to everyone |
| `BYE` | `ACK\|BYE`, then the connection is closed |
| anything wrong | `ERR\|command\|reason` and the server keeps running |

| Feature | Details | Where |
|-|-|-|
| TCP server | `TcpListener`, accept loop, one receive loop per client (`Task.Run`), start and stop | `HubServer.Start`, `AcceptLoopAsync`, `StopAsync` |
| TCP client | `TcpClient.ConnectAsync` with a 5 second timeout, receive loop, `BYE` on disconnect | `LiveClient.ConnectAsync`, `DisconnectAsync` |
| Bidirectional and continuous | requests get replies; the server also sends on its own (notices, announcements, shutdown) | `HandleClientAsync`, `ReceiveLoopAsync` |
| Multi-client | one `ClientSession` per client; a broadcast copies the list under the lock and sends outside it | `Snapshot`, `BroadcastAsync` |
| Integration with the Quiz System | a teacher opens or closes a quiz: enrolled students are told and their dashboard refreshes. A student finishes a quiz: that quiz's teacher and the admins are told | `LiveLink`, `TeacherForm.SetQuizOpen`, `QuizForm` |
| GUI | server window (port, Start / Stop, client list, log, announcements) and client window (Connect, status, test messages, history) | `ServerForm`, `LiveConnectionForm` |
| Validation | username and role checks, maximum line length, port and address checks, score checks | `Protocol`, `Message.Parse` |
| Errors and disconnections | friendly messages for refused connection, timeout, closed port, server stopping, broken connection; one bad client never stops the server | `NetErrors.FriendlyMessage` |

The hub never touches the database. Each EduQuiz program still reads and writes the database itself; the hub only says "something changed, look again".

## 8. The database (`Database\EduQuizDB.sql`) and ADO.NET

| Table | Primary key | Foreign keys / rules |
|-|-|-|
| `Users` | `Username` | `Email` UNIQUE, `Role` in (Admin, Teacher, Student), `LastLoginAt` can be NULL |
| `Subjects` | `SubjectName` | |
| `TeacherSubjects` | (`TeacherUsername`, `SubjectName`) | -> `Users`, -> `Subjects` |
| `Enrollments` | (`StudentUsername`, `SubjectName`) | -> `Users`; (`TeacherUsername`, `SubjectName`) -> `TeacherSubjects` |
| `Quizzes` | (`TeacherUsername`, `SubjectName`) | -> `TeacherSubjects`, CHECK on counts, duration and pass mark |
| `Questions` | `QuestionID` (IDENTITY) | (`OwnerUsername`, `SubjectName`) -> `TeacherSubjects` |
| `Results` | `ResultID` (IDENTITY) | student and teacher -> `Users`, CHECK on score and total |

| Requirement | Where |
|-|-|
| Connection, `using`, connection errors | `Db.cs` (`CreateConnection`, `TestConnection`, `FriendlyMessage`) |
| `SELECT` + `ExecuteReader`, `IsDBNull` | `AppData.Users.cs` (`FindUser`, `GetByRole`), `AppData.Questions.cs` |
| `ExecuteScalar` (COUNT, AVG) and NULL | `AppData.Results.cs` (`CountResults`, `AverageResultPercent`), `AppData.Quizzes.cs` |
| Insert, update, delete (`ExecuteNonQuery`) | `AppData.Questions.cs`, `AppData.Quizzes.cs`, `AppData.Enrollments.cs`, `AppData.Results.cs` |
| Parameterized SQL | every query uses `@parameters` with `SqlDbType` and size; `LIKE` patterns are escaped by `LikePattern` |
| Search and filter in SQL | `SearchQuestions`, `SearchResults`, `CreateUserAdapter` (`WHERE ... LIKE @pattern`, role, subject, passed / failed) |
| `SqlDataAdapter`, `DataSet`, `DataTable` | `ManageUsersForm.cs`, `AppData.Users.cs` (`CreateUserAdapter`), `AppData.Reports.cs` (`GetReport`) |
| Data binding, `BindingSource`, `DataGridView` | `ManageUsersForm.cs` (admin: **Manage users**), `ReportForm.cs` |
| Input validation | `ManageUsersForm.Problem`, `SignUpForm.cs`, `QuestionForm.cs`, `QuizSetupForm.cs` |
| `SqlException` handling | every screen catches `SqlException` and shows `Db.FriendlyMessage` (duplicate key 2627 / 2601, foreign key 547, login and connection errors) |
| Transactions (Begin / Commit / Rollback) | `AppData.Transactions.cs` (`RunInTransaction`, `RunTransactionDemo`), used by sign-up, add / remove subject, delete user and the import |
| Reports / statistics | dashboard cards (`MainForm.cs`), `AppData.Reports.cs` + `ReportForm.cs` (GROUP BY, HAVING, LEFT JOIN) |

**Transactions in one minute**

* **Sign-up of a teacher** inserts the user and every subject he or she teaches in ONE transaction. If one insert fails, nothing is saved.
* **Remove a subject** deletes questions, enrollments, quiz and the link in ONE transaction.
* **Delete a user** (admin) deletes the results, enrollments, questions, quizzes and subject links of that user, then the user, in ONE transaction. Admin accounts are refused (Rollback).
* **Transaction demo** button (Manage users screen) runs a visible Commit and a visible Rollback and prints a report.

## 9. Testing checklist

Admin = `admin`, Teacher = `teacher`, Student = `ahmed`. Run the database script first.

| # | Item | How to test | Expected result |
|-|-|-|-|
| 1 | Solution builds | Build -> Rebuild Solution | `3 succeeded, 0 failed` |
| 2 | Database created / opened | Run `Database\EduQuizDB.sql`, expand `EduQuizDB` | 7 tables with sample data |
| 3 | Connects | Start `QuizSystem` | Login screen shows `Database connected \| 8 users` |
| 4 | Data loads | Sign in as `admin` | Dashboard shows 2 teachers, 5 students, 5 questions, 5 attempts and 63.3% average (right after running the script) |
| 5 | Insert | Create a new student account; as `teacher` add a question | The account can sign in; the question appears with a new ID |
| 6 | Update | Admin -> **Manage users** -> change a full name -> **Save changes** | Green message; the grid shows the new name |
| 7 | Delete | **Manage users** -> select a student -> **Delete user** -> Yes; as `teacher` delete a question | The row disappears |
| 8 | Search | **Manage users**: part of a name; **Results**: a student name; **Questions**: a word | Only matching rows remain |
| 9 | Filter | **Manage users**: role; **Results**: Passed / Failed and subject | Only matching rows remain |
| 10 | Parameterized SQL | In a search box type `' OR 1=1 --`, then `%` | No extra rows; no error; `%` matches only a real `%` |
| 11 | Invalid input rejected | **Manage users**: name `ab` or e-mail `abc`; create an account with an existing e-mail | A clear message; nothing saved |
| 12 | DataGridView and refresh | Save, delete, then **Refresh** | The grid always shows the database content |
| 13 | DB errors handled | Create an account with an existing username | Friendly message, no crash |
| 14 | Transaction Commit | **Manage users** -> **Transaction demo** | Part 1 ends with `COMMIT` and 2 demo users |
| 15 | Transaction Rollback | Same demo, part 2 | `SQL error 2627`, `ROLLBACK`, 0 `demo_rollback` users |
| 16 | Reports from DB | Results -> **Reports** | Per subject / student / teacher tables calculated by SQL Server (sample data: C# 3 attempts, 88.9%; Networking 2 attempts, 25.0%) |
| 17 | Quiz and GDI+ | Student: enroll, **Start quiz**; admin: Results -> Analytics | Timer ring counts down, result is saved, charts draw and animate |
| 18 | Persistence | Change something, close the app, start again | The change is still there |
| 19 | Import without freezing | Results -> **Import** -> `Database\SampleResults.csv` -> **Start import** | Progress moves, the window can be dragged, ends with `4000 results imported, 5 lines skipped` |
| 20 | Cancel | Start the import and click **Cancel** | `Cancelled - nothing from this run was saved`; Start works again |
| 21 | Server starts and stops | Start `EduQuizServer.exe` -> **Start server**, later **Stop server** | `Running - listening on 127.0.0.1:5050`; clients show `The server is stopping.` |
| 22 | Two or more clients | Two or three `QuizSystem.exe` windows -> **Live hub** -> **Connect** | The server list shows all of them at the same time |
| 23 | Both directions | Client **Ping** / **Who is online** / **Send echo**; server **Send to everyone** | Replies in the client list; the announcement reaches every client |
| 24 | Live quiz notices | Teacher opens a quiz; student finishes a quiz | The enrolled student sees a notice; teacher and admin see the result notice |
| 25 | One client leaves | Close or log out of one client | The server log and list update; the others stay connected |
| 26 | Network errors | Connect to a wrong port, `abc` as port, `bad host!` as address; start a second server on port 5050 | Clear messages, no crash |
| 27 | Resources included | Fresh clone, Rebuild, run | No missing-file message; `App.config`, the SQL script and the sample CSV are present |

## 10. Troubleshooting

| Problem | Fix |
|-|-|
| `Database connected` is replaced by a red message | Run `Database\EduQuizDB.sql` (section 3.1). Make sure the **Data storage and processing** workload is installed. |
| `Cannot open database "EduQuizDB"` | The database does not exist yet: run the script. |
| NuGet restore fails with a "path too long" error | Move the repository to a short folder such as `C:\dev\EduQuiz`. |
| `A connection was successfully established ... certificate chain` | Keep `TrustServerCertificate=True` in the connection string. |
| Demo data was changed and you want it back | Run `Database\EduQuizDB.sql` again. |
| The client cannot connect to the hub | Start the server first and click **Start server**; use the same port in both programs. For two computers, tick **Allow other computers (LAN)** and open the port in Windows Firewall. |
| `EduQuizServer.exe` is not found | Rebuild the solution; the file is in `EduQuizServer\bin\Debug\net48\`. |

## 11. Known limits

* The Live Hub does not authenticate: it trusts the username and role a client announces. This is acceptable for a course demo.
* The Live Hub keeps nothing: the database remains the single source of truth.
* Reconnection is manual: after the server restarts, click **Connect** again.
* Passwords are stored as plain text in the demo database; hashing was not part of the course requirements.
* The profile photo is kept only while the program is running.
* By default only the same computer can connect (`127.0.0.1`).
