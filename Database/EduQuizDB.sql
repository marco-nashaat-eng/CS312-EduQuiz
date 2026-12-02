/* =====================================================================
   EduQuizDB.sql  -  database script for the EduQuiz system (CS312)
   Server : SQL Server / LocalDB   (tested target: (localdb)\MSSQLLocalDB)
   Run it : open a query window on the server and execute the whole file.
   Safe to run again: it rebuilds the tables and restores the sample data.
   ===================================================================== */

IF DB_ID(N'EduQuizDB') IS NULL
    CREATE DATABASE EduQuizDB;
GO

USE EduQuizDB;
GO

/* ---------- remove old tables (children first, parents last) ---------- */
DROP TABLE IF EXISTS dbo.Results;
DROP TABLE IF EXISTS dbo.Questions;
DROP TABLE IF EXISTS dbo.Quizzes;
DROP TABLE IF EXISTS dbo.Enrollments;
DROP TABLE IF EXISTS dbo.TeacherSubjects;
DROP TABLE IF EXISTS dbo.Subjects;
DROP TABLE IF EXISTS dbo.Users;
GO

/* ---------- 1. Users : admins, teachers and students ---------- */
CREATE TABLE dbo.Users
(
    Username  NVARCHAR(20)  NOT NULL,
    Password  NVARCHAR(100) NOT NULL,
    Role      NVARCHAR(10)  NOT NULL,
    FullName  NVARCHAR(100) NOT NULL,
    Email     NVARCHAR(100) NOT NULL,
    CreatedAt DATETIME2(0)  NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSDATETIME()),
    LastLoginAt DATETIME2(0) NULL,          -- NULL = the user has never signed in

    CONSTRAINT PK_Users       PRIMARY KEY (Username),
    CONSTRAINT UQ_Users_Email UNIQUE (Email),
    CONSTRAINT CK_Users_Role  CHECK (Role IN (N'Admin', N'Teacher', N'Student')),
    CONSTRAINT CK_Users_Username CHECK (LEN(Username) >= 3)
);
GO

/* ---------- 2. Subjects : the platform list ---------- */
CREATE TABLE dbo.Subjects
(
    SubjectName NVARCHAR(50) NOT NULL,

    CONSTRAINT PK_Subjects PRIMARY KEY (SubjectName)
);
GO

/* ---------- 3. TeacherSubjects : which teacher teaches which subject ---------- */
CREATE TABLE dbo.TeacherSubjects
(
    TeacherUsername NVARCHAR(20) NOT NULL,
    SubjectName     NVARCHAR(50) NOT NULL,

    CONSTRAINT PK_TeacherSubjects PRIMARY KEY (TeacherUsername, SubjectName),
    CONSTRAINT FK_TeacherSubjects_Teacher FOREIGN KEY (TeacherUsername) REFERENCES dbo.Users (Username),
    CONSTRAINT FK_TeacherSubjects_Subject FOREIGN KEY (SubjectName)     REFERENCES dbo.Subjects (SubjectName)
);
GO

/* ---------- 4. Enrollments : a student studies one subject with one teacher ---------- */
CREATE TABLE dbo.Enrollments
(
    StudentUsername NVARCHAR(20) NOT NULL,
    SubjectName     NVARCHAR(50) NOT NULL,
    TeacherUsername NVARCHAR(20) NOT NULL,
    EnrolledAt      DATETIME2(0) NOT NULL CONSTRAINT DF_Enrollments_EnrolledAt DEFAULT (SYSDATETIME()),

    CONSTRAINT PK_Enrollments PRIMARY KEY (StudentUsername, SubjectName),
    CONSTRAINT FK_Enrollments_Student FOREIGN KEY (StudentUsername) REFERENCES dbo.Users (Username),
    -- the teacher must really teach that subject
    CONSTRAINT FK_Enrollments_TeacherSubject FOREIGN KEY (TeacherUsername, SubjectName)
        REFERENCES dbo.TeacherSubjects (TeacherUsername, SubjectName)
);
GO

