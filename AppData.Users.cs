using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Part of AppData that talks to SQL Server about
    //   Users, Subjects and TeacherSubjects.
    // Every method opens its own connection, runs ONE command (or a few) and closes it again.
    public static partial class AppData
    {
        // The column list is written once, so SELECT and ReadUser always agree on the order.
        private const string UserColumns =
            "Username, Password, Role, FullName, Email, CreatedAt, LastLoginAt";

        // Display names are asked for while rows are being painted, so they are remembered.
        private static readonly Dictionary<string, string> nameCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Only one thread at a time may touch nameCache (a Dictionary is not thread-safe).
        private static readonly object nameCacheLock = new object();

        // ---------- helper: one row of the Users table  ->  one UserAccount ----------

        private static UserAccount ReadUser(SqlDataReader r)
        {
            UserAccount u = new UserAccount(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3));

            u.Email = r.GetString(4);
            u.CreatedAt = r.GetDateTime(5);

            // LastLoginAt can be NULL (the user never signed in). GetDateTime on a NULL would throw.
            if (r.IsDBNull(6))
                u.LastLoginAt = null;
            else
                u.LastLoginAt = r.GetDateTime(6);

            return u;
        }

        // ---------- Users: reading ----------

        // One user by username, or null when there is none.  (SELECT + ExecuteReader)
        public static UserAccount FindUser(string username)
        {
            // the column is NVARCHAR(20): a longer text can never match, and must not be cut to fit
            if (username == null || username.Length > 20)
                return null;

            const string sql = "SELECT " + UserColumns + " FROM dbo.Users WHERE Username = @username";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@username", SqlDbType.NVarChar, 20).Value = username;
                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                        return ReadUser(reader);
                }
            }

            return null;
        }

        // Every user with this role, sorted by full name.  (SELECT + ExecuteReader, many rows)
        public static List<UserAccount> GetByRole(string role)
        {
            const string sql = "SELECT " + UserColumns +
                               " FROM dbo.Users WHERE Role = @role ORDER BY FullName";

            List<UserAccount> list = new List<UserAccount>();

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@role", SqlDbType.NVarChar, 10).Value = role;
                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(ReadUser(reader));
                }
            }

            return list;
        }

        // How many users have this role.  (ExecuteScalar: one single value)
        public static int CountRole(string role)
        {
            const string sql = "SELECT COUNT(*) FROM dbo.Users WHERE Role = @role";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@role", SqlDbType.NVarChar, 10).Value = role;
                con.Open();

                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // How many users exist in total.
        public static int CountUsers()
        {
            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Users", con))
            {
                con.Open();
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // Forget the remembered display names (call it after a name was changed or a user deleted).
        public static void ClearNameCache()
        {
            lock (nameCacheLock)
            {
                nameCache.Clear();
            }
        }

        // ---------- Users: the adapter of the "Manage users" grid ----------

        // A SqlDataAdapter with THREE commands:
        //   SelectCommand  - Fill reads the users  (search text and role are optional filters)
        //   UpdateCommand  - Update sends the changed name / email of a row
        // @parameters are linked to a DataTable column by the last argument (the "source column").
        // The connection is opened and closed by Fill / Update themselves.
        public static SqlDataAdapter CreateUserAdapter(SqlConnection con, string search, string role)
        {
            StringBuilder sql = new StringBuilder(
                "SELECT Username, FullName, Email, Role, CreatedAt, LastLoginAt FROM dbo.Users WHERE 1 = 1");

            SqlCommand select = new SqlCommand();
            select.Connection = con;

            if (!string.IsNullOrEmpty(role))
            {
                sql.Append(" AND Role = @role");
                select.Parameters.Add("@role", SqlDbType.NVarChar, 10).Value = role;
            }

            if (!string.IsNullOrEmpty(search))
            {
                sql.Append(" AND (Username LIKE @pattern ESCAPE '\\' OR FullName LIKE @pattern ESCAPE '\\'" +
                           " OR Email LIKE @pattern ESCAPE '\\')");
                select.Parameters.Add("@pattern", SqlDbType.NVarChar, 4000).Value = LikePattern(search);
            }

            sql.Append(" ORDER BY Role, FullName");
            select.CommandText = sql.ToString();

            SqlCommand update = new SqlCommand(
                "UPDATE dbo.Users SET FullName = @fullName, Email = @email WHERE Username = @username", con);
            update.Parameters.Add("@fullName", SqlDbType.NVarChar, 100, "FullName");
            update.Parameters.Add("@email", SqlDbType.NVarChar, 100, "Email");

            SqlParameter updateKey = update.Parameters.Add("@username", SqlDbType.NVarChar, 20, "Username");
            updateKey.SourceVersion = DataRowVersion.Original;      // the key as it was when the row was read

            SqlDataAdapter adapter = new SqlDataAdapter(select);
            adapter.UpdateCommand = update;
            adapter.MissingSchemaAction = MissingSchemaAction.AddWithKey;      // also bring the primary key

            return adapter;
        }

        // true when a user already uses this email.
        public static bool EmailExists(string email)
        {
            if (email == null || email.Length > 100)
                return false;

            const string sql = "SELECT COUNT(*) FROM dbo.Users WHERE Email = @email";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@email", SqlDbType.NVarChar, 100).Value = email;
                con.Open();

                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        // The full name of a user, or the username itself when there is no such user.
        public static string DisplayName(string username)
        {
            string cached;
            bool found;

            lock (nameCacheLock)
            {
                found = nameCache.TryGetValue(username, out cached);
            }

            if (found)
                return cached;

            const string sql = "SELECT FullName FROM dbo.Users WHERE Username = @username";

            try
            {
                using (SqlConnection con = Db.CreateConnection())
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.Add("@username", SqlDbType.NVarChar, 20).Value = username;
                    con.Open();

                    object value = cmd.ExecuteScalar();      // null when no row matched

                    if (value == null || value == DBNull.Value)
                        return username;

                    lock (nameCacheLock)
                    {
                        nameCache[username] = (string)value;
                    }

                    return (string)value;
                }
            }
            catch (SqlException)
            {
                // This label is drawn while a row is being painted. If the database is
                // unreachable, show the username instead of crashing the paint. (Not cached.)
                return username;
            }
        }

        // ---------- Users: writing ----------

        // Remembers that the user just signed in.  (UPDATE + ExecuteNonQuery)
        public static void RecordLogin(string username)
        {
            const string sql = "UPDATE dbo.Users SET LastLoginAt = SYSDATETIME() WHERE Username = @username";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@username", SqlDbType.NVarChar, 20).Value = username;
                con.Open();
                cmd.ExecuteNonQuery();
            }
        }

        // Sign up: inserts the user and, for a teacher, the subjects he or she teaches.
        // ONE transaction: if any subject fails, the new user is not created either.
        // Throws SqlException when the username or the email already exists.
        public static void CreateAccount(UserAccount account, List<string> subjects)
        {
            const string insertUser =
                "INSERT INTO dbo.Users (Username, Password, Role, FullName, Email) " +
                "VALUES (@username, @password, @role, @fullName, @email)";

            RunInTransaction(delegate (SqlConnection con, SqlTransaction tx)
            {
                using (SqlCommand cmd = NewCommand(con, tx, insertUser))
                {
                    cmd.Parameters.Add("@username", SqlDbType.NVarChar, 20).Value = account.Username;
                    cmd.Parameters.Add("@password", SqlDbType.NVarChar, 100).Value = account.Password;
                    cmd.Parameters.Add("@role", SqlDbType.NVarChar, 10).Value = account.Role;
                    cmd.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = account.FullName;
                    cmd.Parameters.Add("@email", SqlDbType.NVarChar, 100).Value = account.Email;
                    cmd.ExecuteNonQuery();
                }

                foreach (string subject in subjects)
                    InsertTeacherSubject(con, tx, account.Username, subject);
            });
        }

        // ---------- Subjects ----------

        // Every subject of the platform, A to Z.
        public static List<string> GetAllSubjects()
        {
            return ReadSubjectList("SELECT SubjectName FROM dbo.Subjects ORDER BY SubjectName", null, null);
        }

        // The subjects of one teacher, A to Z.
        public static List<string> SubjectsOf(string teacher)
        {
            return ReadSubjectList(
                "SELECT SubjectName FROM dbo.TeacherSubjects WHERE TeacherUsername = @teacher ORDER BY SubjectName",
                "@teacher", teacher);
        }

        // The usernames of every teacher of one subject.
        public static List<string> TeacherUsernamesOf(string subject)
        {
            List<string> list = new List<string>();

            const string sql =
                "SELECT TeacherUsername FROM dbo.TeacherSubjects WHERE SubjectName = @subject ORDER BY TeacherUsername";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(reader.GetString(0));
                }
            }

            return list;
        }

        public static bool TeacherHasSubject(string teacher, string subject)
        {
            const string sql =
                "SELECT COUNT(*) FROM dbo.TeacherSubjects WHERE TeacherUsername = @teacher AND SubjectName = @subject";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                con.Open();

                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        // Adds a subject to the platform list. false = it was already there.
        public static bool AddSubject(string name)
        {
            const string sql =
                "IF NOT EXISTS (SELECT 1 FROM dbo.Subjects WHERE SubjectName = @name) " +
                "INSERT INTO dbo.Subjects (SubjectName) VALUES (@name)";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@name", SqlDbType.NVarChar, 50).Value = name;
                con.Open();

                // ExecuteNonQuery returns the number of rows changed: 1 = inserted
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        // Links a subject to a teacher. A new subject also joins the platform list.
        // (two INSERTs, so they run in one transaction)
        public static void AddTeacherSubject(string teacher, string subject)
        {
            RunInTransaction(delegate (SqlConnection con, SqlTransaction tx)
            {
                InsertTeacherSubject(con, tx, teacher, subject);
            });
        }

        // Removes a subject from one teacher, with everything that belongs to it.
        // Five DELETEs in ONE transaction: either all of them happen or none.
        public static void RemoveTeacherSubject(string teacher, string subject)
        {
            // children first, parent last (a FOREIGN KEY refuses to delete a row that is still used)
            const string sql =
                "DELETE FROM dbo.Questions   WHERE OwnerUsername   = @teacher AND SubjectName = @subject; " +
                "DELETE FROM dbo.Enrollments WHERE TeacherUsername = @teacher AND SubjectName = @subject; " +
                "DELETE FROM dbo.Quizzes     WHERE TeacherUsername = @teacher AND SubjectName = @subject; " +
                "DELETE FROM dbo.TeacherSubjects WHERE TeacherUsername = @teacher AND SubjectName = @subject; " +
                // nobody teaches it any more -> it leaves the platform list too
                "DELETE FROM dbo.Subjects WHERE SubjectName = @subject " +
                "  AND NOT EXISTS (SELECT 1 FROM dbo.TeacherSubjects WHERE SubjectName = @subject) " +
                "  AND NOT EXISTS (SELECT 1 FROM dbo.Questions       WHERE SubjectName = @subject);";

            RunInTransaction(delegate (SqlConnection con, SqlTransaction tx)
            {
                using (SqlCommand cmd = NewCommand(con, tx, sql))
                {
                    cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                    cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                    cmd.ExecuteNonQuery();
                }
            });
        }

        // ---------- delete a whole user (transaction) ----------

        // A short sentence that lists what is linked to this user (shown before deleting).
        public static string DescribeUserRecords(string username)
        {
            const string sql =
                "SELECT " +
                "  (SELECT COUNT(*) FROM dbo.Results      WHERE StudentUsername = @u OR TeacherUsername = @u), " +
                "  (SELECT COUNT(*) FROM dbo.Enrollments  WHERE StudentUsername = @u OR TeacherUsername = @u), " +
                "  (SELECT COUNT(*) FROM dbo.Questions    WHERE OwnerUsername = @u), " +
                "  (SELECT COUNT(*) FROM dbo.Quizzes      WHERE TeacherUsername = @u), " +
                "  (SELECT COUNT(*) FROM dbo.TeacherSubjects WHERE TeacherUsername = @u)";

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.Add("@u", SqlDbType.NVarChar, 20).Value = username;
                con.Open();

                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    r.Read();

                    return "  - " + r.GetInt32(0) + " quiz results\n" +
                           "  - " + r.GetInt32(1) + " enrollments\n" +
                           "  - " + r.GetInt32(2) + " questions\n" +
                           "  - " + r.GetInt32(3) + " quizzes\n" +
                           "  - " + r.GetInt32(4) + " taught subjects";
                }
            }
        }

        // Deletes the user AND everything that points to him or her, in ONE transaction.
        // The FOREIGN KEYs refuse to delete a parent row that is still used,
        // so the children go first and the user row goes last.
        //   true  = the user was deleted
        //   false = there is no such user (somebody else deleted it first)
        // Throws InvalidOperationException for an Admin, SqlException for a database error.
        public static bool DeleteUser(string username)
        {
            bool deleted = false;

            RunInTransaction(delegate (SqlConnection con, SqlTransaction tx)
            {
                // 1. who is it?  (ExecuteScalar returns null when no row matches)
                string role;

                using (SqlCommand find = NewCommand(con, tx, "SELECT Role FROM dbo.Users WHERE Username = @u"))
                {
                    find.Parameters.Add("@u", SqlDbType.NVarChar, 20).Value = username;
                    role = find.ExecuteScalar() as string;
                }

                if (role == null)
                    return;                                         // nothing to delete -> Commit of nothing

                if (role == "Admin")
                    throw new InvalidOperationException("Admin accounts cannot be deleted.");   // -> Rollback

                // 2. the children, then 3. the user
                const string children =
                    "DELETE FROM dbo.Results     WHERE StudentUsername = @u OR TeacherUsername = @u; " +
                    "DELETE FROM dbo.Enrollments WHERE StudentUsername = @u OR TeacherUsername = @u; " +
                    "DELETE FROM dbo.Questions   WHERE OwnerUsername = @u; " +
                    "DELETE FROM dbo.Quizzes     WHERE TeacherUsername = @u; " +
                    "DELETE FROM dbo.TeacherSubjects WHERE TeacherUsername = @u;";

                using (SqlCommand cmd = NewCommand(con, tx, children))
                {
                    cmd.Parameters.Add("@u", SqlDbType.NVarChar, 20).Value = username;
                    cmd.ExecuteNonQuery();
                }

                using (SqlCommand cmd = NewCommand(con, tx, "DELETE FROM dbo.Users WHERE Username = @u"))
                {
                    cmd.Parameters.Add("@u", SqlDbType.NVarChar, 20).Value = username;
                    deleted = cmd.ExecuteNonQuery() == 1;
                }
            });

            if (deleted)
                ClearNameCache();

            return deleted;
        }

        // ---------- private helpers ----------

        // The same INSERT is used by sign-up and by "add subject" on the dashboard.
        private static void InsertTeacherSubject(SqlConnection con, SqlTransaction tx, string teacher, string subject)
        {
            const string sql =
                "IF NOT EXISTS (SELECT 1 FROM dbo.Subjects WHERE SubjectName = @subject) " +
                "    INSERT INTO dbo.Subjects (SubjectName) VALUES (@subject); " +
                "IF NOT EXISTS (SELECT 1 FROM dbo.TeacherSubjects " +
                "               WHERE TeacherUsername = @teacher AND SubjectName = @subject) " +
                "    INSERT INTO dbo.TeacherSubjects (TeacherUsername, SubjectName) VALUES (@teacher, @subject);";

            using (SqlCommand cmd = NewCommand(con, tx, sql))
            {
                cmd.Parameters.Add("@teacher", SqlDbType.NVarChar, 20).Value = teacher;
                cmd.Parameters.Add("@subject", SqlDbType.NVarChar, 50).Value = subject;
                cmd.ExecuteNonQuery();
            }
        }

        // Runs a query whose first column is text and returns all the values.
        // paramName / paramValue are optional (null = the query has no parameter).
        private static List<string> ReadSubjectList(string sql, string paramName, string paramValue)
        {
            List<string> list = new List<string>();

            using (SqlConnection con = Db.CreateConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                if (paramName != null)
                    cmd.Parameters.Add(paramName, SqlDbType.NVarChar, 50).Value = paramValue;

                con.Open();

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(reader.GetString(0));
                }
            }

            return list;
        }
    }
}
