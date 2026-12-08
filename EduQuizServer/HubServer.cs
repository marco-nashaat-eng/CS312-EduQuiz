using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using EduQuizNet;

namespace EduQuizServer
{
    // A read-only copy of what the client list shows (safe to hand to the window)
    public sealed class ClientInfo
    {
        public int Id;
        public string Username;
        public string Role;
        public string FullName;
        public string Endpoint;
        public DateTime ConnectedAt;
        public int MessagesIn;
        public int MessagesOut;
    }

    // The Live Hub: accepts any number of clients, reads their messages, answers them,
    // and forwards quiz notices. It never touches a control and never touches the database.
    // Every await uses ConfigureAwait(false): this class does not need the UI thread, so it never waits for it.
    public sealed class HubServer
    {
        private readonly List<ClientSession> sessions = new List<ClientSession>();
        private readonly object sessionsLock = new object();     // guards `sessions` (many threads use it)

        private TcpListener listener;
        private CancellationTokenSource cts;
        private Task acceptTask;
        private volatile bool running = false;

        // These events are raised from background threads. The window must use UiThread.Post.
        public event Action<string> LogMessage;
        public event Action ClientsChanged;

        public bool IsRunning
        {
            get { return running; }
        }

        public string ListeningOn { get; private set; }

        // ---------- start and stop ----------

        // Throws SocketException when the port is busy: the window shows NetErrors.FriendlyMessage.
        public void Start(int port, bool allowLan)
        {
            if (running)
                return;

            IPAddress address = allowLan ? IPAddress.Any : IPAddress.Loopback;
            TcpListener newListener = new TcpListener(address, port);
            newListener.Start();

            if (cts != null)
                cts.Dispose();                      // the previous run is completely over

            cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;

            listener = newListener;
            running = true;
            ListeningOn = address + ":" + port;
            Log("Server started. Listening on " + ListeningOn);

            acceptTask = Task.Run(() => AcceptLoopAsync(newListener, token));
        }

        // Graceful shutdown: tell every client, close every connection, stop listening.
        public async Task StopAsync()
        {
            if (!running)
                return;

            running = false;
            Log("Stopping the server...");

            cts.Cancel();                           // the loops see it at their next check

            try
            {
                listener.Stop();                    // wakes the accept loop (it throws and exits)
            }
            catch (SocketException ex)
            {
                Log("Listener stop problem: " + NetErrors.FriendlyMessage(ex));
            }

            ClientSession[] all = Snapshot(s => true);

            await Task.WhenAll(all.Select(s => TrySendAsync(s, Protocol.ServerStopping))).ConfigureAwait(false);

            foreach (ClientSession session in all)
                session.Close();                    // this also ends each receive loop

            lock (sessionsLock)
            {
                sessions.Clear();
            }

            if (acceptTask != null)
                await Task.WhenAny(acceptTask, Task.Delay(2000)).ConfigureAwait(false);

            ListeningOn = null;
            RaiseClientsChanged();
            Log("Server stopped.");
        }

        // ---------- accepting clients ----------

        private async Task AcceptLoopAsync(TcpListener tcpListener, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient tcp;

                try
                {
                    tcp = await tcpListener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    break;                          // the listener was stopped
                }
                catch (InvalidOperationException)
                {
                    break;                          // the listener is not started any more
                }
                catch (SocketException ex)
                {
                    if (token.IsCancellationRequested)
                        break;

                    Log("Accept failed: " + NetErrors.FriendlyMessage(ex));
                    await Task.Delay(200).ConfigureAwait(false);     // never spin in a tight loop
                    continue;
                }

                ClientSession session;

                try
                {
                    session = new ClientSession(tcp);
                }
                catch (Exception ex)
                {
                    // the client vanished right after connecting: it must not stop the server
                    Log("A client left during connect: " + NetErrors.FriendlyMessage(ex));
                    tcp.Close();
                    continue;
                }

                lock (sessionsLock)
                {
                    sessions.Add(session);
                }

                Log("Client connected from " + session.Endpoint);
                RaiseClientsChanged();

                Task ignored = Task.Run(() => HandleClientAsync(session, token));    // one receive loop per client
            }
        }

