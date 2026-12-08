using System;

namespace EduQuizNet
{
    // The words and rules of the EduQuiz Live Hub protocol.
    // One message = one line of UTF-8 text ending with a newline, fields separated by '|'.
    //   example:  QUIZ_OPENED|teacher|C#
    public static class Protocol
    {
        public const int DefaultPort = 5050;
        public const int MaxLineBytes = 4096;           // a longer line is rejected (input validation)

        // client -> server
        public const string Hello = "HELLO";            // HELLO|username|role|full name
        public const string Ping = "PING";              // PING|text            -> PONG|text|time
        public const string Echo = "ECHO";              // ECHO|text            -> ECHO|text
        public const string Who = "WHO";                // WHO                  -> ONLINE|count|names
        public const string Bye = "BYE";                // BYE                  -> ACK|BYE, then the server closes
        public const string QuizOpened = "QUIZ_OPENED"; // QUIZ_OPENED|teacher|subject     (teachers only)
        public const string QuizClosed = "QUIZ_CLOSED"; // QUIZ_CLOSED|teacher|subject     (teachers only)
        public const string ResultSubmitted = "RESULT_SUBMITTED"; // RESULT_SUBMITTED|student|teacher|subject|score|total (students only)
        public const string Announce = "ANNOUNCE";      // ANNOUNCE|text        (admins only; the server can also send it)

        // server -> client
        public const string Welcome = "WELCOME";        // WELCOME|number of clients online
        public const string Pong = "PONG";
        public const string Online = "ONLINE";
        public const string Ack = "ACK";                // ACK|command|detail
        public const string Err = "ERR";                // ERR|command|reason
        public const string ServerStopping = "SERVER_STOPPING";
        public const string Kicked = "KICKED";

        public const string RoleAdmin = "Admin";
        public const string RoleTeacher = "Teacher";
        public const string RoleStudent = "Student";

        // 3 to 20 characters: letters, digits, '_', '.', '-'
        public static bool IsValidUsername(string text)
        {
            if (text == null || text.Length < 3 || text.Length > 20)
                return false;

            foreach (char c in text)
            {
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '.' && c != '-')
                    return false;
            }

            return true;
        }

        // Returns "Admin", "Teacher" or "Student" (any letter case accepted), or null when the role is unknown.
        public static string NormalizeRole(string role)
        {
            if (string.Equals(role, RoleAdmin, StringComparison.OrdinalIgnoreCase)) return RoleAdmin;
            if (string.Equals(role, RoleTeacher, StringComparison.OrdinalIgnoreCase)) return RoleTeacher;
            if (string.Equals(role, RoleStudent, StringComparison.OrdinalIgnoreCase)) return RoleStudent;
            return null;
        }
    }
}
