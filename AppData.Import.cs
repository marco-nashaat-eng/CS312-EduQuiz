using System;
using System.Data;
using System.Globalization;
using System.Threading;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // What the importer reports to the window while it works (a NEW object for every report)
    public class ImportProgress
    {
        public int LinesDone;
        public int LinesTotal;
        public int Imported;
        public int Skipped;

        public int Percent
        {
            get { return LinesTotal == 0 ? 0 : LinesDone * 100 / LinesTotal; }
        }
    }

    // The final numbers of one import run
    public class ImportSummary
    {
        public int Imported;
        public int Skipped;
    }

    // Part of AppData: imports quiz attempts from the lines of a CSV file.
    // Every valid line becomes one row in dbo.Results. All of them are saved in ONE
    // transaction, so Cancel or a database error leaves the table exactly as it was.
    public static partial class AppData
    {
        // Runs on a background thread (called through Task.Run), so it never touches a control.
        //   teacherFilter : null = admin (any teacher), otherwise only this teacher's lines are accepted
        //   progress      : tells the window how far we are (the window updates its bar)
        //   onSkipped     : called with a short text for the first 100 rejected lines
        //   token         : the Cancel button; checked before every line
        public static ImportSummary ImportResults(string[] lines, string teacherFilter,
            IProgress<ImportProgress> progress, Action<string> onSkipped, CancellationToken token)
        {
            ImportSummary summary = new ImportSummary();

            RunInTransaction((con, tx) =>
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    token.ThrowIfCancellationRequested();   // Cancel was clicked: throw, the transaction rolls back

                    string line = lines[i].Trim();
                    bool isHeader = (i == 0 && line.StartsWith("student", StringComparison.OrdinalIgnoreCase));

                    if (line.Length > 0 && !isHeader)
                    {
                        string problem = ImportOneLine(con, tx, line, teacherFilter);

                        if (problem == null)
                        {
                            summary.Imported++;
                        }
                        else
                        {
                            summary.Skipped++;

                            if (onSkipped != null && summary.Skipped <= 100)
                                onSkipped("Line " + (i + 1) + ": " + problem);
                        }
                    }

                    int done = i + 1;

                    if (progress != null && (done % 25 == 0 || done == lines.Length))
                    {
                        ImportProgress report = new ImportProgress();
                        report.LinesDone = done;
                        report.LinesTotal = lines.Length;
                        report.Imported = summary.Imported;
                        report.Skipped = summary.Skipped;
                        progress.Report(report);
                    }
                }
            });

            return summary;
        }

        // Checks one line and inserts it. Returns null when it was saved,
        // or a short reason when the line was rejected.
        private static string ImportOneLine(SqlConnection con, SqlTransaction tx, string line, string teacherFilter)
        {
            string[] f = line.Split(',');

            if (f.Length != 7)
                return "expected 7 fields but found " + f.Length;

            string student = f[0].Trim();
            string teacher = f[1].Trim();
            string subject = f[2].Trim();
            int score, total, pass;
            DateTime takenAt;

            if (!int.TryParse(f[3].Trim(), out score) || !int.TryParse(f[4].Trim(), out total) || !int.TryParse(f[5].Trim(), out pass))
                return "score, total and pass percent must be whole numbers";

            if (!DateTime.TryParseExact(f[6].Trim(), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out takenAt))
                return "date must look like 2025-03-14 09:30";

            if (student.Length == 0 || student.Length > 20 || teacher.Length == 0 || teacher.Length > 20 || subject.Length == 0 || subject.Length > 50)
                return "student, teacher or subject is empty or too long";

            if (total < 1 || score < 0 || score > total)
                return "score must be between 0 and the total";

            if (pass < 1 || pass > 100)
                return "pass percent must be between 1 and 100";

            if (teacherFilter != null && !string.Equals(teacher, teacherFilter, StringComparison.OrdinalIgnoreCase))
                return "this line belongs to another teacher";

            const string checkSql =
                "SELECT COUNT(*) FROM dbo.Enrollments " +
                "WHERE StudentUsername = @student AND TeacherUsername = @teacher AND SubjectName = @subject";

            using (SqlCommand check = NewCommand(con, tx, checkSql))
            {
                check.Parameters.Add("@student", SqlDbType.NVarChar, 20).Value = student;
                check.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                check.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;

                if ((int)check.ExecuteScalar() == 0)
                    return "student is not enrolled with this teacher and subject";
            }

            const string insertSql =
                "INSERT INTO dbo.Results (StudentUsername, TeacherUsername, SubjectName, Score, Total, PassPercent, TakenAt) " +
                "VALUES (@student, @teacher, @subject, @score, @total, @pass, @takenAt)";

            using (SqlCommand insert = NewCommand(con, tx, insertSql))
            {
                insert.Parameters.Add("@student", SqlDbType.NVarChar, 20).Value = student;
                insert.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                insert.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                insert.Parameters.Add("@score", SqlDbType.Int).Value = score;
                insert.Parameters.Add("@total", SqlDbType.Int).Value = total;
                insert.Parameters.Add("@pass", SqlDbType.Int).Value = pass;
                insert.Parameters.Add("@takenAt", SqlDbType.DateTime2).Value = takenAt;
                insert.ExecuteNonQuery();
            }

            return null;
        }
    }
}