        // ---------- one receive loop per client ----------

        private async Task HandleClientAsync(ClientSession session, CancellationToken token)
        {
            LineFramer framer = new LineFramer();
            byte[] buffer = new byte[1024];
            bool keepGoing = true;

            try
            {
                while (keepGoing && !token.IsCancellationRequested)
                {
                    int read = await session.Stream.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);

                    if (read == 0)
                    {
                        Log(Who(session) + " closed the connection.");     // zero bytes = the other side closed
                        break;
                    }

                    foreach (string line in framer.Append(buffer, read))
                    {
                        keepGoing = await HandleLineAsync(session, line).ConfigureAwait(false);

                        if (!keepGoing)
                            break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // the server is stopping: normal
            }
            catch (ObjectDisposedException)
            {
                // the connection was closed by Stop or by "Disconnect selected": normal
            }
            catch (InvalidDataException ex)
            {
                Log(Who(session) + " sent invalid data: " + ex.Message);
                await TrySendAsync(session, Message.Build(Protocol.Err, "LINE", ex.Message)).ConfigureAwait(false);
            }
            catch (IOException ex)
            {
                Log(Who(session) + " - " + NetErrors.FriendlyMessage(ex));
            }
            catch (SocketException ex)
            {
                Log(Who(session) + " - " + NetErrors.FriendlyMessage(ex));
            }
            catch (Exception ex)
            {
                // one bad client must never stop the others
                Log("Unexpected error with " + Who(session) + ": " + ex.Message);
            }
            finally
            {
                RemoveSession(session);
                session.Close();
            }
        }

        // Handles one complete line. Returns false when the client should be disconnected.
        private async Task<bool> HandleLineAsync(ClientSession s, string line)
        {
            s.CountIn();
            Log(Who(s) + " > " + line);

            string error;
            Message m = Message.Parse(line, out error);

            if (m == null)
            {
                await Reply(s, Protocol.Err, "?", error).ConfigureAwait(false);
                return true;
            }

            if (!s.IsIntroduced && m.Command != Protocol.Hello && m.Command != Protocol.Bye)
            {
                await Reply(s, Protocol.Err, m.Command, "send HELLO first").ConfigureAwait(false);
                return true;
            }

            switch (m.Command)
            {
                case Protocol.Hello:
                    await HandleHelloAsync(s, m).ConfigureAwait(false);
                    return true;

                case Protocol.Ping:
                    string pingText = m.Fields.Length > 0 ? m.Fields[0] : "";
                    await Reply(s, Protocol.Pong, pingText, DateTime.Now.ToString("HH:mm:ss")).ConfigureAwait(false);
                    return true;

                case Protocol.Echo:
                    string echoText = m.Fields.Length > 0 ? m.Fields[0] : "";
                    await Reply(s, Protocol.Echo, echoText).ConfigureAwait(false);
                    return true;

                case Protocol.Who:
                    await HandleWhoAsync(s).ConfigureAwait(false);
                    return true;

                case Protocol.QuizOpened:
                case Protocol.QuizClosed:
                    await HandleQuizNoticeAsync(s, m).ConfigureAwait(false);
                    return true;

                case Protocol.ResultSubmitted:
                    await HandleResultAsync(s, m).ConfigureAwait(false);
                    return true;

                case Protocol.Announce:
                    await HandleAnnounceAsync(s, m).ConfigureAwait(false);
                    return true;

                case Protocol.Bye:
                    await Reply(s, Protocol.Ack, Protocol.Bye).ConfigureAwait(false);
                    return false;

                default:
                    await Reply(s, Protocol.Err, m.Command, "unknown command").ConfigureAwait(false);
                    return true;
            }
        }

        // ---------- the commands ----------

        private async Task HandleHelloAsync(ClientSession s, Message m)
        {
            if (s.IsIntroduced)
            {
                await Reply(s, Protocol.Err, Protocol.Hello, "already introduced").ConfigureAwait(false);
                return;
            }

            if (m.Fields.Length != 3)
            {
                await Reply(s, Protocol.Err, Protocol.Hello, "usage: HELLO|username|role|full name").ConfigureAwait(false);
                return;
            }

            string username = m.Fields[0];
            string role = Protocol.NormalizeRole(m.Fields[1]);
            string fullName = m.Fields[2];

            if (!Protocol.IsValidUsername(username))
            {
                await Reply(s, Protocol.Err, Protocol.Hello, "username must be 3 to 20 letters, digits or _ . -").ConfigureAwait(false);
                return;
            }

            if (role == null)
            {
                await Reply(s, Protocol.Err, Protocol.Hello, "role must be Admin, Teacher or Student").ConfigureAwait(false);
                return;
            }

            if (fullName.Length == 0 || fullName.Length > 50)
            {
                await Reply(s, Protocol.Err, Protocol.Hello, "full name must be 1 to 50 characters").ConfigureAwait(false);
                return;
            }

            int count;

            lock (sessionsLock)
            {
                s.Introduce(username, role, fullName);
                count = sessions.Count(x => x.IsIntroduced);
            }

            await Reply(s, Protocol.Welcome, count.ToString()).ConfigureAwait(false);
            Log(username + " (" + role + ") joined from " + s.Endpoint);
            RaiseClientsChanged();
        }

        private async Task HandleWhoAsync(ClientSession s)
        {
            ClientSession[] online = Snapshot(x => x.IsIntroduced);
            string names = string.Join(",", online.Select(x => x.Username + "(" + x.Role + ")"));
            await Reply(s, Protocol.Online, online.Length.ToString(), names).ConfigureAwait(false);
        }

        // A teacher opened or closed a quiz: every student is told (each student's program filters by enrollment).
        private async Task HandleQuizNoticeAsync(ClientSession s, Message m)
        {
            if (s.Role != Protocol.RoleTeacher)
            {
                await Reply(s, Protocol.Err, m.Command, "only teachers can send this").ConfigureAwait(false);
                return;
            }

            if (m.Fields.Length != 2 || m.Fields[1].Length == 0 || m.Fields[1].Length > 50)
            {
                await Reply(s, Protocol.Err, m.Command, "usage: " + m.Command + "|teacher|subject").ConfigureAwait(false);
                return;
            }

            if (!string.Equals(m.Fields[0], s.Username, StringComparison.OrdinalIgnoreCase))
            {
                await Reply(s, Protocol.Err, m.Command, "the teacher must be your own username").ConfigureAwait(false);
                return;
            }

            string outgoing = Message.Build(m.Command, s.Username, m.Fields[1]);
            int delivered = await BroadcastAsync(outgoing, x => x.IsIntroduced && x.Role == Protocol.RoleStudent).ConfigureAwait(false);

            await Reply(s, Protocol.Ack, m.Command, delivered.ToString()).ConfigureAwait(false);
        }

        // A student finished a quiz: only that quiz's teacher and the admins are told.
        private async Task HandleResultAsync(ClientSession s, Message m)
        {
            if (s.Role != Protocol.RoleStudent)
            {
                await Reply(s, Protocol.Err, m.Command, "only students can send this").ConfigureAwait(false);
                return;
            }

            int score, total;

            if (m.Fields.Length != 5
                || !string.Equals(m.Fields[0], s.Username, StringComparison.OrdinalIgnoreCase)
                || !Protocol.IsValidUsername(m.Fields[1])
                || m.Fields[2].Length == 0 || m.Fields[2].Length > 50
                || !int.TryParse(m.Fields[3], out score)
                || !int.TryParse(m.Fields[4], out total)
                || total < 1 || score < 0 || score > total)
            {
                await Reply(s, Protocol.Err, m.Command, "usage: RESULT_SUBMITTED|yourname|teacher|subject|score|total").ConfigureAwait(false);
                return;
            }

            string teacher = m.Fields[1];
            string outgoing = Message.Build(m.Command, s.Username, teacher, m.Fields[2], m.Fields[3], m.Fields[4]);

            int delivered = await BroadcastAsync(outgoing, x => x.IsIntroduced &&
                (x.Role == Protocol.RoleAdmin ||
                 (x.Role == Protocol.RoleTeacher && string.Equals(x.Username, teacher, StringComparison.OrdinalIgnoreCase)))).ConfigureAwait(false);

            await Reply(s, Protocol.Ack, m.Command, delivered.ToString()).ConfigureAwait(false);
        }

        private async Task HandleAnnounceAsync(ClientSession s, Message m)
        {
            if (s.Role != Protocol.RoleAdmin)
            {
                await Reply(s, Protocol.Err, m.Command, "only admins can announce").ConfigureAwait(false);
                return;
            }

            if (m.Fields.Length != 1 || m.Fields[0].Length == 0)
            {
                await Reply(s, Protocol.Err, m.Command, "usage: ANNOUNCE|text").ConfigureAwait(false);
                return;
            }

            int delivered = await BroadcastAsync(Message.Build(Protocol.Announce, s.Username, m.Fields[0]), x => x.IsIntroduced).ConfigureAwait(false);
            await Reply(s, Protocol.Ack, m.Command, delivered.ToString()).ConfigureAwait(false);
        }

        // ---------- called by the server window ----------

        // The operator's announcement: broadcast to every introduced client. Returns how many received it.
        public Task<int> AnnounceAsync(string text)
        {
            return BroadcastAsync(Message.Build(Protocol.Announce, "Server", text), x => x.IsIntroduced);
        }

        public async Task DisconnectAsync(int sessionId)
        {
            ClientSession target = Snapshot(x => x.Id == sessionId).FirstOrDefault();

            if (target == null)
                return;

            Log("Disconnecting " + Who(target) + " (requested by the operator).");
            await TrySendAsync(target, Protocol.Kicked).ConfigureAwait(false);
            target.Close();                         // its receive loop ends and removes it from the list
        }

        public List<ClientInfo> GetClients()
        {
            List<ClientInfo> result = new List<ClientInfo>();

            lock (sessionsLock)
            {
                foreach (ClientSession s in sessions)
                {
                    ClientInfo info = new ClientInfo();
                    info.Id = s.Id;
                    info.Username = s.Username;
                    info.Role = s.Role;
                    info.FullName = s.FullName;
                    info.Endpoint = s.Endpoint;
                    info.ConnectedAt = s.ConnectedAt;
                    info.MessagesIn = s.MessagesIn;
                    info.MessagesOut = s.MessagesOut;
                    result.Add(info);
                }
            }

            return result;
        }

        // ---------- helpers ----------

        // Copies the matching sessions while holding the lock. Sending happens AFTER the lock is released,
        // because `await` is not allowed inside a lock and a slow client must never freeze the others.
        private ClientSession[] Snapshot(Func<ClientSession, bool> filter)
        {
            lock (sessionsLock)
            {
                return sessions.Where(filter).ToArray();
            }
        }

        private async Task<int> BroadcastAsync(string line, Func<ClientSession, bool> filter)
        {
            ClientSession[] targets = Snapshot(filter);
            bool[] results = await Task.WhenAll(targets.Select(t => TrySendAsync(t, line))).ConfigureAwait(false);
            return results.Count(ok => ok);
        }

        // Sends one line; a failing client is logged and disconnected, never an exception for the caller.
        private async Task<bool> TrySendAsync(ClientSession target, string line)
        {
            try
            {
                await target.SendAsync(line).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                Log("Could not send to " + Who(target) + ": " + NetErrors.FriendlyMessage(ex));
                target.Close();
                return false;
            }
        }

        private Task Reply(ClientSession s, string command, params string[] fields)
        {
            return TrySendAsync(s, Message.Build(command, fields));
        }

        private void RemoveSession(ClientSession session)
        {
            bool removed;

            lock (sessionsLock)
            {
                removed = sessions.Remove(session);
            }

            if (removed)
            {
                Log(Who(session) + " disconnected.");
                RaiseClientsChanged();
            }
        }

        private static string Who(ClientSession s)
        {
            return s.Username != null ? s.Username : "client " + s.Endpoint;
        }

        private void Log(string text)
        {
            Action<string> handler = LogMessage;

            if (handler != null)
                handler(DateTime.Now.ToString("HH:mm:ss") + "  " + text);
        }

        private void RaiseClientsChanged()
        {
            Action handler = ClientsChanged;

            if (handler != null)
                handler();
        }
    }
}
