namespace QuizSystem
{
    public static partial class AppData
    {
        public const double PassMark = 50;

        // ---------- Subject and quiz management ----------

        // The status shown in pills: No quiz yet / Closed / Quiz ready / Needs N more
        public static string QuizStatusText(string teacher, string subject)
        {
            QuizConfig quiz = FindQuiz(teacher, subject);

            if (quiz == null)
                return "No quiz yet";

            if (!quiz.IsOpen)
                return "Closed";

            int have = CountQuestions(teacher, subject);

            if (have >= quiz.QuestionCount)
                return "Quiz ready";

            return "Needs " + (quiz.QuestionCount - have) + " more";
        }
    }
}
