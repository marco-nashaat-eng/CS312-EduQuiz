using System;
using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Part of AppData that groups several SQL commands into ONE transaction.
    //
    // A transaction means "all or nothing":
    //   BeginTransaction  -> start collecting the changes (nobody else sees them yet)
    //   Commit            -> everything worked: make ALL the changes permanent
    //   Rollback          -> something failed: undo ALL the changes, as if nothing happened
    public static partial class AppData
    {
        // ---------- the helper used by sign-up, "add subject", "remove subject" and "delete user" ----------

        // Opens a connection, begins a transaction and runs `work`.
        //   no exception  -> Commit
        //   any exception -> Rollback, then the same exception goes on to the caller
        // Every SqlCommand inside `work` MUST use the SqlTransaction it receives
        // (SQL Server refuses a command that has no transaction while the connection has one).
        private static void RunInTransaction(Action<SqlConnection, SqlTransaction> work)
        {
            using (SqlConnection con = Db.CreateConnection())
            {
                con.Open();

                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        work(con, tx);
                        tx.Commit();
                    }
                    catch (Exception)
                    {
                        SafeRollback(tx);
                        throw;                  // the caller still shows the friendly message
                    }
                }
            }
        }

        // Rollback can itself fail when the connection is already lost. In that case
        // SQL Server has already undone the changes, so the original error is the one that matters.
        private static void SafeRollback(SqlTransaction tx)
        {
            try
            {
                tx.Rollback();
            }
            catch (Exception)
            {
                // the rollback itself failed (for example the connection was lost): the original error is the one to report
            }
        }

        // A command that belongs to a transaction.
        private static SqlCommand NewCommand(SqlConnection con, SqlTransaction tx, string sql)
        {
            return new SqlCommand(sql, con, tx);
        }

        // ---------- the demonstration (proof for the professor) ----------

        // Runs two small transactions and returns a text report:
        //   1. COMMIT   : two users are inserted, both stay in the database
        //   2. ROLLBACK : two users are inserted, the second one breaks a rule
        //                 (same email), so the first one is undone as well
        // Begin / Commit / Rollback are written out in full on purpose, so they are easy to read.
        public static string RunTransactionDemo()
        {
            StringBuilder report = new StringBuilder();

            using (SqlConnection con = Db.CreateConnection())
            {
                con.Open();

                // start clean, so the demo can be run again and again
                using (SqlCommand clean = new SqlCommand(
                    "DELETE FROM dbo.Users WHERE Username LIKE N'demo[_]%'", con))
                {
                    clean.ExecuteNonQuery();
                }

                // ----- 1. COMMIT -----
                report.AppendLine("1) COMMIT scenario");

                SqlTransaction tx = con.BeginTransaction();

                try
                {
                    InsertDemoUser(con, tx, "demo_commit_1", "demo_commit_1@example.com");
                    report.AppendLine("   inserted demo_commit_1");

                    InsertDemoUser(con, tx, "demo_commit_2", "demo_commit_2@example.com");
                    report.AppendLine("   inserted demo_commit_2");

                    tx.Commit();
                    report.AppendLine("   -> COMMIT: both users are saved.");
                }
                catch (SqlException ex)
                {
                    SafeRollback(tx);
                    report.AppendLine("   -> unexpected error, ROLLBACK: " + ex.Message);
                }
                finally
                {
                    tx.Dispose();
                }

                report.AppendLine("   users in the database now: " + CountDemoUsers(con, "demo_commit_"));
                report.AppendLine();

                // ----- 2. ROLLBACK -----
                report.AppendLine("2) ROLLBACK scenario");

                tx = con.BeginTransaction();

                try
                {
                    InsertDemoUser(con, tx, "demo_rollback_1", "demo_rollback@example.com");
                    report.AppendLine("   inserted demo_rollback_1");
                    report.AppendLine("   inside the transaction it is there: " +
                                      CountDemoUsers(con, tx, "demo_rollback_"));

                    // same email as the first one: the UNIQUE rule UQ_Users_Email refuses it
                    InsertDemoUser(con, tx, "demo_rollback_2", "demo_rollback@example.com");
                    report.AppendLine("   inserted demo_rollback_2 (this line should never appear)");

                    tx.Commit();
                }
                catch (SqlException ex)
                {
                    tx.Rollback();
                    report.AppendLine("   second insert failed (SQL error " + ex.Number + "): " +
                                      Db.FriendlyMessage(ex));
                    report.AppendLine("   -> ROLLBACK: the first insert is undone too.");
                }
                finally
                {
                    tx.Dispose();
                }

                report.AppendLine("   users in the database now: " + CountDemoUsers(con, "demo_rollback_"));
            }

            return report.ToString();
        }

        private static void InsertDemoUser(SqlConnection con, SqlTransaction tx, string username, string email)
        {
            const string sql =
                "INSERT INTO dbo.Users (Username, Password, Role, FullName, Email) " +
                "VALUES (@username, N'demo', N'Student', @fullName, @email)";

            using (SqlCommand cmd = NewCommand(con, tx, sql))
            {
                cmd.Parameters.Add("@username", SqlDbType.NVarChar, 20).Value = username;
                cmd.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = "Demo " + username;
                cmd.Parameters.Add("@email", SqlDbType.NVarChar, 100).Value = email;
                cmd.ExecuteNonQuery();
            }
        }

        // How many demo users start with this prefix (outside any transaction).
        private static int CountDemoUsers(SqlConnection con, string prefix)
        {
            return CountDemoUsers(con, null, prefix);
        }

        // tx = null means "no transaction"; a command inside a transaction must carry it.
        private static int CountDemoUsers(SqlConnection con, SqlTransaction tx, string prefix)
        {
            using (SqlCommand cmd = NewCommand(con, tx,
                "SELECT COUNT(*) FROM dbo.Users WHERE Username LIKE @pattern ESCAPE '\\'"))
            {
                cmd.Parameters.Add("@pattern", SqlDbType.NVarChar, 50).Value = prefix.Replace("_", "\\_") + "%";
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }
    }
}