/* ---------- 5. Quizzes : settings of one quiz (one per teacher per subject) ---------- */
CREATE TABLE dbo.Quizzes
(
    TeacherUsername  NVARCHAR(20) NOT NULL,
    SubjectName      NVARCHAR(50) NOT NULL,
    Title            NVARCHAR(50) NOT NULL,
    QuestionCount    INT          NOT NULL,
    DurationMinutes  INT          NOT NULL,
    PassPercent      INT          NOT NULL,
    ShuffleQuestions BIT          NOT NULL CONSTRAINT DF_Quizzes_Shuffle DEFAULT (0),
    IsOpen           BIT          NOT NULL CONSTRAINT DF_Quizzes_IsOpen  DEFAULT (1),

    CONSTRAINT PK_Quizzes PRIMARY KEY (TeacherUsername, SubjectName),
    CONSTRAINT FK_Quizzes_TeacherSubject FOREIGN KEY (TeacherUsername, SubjectName)
        REFERENCES dbo.TeacherSubjects (TeacherUsername, SubjectName),
    CONSTRAINT CK_Quizzes_Count    CHECK (QuestionCount   BETWEEN 1 AND 50),
    CONSTRAINT CK_Quizzes_Duration CHECK (DurationMinutes BETWEEN 1 AND 180),
    CONSTRAINT CK_Quizzes_Pass     CHECK (PassPercent     BETWEEN 1 AND 100)
);
GO

/* ---------- 6. Questions : the question bank of each teacher ---------- */
CREATE TABLE dbo.Questions
(
    QuestionID    INT IDENTITY(1,1) NOT NULL,
    OwnerUsername NVARCHAR(20)  NOT NULL,
    SubjectName   NVARCHAR(50)  NOT NULL,
    QuestionText  NVARCHAR(200) NOT NULL,
    Difficulty    NVARCHAR(10)  NOT NULL,
    Option1       NVARCHAR(200) NOT NULL,
    Option2       NVARCHAR(200) NOT NULL,
    Option3       NVARCHAR(200) NOT NULL,
    Option4       NVARCHAR(200) NOT NULL,
    CorrectIndex  TINYINT       NOT NULL,   -- 0 = Option1 ... 3 = Option4

    CONSTRAINT PK_Questions PRIMARY KEY (QuestionID),
    CONSTRAINT FK_Questions_TeacherSubject FOREIGN KEY (OwnerUsername, SubjectName)
        REFERENCES dbo.TeacherSubjects (TeacherUsername, SubjectName),
    CONSTRAINT CK_Questions_Difficulty CHECK (Difficulty IN (N'Easy', N'Medium', N'Hard')),
    CONSTRAINT CK_Questions_Correct    CHECK (CorrectIndex BETWEEN 0 AND 3)
);
GO

/* ---------- 7. Results : one row per finished quiz attempt ----------
   SubjectName has no foreign key on purpose: results are kept as history
   even after a subject is removed from the platform.                     */
CREATE TABLE dbo.Results
(
    ResultID        INT IDENTITY(1,1) NOT NULL,
    StudentUsername NVARCHAR(20) NOT NULL,
    TeacherUsername NVARCHAR(20) NOT NULL,
    SubjectName     NVARCHAR(50) NOT NULL,
    Score           INT          NOT NULL,
    Total           INT          NOT NULL,
    PassPercent     INT          NOT NULL,
    TakenAt         DATETIME2(0) NOT NULL CONSTRAINT DF_Results_TakenAt DEFAULT (SYSDATETIME()),

    CONSTRAINT PK_Results PRIMARY KEY (ResultID),
    CONSTRAINT FK_Results_Student FOREIGN KEY (StudentUsername) REFERENCES dbo.Users (Username),
    CONSTRAINT FK_Results_Teacher FOREIGN KEY (TeacherUsername) REFERENCES dbo.Users (Username),
    CONSTRAINT CK_Results_Total CHECK (Total > 0),
    CONSTRAINT CK_Results_Score CHECK (Score BETWEEN 0 AND Total),
    CONSTRAINT CK_Results_Pass  CHECK (PassPercent BETWEEN 1 AND 100)
);
GO

/* =====================================================================
   Sample data
   ===================================================================== */

INSERT INTO dbo.Users (Username, Password, Role, FullName, Email) VALUES
    (N'admin',    N'1234', N'Admin',   N'Administrator', N'admin@eduquiz.com'),
    (N'teacher',  N'1234', N'Teacher', N'Teacher One',   N'teacher@eduquiz.com'),
    (N'teacher2', N'1234', N'Teacher', N'Teacher Two',   N'teacher2@eduquiz.com'),
    (N'ahmed',    N'1234', N'Student', N'Ahmed Ali',     N'ahmed@eduquiz.com'),
    (N'sara',     N'1234', N'Student', N'Sara Omar',     N'sara@eduquiz.com'),
    (N'omar',     N'1234', N'Student', N'Omar Hassan',   N'omar@eduquiz.com'),
    (N'mona',     N'1234', N'Student', N'Mona Adel',     N'mona@eduquiz.com'),
    (N'youssef',  N'1234', N'Student', N'Youssef Samy',  N'youssef@eduquiz.com');

