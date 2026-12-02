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



