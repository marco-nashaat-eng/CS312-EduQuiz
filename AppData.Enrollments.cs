using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Part of AppData that talks to SQL Server about the Enrollments table
    // (a student studies one subject with one teacher).
    public static partial class AppData
    {
        private const string EnrollmentColumns = "StudentUsername, SubjectName, TeacherUsername, EnrolledAt";

        private static Enrollment ReadEnrollment(SqlDataReader r)
        {
            Enrollment item = new Enrollment(r.GetString(0), r.GetString(1), r.GetString(2));
            item.EnrolledAt = r.GetDateTime(3);
            return item;
        }

        // ---------- READ ----------

        // Everything one student has joined.
        public static List<Enrollment> EnrollmentsOfStudent(string student)
        {
            return ReadEnrollments(
                "SELECT " + EnrollmentColumns + " FROM dbo.Enrollments WHERE StudentUsername = @who " +
                "ORDER BY EnrolledAt, SubjectName", student);
        }

        // Everything the students of one teacher have joined.
        public static List<Enrollment> EnrollmentsOfTeacher(string teacher)
        {
            return ReadEnrollments(
                "SELECT " + EnrollmentColumns + " FROM dbo.Enrollments WHERE TeacherUsername = @who " +
                "ORDER BY SubjectName, StudentUsername", teacher);
        }

        // Subjects that have at least one teacher and that the student has not joined yet.
        // (a subquery: NOT EXISTS)
        public static List<string> EnrollableSubjects(string student)
        {
            const string sql =
                "SELECT DISTINCT ts.SubjectName FROM dbo.TeacherSubjects ts " +
                "WHERE NOT EXISTS (SELECT 1 FROM dbo.Enrollments e " +
                "                  WHERE e.StudentUsername = @student AND e.SubjectName = ts.SubjectName) " +
                "ORDER BY ts.SubjectName";

            List<string> list = new List<string>();

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@student", SqlDbType.NVarChar, 20).Value = student;
                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(reader.GetString(0));
                }
            }

            return list;
        }

        // How many enrollments exist in total.
        public static int CountEnrollments()
        {
            return ScalarInt("SELECT COUNT(*) FROM dbo.Enrollments", null, null, null, null);
        }

        // How many DIFFERENT students study with this teacher (over all subjects).
        public static int CountStudentsOfTeacher(string teacher)
        {
            return ScalarInt(
                "SELECT COUNT(DISTINCT StudentUsername) FROM dbo.Enrollments WHERE TeacherUsername = @teacher",
                "@teacher", teacher, null, null);
        }

        // How many students study this subject with this teacher.
        public static int CountStudentsOf(string teacher, string subject)
        {
            return ScalarInt(
                "SELECT COUNT(*) FROM dbo.Enrollments WHERE TeacherUsername = @teacher AND SubjectName = @subject",
                "@teacher", teacher, "@subject", subject);
        }

        // ---------- CREATE ----------

        // false = the student is already enrolled in this subject.
        // A teacher who does not teach the subject is refused by the FOREIGN KEY (SqlException 547).
        public static bool Enroll(string student, string subject, string teacher)
        {
            const string sql =
                "IF NOT EXISTS (SELECT 1 FROM dbo.Enrollments WHERE StudentUsername = @student AND SubjectName = @subject) " +
                "INSERT INTO dbo.Enrollments (StudentUsername, SubjectName, TeacherUsername) " +
                "VALUES (@student, @subject, @teacher)";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@student", SqlDbType.NVarChar, 20).Value = student;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                con.Open();

                return cmd.ExecuteNonQuery() > 0;       // 1 row inserted, or nothing (already enrolled)
            }
        }

        // ---------- DELETE ----------

        // The student leaves a subject. Results are kept on purpose.
        public static bool Unenroll(string student, string subject)
        {
            const string sql =
                "DELETE FROM dbo.Enrollments WHERE StudentUsername = @student AND SubjectName = @subject";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@student", SqlDbType.NVarChar, 20).Value = student;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                con.Open();

                return cmd.ExecuteNonQuery() == 1;
            }
        }

        // ---------- private helpers ----------

        private static List<Enrollment> ReadEnrollments(string sql, string who)
        {
            List<Enrollment> list = new List<Enrollment>();

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@who", SqlDbType.NVarChar, 20).Value = who;
                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(ReadEnrollment(reader));
                }
            }

            return list;
        }

        // Runs a "SELECT COUNT(...)" with up to two text parameters (null name = not used).
        private static int ScalarInt(string sql, string name1, string value1, string name2, string value2)
        {
            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                if (name1 != null)
                    cmd.Parameters.Add(name1, SqlDbType.NVarChar, 50).Value = value1;

                if (name2 != null)
                    cmd.Parameters.Add(name2, SqlDbType.NVarChar, 50).Value = value2;

                con.Open();
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }
    }
}