INSERT INTO dbo.Subjects (SubjectName) VALUES
    (N'C#'), (N'Databases'), (N'Networking'), (N'General');

INSERT INTO dbo.TeacherSubjects (TeacherUsername, SubjectName) VALUES
    (N'teacher',  N'C#'),
    (N'teacher',  N'Databases'),
    (N'teacher2', N'Databases'),
    (N'teacher2', N'Networking');

INSERT INTO dbo.Enrollments (StudentUsername, SubjectName, TeacherUsername) VALUES
    (N'ahmed',   N'C#',         N'teacher'),
    (N'ahmed',   N'Databases',  N'teacher2'),
    (N'sara',    N'Networking', N'teacher2'),
    (N'sara',    N'C#',         N'teacher'),
    (N'omar',    N'Networking', N'teacher2'),
    (N'mona',    N'C#',         N'teacher'),
    (N'youssef', N'C#',         N'teacher'),
    (N'youssef', N'Networking', N'teacher2');

INSERT INTO dbo.Quizzes (TeacherUsername, SubjectName, Title, QuestionCount, DurationMinutes, PassPercent, ShuffleQuestions, IsOpen) VALUES
    (N'teacher',  N'C#',         N'C# Basics',       3, 3, 50, 0, 1),
    (N'teacher2', N'Networking', N'Networking Intro', 2, 2, 50, 0, 1);

INSERT INTO dbo.Questions (OwnerUsername, SubjectName, QuestionText, Difficulty, Option1, Option2, Option3, Option4, CorrectIndex) VALUES
    (N'teacher',  N'C#', N'Which keyword creates an object in C#?',          N'Easy',   N'new',   N'create', N'make',  N'object',      0),
    (N'teacher',  N'C#', N'Which control shows a list of items?',            N'Easy',   N'Label', N'ListBox', N'Timer', N'MenuStrip',   1),
    (N'teacher',  N'C#', N'What does TryParse return when conversion fails?', N'Medium', N'true',  N'false',  N'null',  N'an exception', 1),
    (N'teacher2', N'Networking', N'Which protocol is used to load web pages?', N'Easy', N'FTP',   N'HTTP',   N'SMTP',  N'SSH',         1),
    (N'teacher2', N'Networking', N'What does an IP address identify?',        N'Easy',   N'A device on a network', N'A website name', N'A file', N'A password', 0);

INSERT INTO dbo.Results (StudentUsername, TeacherUsername, SubjectName, Score, Total, PassPercent, TakenAt) VALUES
    (N'ahmed',   N'teacher',  N'C#',         3, 3, 50, DATEADD(MINUTE, -15, SYSDATETIME())),
    (N'sara',    N'teacher2', N'Networking', 1, 2, 50, DATEADD(MINUTE, -30, SYSDATETIME())),
    (N'omar',    N'teacher2', N'Networking', 0, 2, 50, DATEADD(MINUTE, -45, SYSDATETIME())),
    (N'mona',    N'teacher',  N'C#',         2, 3, 50, DATEADD(MINUTE, -60, SYSDATETIME())),
    (N'youssef', N'teacher',  N'C#',         3, 3, 50, DATEADD(MINUTE, -75, SYSDATETIME()));
GO

/* ---------- quick check: row count of every table ---------- */
SELECT N'Users' AS TableName, COUNT(*) AS TotalRows FROM dbo.Users
UNION ALL SELECT N'Subjects',        COUNT(*) FROM dbo.Subjects
UNION ALL SELECT N'TeacherSubjects', COUNT(*) FROM dbo.TeacherSubjects
UNION ALL SELECT N'Enrollments',     COUNT(*) FROM dbo.Enrollments
UNION ALL SELECT N'Quizzes',         COUNT(*) FROM dbo.Quizzes
UNION ALL SELECT N'Questions',       COUNT(*) FROM dbo.Questions
UNION ALL SELECT N'Results',         COUNT(*) FROM dbo.Results;
GO
