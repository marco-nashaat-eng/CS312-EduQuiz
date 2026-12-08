using System;
using System.Text;

namespace EduQuizNet
{
    // One parsed message: a command word and its fields.
    public sealed class Message
    {
        public string Command { get; private set; }
        public string[] Fields { get; private set; }

        // Turns "QUIZ_OPENED|teacher|C#" into a Message.
        // Returns null and sets `error` when the line is not a valid message.
        public static Message Parse(string line, out string error)
        {
            error = null;

            if (line == null || line.Trim().Length == 0)
            {
                error = "empty message";
                return null;
            }

            string[] parts = line.Trim().Split('|');
            string command = parts[0].Trim().ToUpperInvariant();

            if (command.Length == 0 || command.Length > 20 || !IsCommandWord(command))
            {
                error = "invalid command";
                return null;
            }

            string[] fields = new string[parts.Length - 1];

            for (int i = 1; i < parts.Length; i++)
                fields[i - 1] = parts[i].Trim();

            Message message = new Message();
            message.Command = command;
            message.Fields = fields;
            return message;
        }

        // Builds one line: the command and the cleaned fields joined with '|'. No newline at the end.
        public static string Build(string command, params string[] fields)
        {
            StringBuilder sb = new StringBuilder(command);

            foreach (string field in fields)
            {
                sb.Append('|');
                sb.Append(Clean(field));
            }

            return sb.ToString();
        }

        // User text must not contain the separator or a line break, and is limited to 200 characters.
        public static string Clean(string text)
        {
            if (text == null)
                return "";

            string cleaned = text.Replace('|', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

            return cleaned.Length > 200 ? cleaned.Substring(0, 200) : cleaned;
        }

        private static bool IsCommandWord(string text)
        {
            foreach (char c in text)
            {
                if ((c < 'A' || c > 'Z') && c != '_')
                    return false;
            }

            return true;
        }
    }
}
