using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EduQuizNet;
using Microsoft.Data.SqlClient;
using NetMessage = EduQuizNet.Message;

namespace QuizSystem
{
    // The ONE connection of the running EduQuiz program. The dashboards (admin, teacher, student)
    // attach to it, so the connection survives while the user moves between screens,
    // and it is closed when the dashboard closes (log out or exit).
    public static class LiveLink
    {
        public static readonly LiveClient Client = new LiveClient();

        // set by LoginForm right after a successful login
        public static UserAccount CurrentUser;

        // These two events are raised on the UI thread
        public static event Action<string> HistoryAdded;
        public static event Action StateUpdated;

        // everything sent and received since the dashboard opened (UI thread only)
        public static readonly List<string> History = new List<string>();

        private static Form dashboard;
        private static Action refresh;
        private static Action<string> status;
        private static SidebarButton button;
        private static LiveConnectionForm window;
        private static int unread = 0;

        static LiveLink()
        {
            // both events come from background threads: each handler hands over to the UI thread
            Client.MessageReceived += OnMessageReceived;
            Client.StateChanged += OnStateChanged;
        }

        // ---------- attach / detach (called by the dashboards) ----------

        // Adds the "Live hub" button to the dashboard's sidebar.
        //   refreshScreen : the dashboard's own method that reloads its numbers
        //   showStatus    : the dashboard's own status line
        public static void Attach(Form form, Panel sidebar, Point location, Action refreshScreen, Action<string> showStatus)
        {
            Detach();

            dashboard = form;
            refresh = refreshScreen;
            status = showStatus;
            unread = 0;

            button = new SidebarButton();
            button.Text = "Live hub";
            button.Size = new Size(194, 44);
            button.Location = location;
            button.Click += delegate { ShowWindow(); };
            sidebar.Controls.Add(button);

            form.FormClosed += DashboardClosed;
            UpdateButton();
        }

        private static void DashboardClosed(object sender, FormClosedEventArgs e)
        {
            Detach();
        }

        private static void Detach()
        {
            if (dashboard == null)
                return;

            dashboard.FormClosed -= DashboardClosed;

            if (window != null && !window.IsDisposed)
                window.Close();

            Task_Disconnect();

            window = null;
            button = null;
            refresh = null;
            status = null;
            dashboard = null;
            History.Clear();
        }

        private static void Task_Disconnect()
        {
            // the user logged out or closed the program: say goodbye to the server
            var ignored = Client.DisconnectAsync();
        }

        // ---------- the Live window ----------

        public static void ShowWindow()
        {
            if (window == null || window.IsDisposed)
            {
                window = new LiveConnectionForm();
                window.FormClosed += delegate { window = null; };
                window.Show(dashboard);
            }
            else
            {
                window.Activate();
            }

            unread = 0;
            UpdateButton();
        }

        // ---------- connect and send (UI thread) ----------

        public static System.Threading.Tasks.Task ConnectAsync(string host, int port)
        {
            UserAccount user = CurrentUser;

            if (user == null)
                throw new InvalidOperationException("Nobody is logged in.");

            return Client.ConnectAsync(host, port, user.Username, user.Role, user.FullName);
        }

        // Sends one line and records it. Never throws: a problem becomes a line in the history.
        public static async System.Threading.Tasks.Task<bool> SendAsync(string line)
        {
            if (!Client.IsConnected)
            {
                AddHistory("! Not connected - nothing was sent.");
                return false;
            }

            try
            {
                await Client.SendAsync(line);
                AddHistory("> " + line);
                return true;
            }
            catch (Exception ex)
            {
                AddHistory("! Send failed: " + NetErrors.FriendlyMessage(ex));
                return false;
            }
        }

        // A teacher opened or closed a quiz: tell the hub (silently does nothing when not connected).
        public static void SendQuizNotice(bool opened, string teacher, string subject)
        {
            if (!Client.IsConnected)
                return;

            var ignored = SendAsync(NetMessage.Build(opened ? Protocol.QuizOpened : Protocol.QuizClosed, teacher, subject));
        }

