using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Part of AppData that talks to SQL Server about the Quizzes table
    // (the settings of one quiz: one row per teacher per subject).
    public static partial class AppData
    {
        // The ONE rule "a quiz is ready" written in SQL, so a single query can answer it:
        // the quiz is open AND the teacher has at least as many questions as the quiz needs.
        private const string QuizReadyCondition =
            "q.IsOpen = 1 AND " +
            "(SELECT COUNT(*) FROM dbo.Questions x " +
            "  WHERE x.OwnerUsername = q.TeacherUsername AND x.SubjectName = q.SubjectName) >= q.QuestionCount";

        // ---------- READ ----------

        // The quiz of this teacher and subject, or null when there is none.
        public static QuizConfig FindQuiz(string teacher, string subject)
        {
            const string sql =
                "SELECT TeacherUsername, SubjectName, Title, QuestionCount, DurationMinutes, " +
                "       PassPercent, ShuffleQuestions, IsOpen " +
                "FROM dbo.Quizzes WHERE TeacherUsername = @teacher AND SubjectName = @subject";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                con.Open();

                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    if (!r.Read())
                        return null;

                    QuizConfig quiz = new QuizConfig(r.GetString(0), r.GetString(1), r.GetString(2),
                        r.GetInt32(3), r.GetInt32(4), r.GetInt32(5), r.GetBoolean(6));

                    quiz.IsOpen = r.GetBoolean(7);      // BIT column -> bool
                    return quiz;
                }
            }
        }

        // A quiz is available when it is open AND the teacher has added
        // at least as many questions as the quiz needs. One query decides it.
        public static bool IsQuizAvailable(string teacher, string subject)
        {
            string sql =
                "SELECT COUNT(*) FROM dbo.Quizzes q " +
                "WHERE q.TeacherUsername = @teacher AND q.SubjectName = @subject AND " + QuizReadyCondition;

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                con.Open();

                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        // How many quizzes exist in total.  (ExecuteScalar)
        public static int CountQuizzes()
        {
            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Quizzes", con))
            {
                con.Open();
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // How many quizzes are ready (open and fully stocked).
        public static int CountReadyQuizzes()
        {
            string sql = "SELECT COUNT(*) FROM dbo.Quizzes q WHERE " + QuizReadyCondition;

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                con.Open();
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // ---------- CREATE ----------

        public static void AddQuiz(QuizConfig quiz)
        {
            const string sql =
                "INSERT INTO dbo.Quizzes " +
                "    (TeacherUsername, SubjectName, Title, QuestionCount, DurationMinutes, PassPercent, ShuffleQuestions, IsOpen) " +
                "VALUES (@teacher, @subject, @title, @count, @duration, @pass, @shuffle, @open)";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                AddQuizParameters(cmd, quiz);
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // ---------- UPDATE ----------

        // Saves the new settings. false = this quiz does not exist (any more).
        public static bool UpdateQuiz(QuizConfig quiz)
        {
            const string sql =
                "UPDATE dbo.Quizzes SET Title = @title, QuestionCount = @count, DurationMinutes = @duration, " +
                "       PassPercent = @pass, ShuffleQuestions = @shuffle, IsOpen = @open " +
                "WHERE TeacherUsername = @teacher AND SubjectName = @subject";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                AddQuizParameters(cmd, quiz);
                con.Open();

                return cmd.ExecuteNonQuery() == 1;
            }
        }

        // Opens or closes a quiz. false = this quiz does not exist.
        public static bool SetQuizOpen(string teacher, string subject, bool open)
        {
            const string sql =
                "UPDATE dbo.Quizzes SET IsOpen = @open WHERE TeacherUsername = @teacher AND SubjectName = @subject";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@open", SqlDbType.Bit).Value = open;
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                con.Open();

                return cmd.ExecuteNonQuery() == 1;
            }
        }

        // ---------- DELETE ----------

        // Deletes the quiz settings only. The teacher's questions are kept.
        public static bool DeleteQuiz(string teacher, string subject)
        {
            const string sql =
                "DELETE FROM dbo.Quizzes WHERE TeacherUsername = @teacher AND SubjectName = @subject";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                con.Open();

                return cmd.ExecuteNonQuery() == 1;
            }
        }

        // The same parameters are used by INSERT and by UPDATE.
        private static void AddQuizParameters(SqlCommand cmd, QuizConfig quiz)
        {
            cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = quiz.TeacherUsername;
            cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = quiz.Subject;
            cmd.Parameters.Add("@title", SqlDbType.NVarChar, 50).Value = quiz.Title;
            cmd.Parameters.Add("@count", SqlDbType.Int).Value = quiz.QuestionCount;
            cmd.Parameters.Add("@duration", SqlDbType.Int).Value = quiz.DurationMinutes;
            cmd.Parameters.Add("@pass", SqlDbType.Int).Value = quiz.PassPercent;
            cmd.Parameters.Add("@shuffle", SqlDbType.Bit).Value = quiz.ShuffleQuestions;
            cmd.Parameters.Add("@open", SqlDbType.Bit).Value = quiz.IsOpen;
        }
    }
}
