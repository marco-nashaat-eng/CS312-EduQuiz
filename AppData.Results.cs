using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Part of AppData that talks to SQL Server about the Results table
    // (one row per finished quiz attempt).
    public static partial class AppData
    {
        // The student's name is not stored in Results: a JOIN brings it from the Users table.
        private const string ResultSelect =
            "SELECT u.FullName, r.StudentUsername, r.TeacherUsername, r.SubjectName, " +
            "       r.Score, r.Total, r.PassPercent, r.TakenAt " +
            "FROM dbo.Results r " +
            "INNER JOIN dbo.Users u ON u.Username = r.StudentUsername";

        private static Student ReadResult(SqlDataReader r)
        {
            Student s = new Student(r.GetString(0));

            s.Username = r.GetString(1);
            s.TeacherUsername = r.GetString(2);
            s.Subject = r.GetString(3);
            s.Score = r.GetInt32(4);
            s.Total = r.GetInt32(5);
            s.PassPercent = r.GetInt32(6);
            s.TakenAt = r.GetDateTime(7);

            return s;
        }

        // ---------- READ: search, filter, sort ----------

        // The results that match the filters. Everything is decided by SQL Server.
        //   teacher    = only the results of this teacher's quizzes   (null = all)
        //   nameSearch = text that must appear in the student's name   ("" = no search)
        //   subject    = only this subject                             (null = all)
        //   passFilter = "Passed", "Failed" or anything else = both
        //   sortBy     = "lowest", "highest" or anything else = by name
        public static List<Student> SearchResults(string teacher, string nameSearch, string subject,
                                                  string passFilter, string sortBy)
        {
            List<Student> list = new List<Student>();

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand())
            {
                cmd.Connection = con;

                StringBuilder sql = new StringBuilder(ResultSelect);
                sql.Append(" WHERE 1 = 1");

                if (teacher != null)
                {
                    sql.Append(" AND r.TeacherUsername = @teacher");
                    cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                }

                if (subject != null)
                {
                    sql.Append(" AND r.SubjectName = @subject");
                    cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                }

                if (!string.IsNullOrEmpty(nameSearch))
                {
                    sql.Append(" AND u.FullName LIKE @pattern ESCAPE '\\'");
                    cmd.Parameters.Add("@pattern", SqlDbType.NVarChar, 4000).Value = LikePattern(nameSearch);
                }

                // these two are fixed pieces of SQL chosen by US, never text typed by the user
                if (passFilter == "Passed")
                    sql.Append(" AND (r.Score * 100.0 / r.Total) >= r.PassPercent");
                else if (passFilter == "Failed")
                    sql.Append(" AND (r.Score * 100.0 / r.Total) < r.PassPercent");

                if (sortBy == "lowest")
                    sql.Append(" ORDER BY (r.Score * 1.0 / r.Total) ASC, u.FullName");
                else if (sortBy == "highest")
                    sql.Append(" ORDER BY (r.Score * 1.0 / r.Total) DESC, u.FullName");
                else
                    sql.Append(" ORDER BY u.FullName, r.TakenAt DESC");

                cmd.CommandText = sql.ToString();
                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(ReadResult(reader));
                }
            }

            return list;
        }

        // The subjects that have at least one result (for the dropdown).
        public static List<string> GetResultSubjects(string teacher)
        {
            List<string> list = new List<string>();

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand())
            {
                cmd.Connection = con;

                string sql = "SELECT DISTINCT SubjectName FROM dbo.Results";

                if (teacher != null)
                {
                    sql += " WHERE TeacherUsername = @teacher";
                    cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                }

                cmd.CommandText = sql + " ORDER BY SubjectName";
                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(reader.GetString(0));
                }
            }

            return list;
        }

        // The student's most recent result for this quiz, or null.
        public static Student LastResult(string student, string subject, string teacher)
        {
            const string sql =
                ResultSelect + " WHERE r.StudentUsername = @student AND r.SubjectName = @subject " +
                "AND r.TeacherUsername = @teacher ORDER BY r.TakenAt DESC, r.ResultID DESC";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@student", SqlDbType.NVarChar, 20).Value = student;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (reader.Read())          // the first row is the newest one
                        return ReadResult(reader);
                }
            }

            return null;
        }

        // ---------- READ: numbers (ExecuteScalar) ----------

        // How many results exist (null = not filtered by that column).
        public static int CountResults(string teacher, string student)
        {
            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand())
            {
                cmd.Connection = con;

                StringBuilder sql = new StringBuilder("SELECT COUNT(*) FROM dbo.Results WHERE 1 = 1");

                if (teacher != null)
                {
                    sql.Append(" AND TeacherUsername = @teacher");
                    cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                }

                if (student != null)
                {
                    sql.Append(" AND StudentUsername = @student");
                    cmd.Parameters.Add("@student", SqlDbType.NVarChar, 20).Value = student;
                }

                cmd.CommandText = sql.ToString();
                con.Open();

                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // The average score in percent, or null when there are no results at all.
        // AVG() of zero rows is NULL in SQL, and ExecuteScalar hands it to C# as DBNull.
        public static double? AverageResultPercent(string teacher)
        {
            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand())
            {
                cmd.Connection = con;

                string sql = "SELECT AVG(Score * 100.0 / Total) FROM dbo.Results";

                if (teacher != null)
                {
                    sql += " WHERE TeacherUsername = @teacher";
                    cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                }

                cmd.CommandText = sql;
                con.Open();

                object value = cmd.ExecuteScalar();

                if (value == null || value == DBNull.Value)
                    return null;

                return Convert.ToDouble(value);
            }
        }

        // ---------- CREATE ----------

        // Saves a finished quiz attempt.
        public static void AddResult(Student result)
        {
            const string sql =
                "INSERT INTO dbo.Results (StudentUsername, TeacherUsername, SubjectName, Score, Total, PassPercent, TakenAt) " +
                "VALUES (@student, @teacher, @subject, @score, @total, @pass, @takenAt)";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@student", SqlDbType.NVarChar, 20).Value = result.Username;
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = result.TeacherUsername;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = result.Subject;
                cmd.Parameters.Add("@score", SqlDbType.Int).Value = result.Score;
                cmd.Parameters.Add("@total", SqlDbType.Int).Value = result.Total;
                cmd.Parameters.Add("@pass", SqlDbType.Int).Value = (int)result.PassPercent;
                cmd.Parameters.Add("@takenAt", SqlDbType.DateTime2).Value = result.TakenAt;
                con.Open();

                cmd.ExecuteNonQuery();
            }
        }

        // ---------- DELETE ----------

        // Deletes every result (the admin's "Clear results" button). Returns how many rows were deleted.
        public static int DeleteAllResults()
        {
            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand("DELETE FROM dbo.Results", con))
            {
                con.Open();
                return cmd.ExecuteNonQuery();
            }
        }
    }
}