        // A student finished a quiz: tell the hub (silently does nothing when not connected).
        public static void SendResult(string student, string teacher, string subject, int score, int total)
        {
            if (!Client.IsConnected)
                return;

            var ignored = SendAsync(NetMessage.Build(Protocol.ResultSubmitted, student, teacher, subject,
                score.ToString(), total.ToString()));
        }

        public static void AddHistory(string text)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + text;

            History.Add(line);

            if (History.Count > 500)
                History.RemoveAt(0);

            Action<string> handler = HistoryAdded;

            if (handler != null)
                handler(line);
        }

        // ---------- events from the client (background threads) ----------

        private static void OnMessageReceived(NetMessage message)
        {
            UiThread.Post(dashboard, delegate { HandleMessage(message); });
        }

        private static void OnStateChanged(LiveState state, string text)
        {
            UiThread.Post(dashboard, delegate
            {
                AddHistory("* " + text);
                UpdateButton();

                Action handler = StateUpdated;

                if (handler != null)
                    handler();
            });
        }

        // ---------- what a message means for the person who is logged in (UI thread) ----------

        private static void HandleMessage(NetMessage m)
        {
            AddHistory("< " + Describe(m));

            UserAccount me = CurrentUser;

            if (me == null)
                return;

            switch (m.Command)
            {
                case Protocol.QuizOpened:
                case Protocol.QuizClosed:
                    // every student gets the notice, but only students enrolled with that teacher and subject care
                    if (me.Role == Protocol.RoleStudent && m.Fields.Length == 2 && IsMySubject(me.Username, m.Fields[0], m.Fields[1]))
                    {
                        string verb = m.Command == Protocol.QuizOpened ? " opened the " : " closed the ";
                        Notify(AppData.DisplayName(m.Fields[0]) + verb + m.Fields[1] + " quiz", true);
                    }
                    break;

                case Protocol.ResultSubmitted:
                    if ((me.Role == Protocol.RoleTeacher || me.Role == Protocol.RoleAdmin) && m.Fields.Length == 5)
                        Notify(AppData.DisplayName(m.Fields[0]) + " finished " + m.Fields[2] + ": " + m.Fields[3] + "/" + m.Fields[4], true);
                    break;

                case Protocol.Announce:
                    if (m.Fields.Length == 2)
                        Notify("Announcement from " + m.Fields[0] + ": " + m.Fields[1], false);
                    break;
            }
        }

        private static void Notify(string text, bool refreshScreen)
        {
            unread++;
            UpdateButton();

            if (status != null)
                status("Live: " + text);

            if (refreshScreen && refresh != null)
            {
                try
                {
                    refresh();                      // the dashboard reloads its numbers from the database
                }
                catch (SqlException ex)
                {
                    AddHistory("! Could not refresh the screen: " + Db.FriendlyMessage(ex));
                }
            }
        }

        private static bool IsMySubject(string student, string teacher, string subject)
        {
            try
            {
                foreach (Enrollment e in AppData.EnrollmentsOfStudent(student))
                {
                    if (string.Equals(e.TeacherUsername, teacher, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(e.Subject, subject, StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                return false;
            }
            catch (SqlException)
            {
                return true;                        // cannot check: better to refresh than to miss it
            }
        }

        private static string Describe(NetMessage m)
        {
            if (m.Fields.Length == 0)
                return m.Command;

            return m.Command + "|" + string.Join("|", m.Fields);
        }

        private static void UpdateButton()
        {
            if (button == null)
                return;

            if (unread > 0)
                button.Text = "Live hub (" + unread + " new)";
            else if (Client.IsConnected)
                button.Text = "Live hub - online";
            else
                button.Text = "Live hub";
        }
    }
}
