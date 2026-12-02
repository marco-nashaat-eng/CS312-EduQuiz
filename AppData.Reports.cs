using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Part of AppData: reports. SQL Server does the counting and the averages
    // (COUNT, AVG, SUM, MIN, MAX + GROUP BY + HAVING + JOIN), C# only shows the answer.
    public static partial class AppData
    {
        public const string ReportBySubject = "subject";
        public const string ReportByStudent = "student";
        public const string ReportByTeacher = "teacher";

        // "Passed" is the same rule used everywhere else: score in percent >= the quiz pass mark.
        private const string Percent = "r.Score * 100.0 / r.Total";
        private const string IsPassed = "CASE WHEN r.Score * 100.0 / r.Total >= r.PassPercent THEN 1 ELSE 0 END";
        private const string IsFailed = "CASE WHEN r.Score * 100.0 / r.Total <  r.PassPercent THEN 1 ELSE 0 END";

        // Fills a DataTable with one report.
        //   kind        = ReportBySubject, ReportByStudent or ReportByTeacher
        //   teacher     = only the results of this teacher's quizzes (null = every result)
        //   minAttempts = student report only: students with fewer attempts are left out (HAVING)
        // The SQL text is chosen from fixed pieces below; the values travel as @parameters.
        public static DataTable GetReport(string kind, string teacher, int minAttempts)
        {
            string sql;
            string where = (teacher == null) ? "" : " WHERE r.TeacherUsername = @teacher";

            if (kind == ReportByStudent)
            {
                // GROUP BY student, HAVING keeps only the groups with enough attempts
                sql =
                    "SELECT u.FullName AS Student, u.Username AS Username, " +
                    "       COUNT(*) AS Attempts, " +
                    "       CAST(AVG(" + Percent + ") AS DECIMAL(5,1)) AS [Average %], " +
                    "       SUM(" + IsPassed + ") AS Passed, " +
                    "       SUM(" + IsFailed + ") AS Failed, " +
                    "       CAST(MAX(" + Percent + ") AS DECIMAL(5,1)) AS [Best %], " +
                    "       CAST(MIN(" + Percent + ") AS DECIMAL(5,1)) AS [Worst %] " +
                    "FROM dbo.Results r " +
                    "INNER JOIN dbo.Users u ON u.Username = r.StudentUsername" + where + " " +
                    "GROUP BY u.FullName, u.Username " +
                    "HAVING COUNT(*) >= @minAttempts " +
                    "ORDER BY [Average %] DESC, u.FullName";
            }
            else if (kind == ReportByTeacher)
            {
                // LEFT JOIN: a teacher with no results still appears (with 0 attempts and a NULL average)
                sql =
                    "SELECT t.FullName AS Teacher, " +
                    "       COUNT(r.ResultID) AS Attempts, " +
                    "       COUNT(DISTINCT r.StudentUsername) AS Students, " +
                    "       CAST(AVG(" + Percent + ") AS DECIMAL(5,1)) AS [Average %], " +
                    "       SUM(" + IsPassed + ") AS Passed, " +
                    "       SUM(" + IsFailed + ") AS Failed " +
                    "FROM dbo.Users t " +
                    "LEFT JOIN dbo.Results r ON r.TeacherUsername = t.Username " +
                    "WHERE t.Role = N'Teacher' " +
                    "GROUP BY t.Username, t.FullName " +
                    "ORDER BY t.FullName";

                teacher = null;             // this report is for the admin: every teacher
            }
            else
            {
                sql =
                    "SELECT r.SubjectName AS [Subject], " +
                    "       COUNT(*) AS Attempts, " +
                    "       COUNT(DISTINCT r.StudentUsername) AS Students, " +
                    "       CAST(AVG(" + Percent + ") AS DECIMAL(5,1)) AS [Average %], " +
                    "       SUM(" + IsPassed + ") AS Passed, " +
                    "       SUM(" + IsFailed + ") AS Failed, " +
                    "       CAST(MAX(" + Percent + ") AS DECIMAL(5,1)) AS [Best %], " +
                    "       CAST(MIN(" + Percent + ") AS DECIMAL(5,1)) AS [Worst %] " +
                    "FROM dbo.Results r" + where + " " +
                    "GROUP BY r.SubjectName " +
                    "ORDER BY [Average %] DESC, r.SubjectName";
            }

            DataTable table = new DataTable("Report");

            using (SqlConnection con = Db.CreateConnection())
            using (SqlDataAdapter adapter = new SqlDataAdapter(sql, con))
            {
                if (teacher != null)
                    adapter.SelectCommand.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;

                if (kind == ReportByStudent)
                    adapter.SelectCommand.Parameters.Add("@minAttempts", SqlDbType.Int).Value = minAttempts;

                adapter.Fill(table);        // opens and closes the connection by itself
            }

            return table;
        }
    }
}
