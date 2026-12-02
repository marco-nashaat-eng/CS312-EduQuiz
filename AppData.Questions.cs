using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Part of AppData that talks to SQL Server about the Questions table.
    public static partial class AppData
    {
        private const string QuestionColumns =
            "QuestionID, OwnerUsername, SubjectName, QuestionText, Difficulty, " +
            "Option1, Option2, Option3, Option4, CorrectIndex";

        // ---------- helper: one row of the Questions table  ->  one Question ----------

        private static Question ReadQuestion(SqlDataReader r)
        {
            string[] options = new string[] { r.GetString(5), r.GetString(6), r.GetString(7), r.GetString(8) };

            // CorrectIndex is a TINYINT column, so GetByte (not GetInt32)
            Question q = new Question(r.GetInt32(0), r.GetString(3), r.GetString(2),
                                      r.GetString(4), options, r.GetByte(9));
            q.Owner = r.GetString(1);
            return q;
        }

        // Adds the WHERE conditions to the command. A filter that is null (or "") is simply not used.
        // The VALUES always travel as @parameters, never glued into the SQL text.
        private static void ApplyQuestionFilters(SqlCommand cmd, StringBuilder sql,
                                                 string owner, string subject, string search)
        {
            sql.Append(" WHERE 1 = 1");

            if (owner != null)
            {
                sql.Append(" AND OwnerUsername = @owner");
                cmd.Parameters.Add("@owner", SqlDbType.NVarChar, 20).Value = owner;
            }

            if (subject != null)
            {
                sql.Append(" AND SubjectName = @subject");
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
            }

            if (!string.IsNullOrEmpty(search))
            {
                sql.Append(" AND (QuestionText LIKE @pattern ESCAPE '\\' OR SubjectName LIKE @pattern ESCAPE '\\')");
                cmd.Parameters.Add("@pattern", SqlDbType.NVarChar, 4000).Value = LikePattern(search);
            }
        }

        // Turns what the user typed into a LIKE pattern:  %text%
        // % and _ and [ are special characters of LIKE: a user who types them means them literally.
        private static string LikePattern(string text)
        {
            text = text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
            return "%" + text + "%";
        }

        // ---------- READ ----------

        // Questions that match the filters, oldest first.
        //   owner  = only this teacher's questions   (null = everybody's)
        //   subject = only this subject               (null = every subject)
        //   search = text that must appear in the question or its subject ("" = no search)
        public static List<Question> SearchQuestions(string owner, string subject, string search)
        {
            List<Question> list = new List<Question>();

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand())
            {
                cmd.Connection = con;

                StringBuilder sql = new StringBuilder("SELECT " + QuestionColumns + " FROM dbo.Questions");
                ApplyQuestionFilters(cmd, sql, owner, subject, search);
                sql.Append(" ORDER BY QuestionID");
                cmd.CommandText = sql.ToString();

                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(ReadQuestion(reader));
                }
            }

            return list;
        }

        // How many questions match owner / subject (null = not filtered).  (ExecuteScalar)
        public static int CountQuestions(string owner, string subject)
        {
            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand())
            {
                cmd.Connection = con;

                StringBuilder sql = new StringBuilder("SELECT COUNT(*) FROM dbo.Questions");
                ApplyQuestionFilters(cmd, sql, owner, subject, null);
                cmd.CommandText = sql.ToString();

                con.Open();
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // All the questions of one teacher in one subject (used by the quiz).
        public static List<Question> QuestionsOf(string teacher, string subject)
        {
            return SearchQuestions(teacher, subject, "");
        }

        // ---------- CREATE ----------

        // INSERTs the question. SQL Server chooses the ID (IDENTITY) and gives it back,
        // so question.ID is filled in when this method returns.
        public static void AddQuestion(Question question)
        {
            const string sql =
                "INSERT INTO dbo.Questions " +
                "    (OwnerUsername, SubjectName, QuestionText, Difficulty, Option1, Option2, Option3, Option4, CorrectIndex) " +
                "VALUES (@owner, @subject, @text, @difficulty, @o1, @o2, @o3, @o4, @correct); " +
                "SELECT CAST(SCOPE_IDENTITY() AS int);";      // the ID that was just created

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                AddQuestionParameters(cmd, question);
                con.Open();

                question.ID = Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // ---------- UPDATE ----------

        // Saves the new values of an existing question. false = no row has that ID any more.
        public static bool UpdateQuestion(Question question)
        {
            const string sql =
                "UPDATE dbo.Questions SET OwnerUsername = @owner, SubjectName = @subject, QuestionText = @text, " +
                "       Difficulty = @difficulty, Option1 = @o1, Option2 = @o2, Option3 = @o3, Option4 = @o4, " +
                "       CorrectIndex = @correct " +
                "WHERE QuestionID = @id";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                AddQuestionParameters(cmd, question);
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = question.ID;
                con.Open();

                return cmd.ExecuteNonQuery() == 1;       // rows affected
            }
        }

        // ---------- DELETE ----------

        // false = no row has that ID (somebody already deleted it).
        public static bool DeleteQuestion(int id)
        {
            const string sql = "DELETE FROM dbo.Questions WHERE QuestionID = @id";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                con.Open();

                return cmd.ExecuteNonQuery() == 1;
            }
        }

        // The same nine parameters are used by INSERT and by UPDATE.
        private static void AddQuestionParameters(SqlCommand cmd, Question q)
        {
            cmd.Parameters.Add("@owner", SqlDbType.NVarChar, 20).Value = q.Owner;
            cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = q.Subject;
            cmd.Parameters.Add("@text", SqlDbType.NVarChar, 200).Value = q.Text;
            cmd.Parameters.Add("@difficulty", SqlDbType.NVarChar, 10).Value = q.Difficulty;
            cmd.Parameters.Add("@o1", SqlDbType.NVarChar, 200).Value = q.Options[0];
            cmd.Parameters.Add("@o2", SqlDbType.NVarChar, 200).Value = q.Options[1];
            cmd.Parameters.Add("@o3", SqlDbType.NVarChar, 200).Value = q.Options[2];
            cmd.Parameters.Add("@o4", SqlDbType.NVarChar, 200).Value = q.Options[3];
            cmd.Parameters.Add("@correct", SqlDbType.TinyInt).Value = (byte)q.CorrectIndex;
        }
    }
}
