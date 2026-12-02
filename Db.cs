using System;
using System.Configuration;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // The one place that knows how to reach the EduQuizDB database.
    // Every form asks Db for a connection instead of building its own.
    public static class Db
    {
        // Read from App.config  ->  <connectionStrings> -> name="EduQuizDB"
        public static string ConnectionString
        {
            get
            {
                ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["EduQuizDB"];

                if (settings == null)
                    throw new InvalidOperationException(
                        "The connection string \"EduQuizDB\" is missing from App.config.");

                return settings.ConnectionString;
            }
        }

        // Makes a NEW connection object (it is not open yet).
        // The caller opens it and disposes it:  using (SqlConnection con = Db.CreateConnection()) { ... }
        public static SqlConnection CreateConnection()
        {
            return new SqlConnection(ConnectionString);
        }

        // Opens a connection, asks the database one question (ExecuteScalar) and reports the result.
        // Returns true when everything works. message is always filled, ready to show to the user.
        public static bool TestConnection(out string message)
        {
            try
            {
                using (SqlConnection con = CreateConnection())
                using (SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Users", con))
                {
                    con.Open();
                    int users = Convert.ToInt32(cmd.ExecuteScalar());

                    message = "Database connected  |  " + users + " users";
                    return true;
                }
            }
            catch (SqlException ex)
            {
                message = FriendlyMessage(ex);
                return false;
            }
            catch (InvalidOperationException ex)
            {
                // our own check: the connection string is missing from App.config
                message = ex.Message;
                return false;
            }
            catch (ArgumentException)
            {
                // SqlConnection rejects a connection string that is badly written
                message = "The connection string in App.config is not valid.";
                return false;
            }
        }

        // Turns a SqlException into a short sentence a user can understand.
        // ex.Number is the SQL Server error number.
        public static string FriendlyMessage(SqlException ex)
        {
            switch (ex.Number)
            {
                case 53:      // server not found
                case -1:      // could not open a connection
                case 2:       // network / instance error
                case 50:      // LocalDB error
                case 1231:
                    return "Cannot reach SQL Server. Check that LocalDB is running.";

                case 4060:    // the database named in the connection string does not exist
                    return "The database was not found. Run Database\\EduQuizDB.sql first.";

                case 18456:   // login failed
                    return "SQL Server refused the login.";

                case 208:     // invalid object name (a table is missing)
                    return "A table is missing. Run Database\\EduQuizDB.sql first.";

                case 2627:    // duplicate PRIMARY KEY / UNIQUE
                case 2601:
                    // the message names the constraint that was broken
                    if (ex.Message.Contains("UQ_Users_Email"))
                        return "This email is already registered.";

                    if (ex.Message.Contains("PK_Users"))
                        return "That username is already taken.";

                    if (ex.Message.Contains("PK_Quizzes"))
                        return "This subject already has a quiz.";

                    return "That record already exists (duplicate value).";

                case 547:     // FOREIGN KEY / CHECK conflict
                    if (ex.Message.Contains("FK_Enrollments_Student") || ex.Message.Contains("FK_Results_") ||
                        ex.Message.Contains("FK_TeacherSubjects_Teacher"))
                        return "This user still has enrollments, results or subjects, so it cannot be deleted.";

                    if (ex.Message.Contains("FK_Questions_TeacherSubject"))
                        return "You can only add questions to a subject you teach.";

                    if (ex.Message.Contains("FK_Enrollments_TeacherSubject"))
                        return "That teacher does not teach this subject.";

                    if (ex.Message.Contains("CK_Quizzes"))
                        return "A quiz number is outside the allowed range.";

                    return "This change conflicts with related records or with a database rule.";

                case 1205:    // deadlock
                    return "The database was busy. Please try again.";

                default:
                    return "Database error: " + ex.Message;
            }
        }
    }
}
