using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EduQuizNet;
using NetMessage = EduQuizNet.Message;

namespace QuizSystem
{
    public enum LiveState
    {
        Disconnected,
        Connecting,
        Connected
    }

    // The network client of EduQuiz: connects to the Live Hub, reads messages in the background
    // and sends lines. It never touches a control: its events come from background threads,
    // and the code that listens must hand the work to the UI thread (UiThread.Post).
    public sealed class LiveClient
    {
        private readonly object stateLock = new object();
        private readonly SemaphoreSlim writeGate = new SemaphoreSlim(1, 1);    // one send at a time

        private TcpClient tcp;
        private NetworkStream stream;
        private CancellationTokenSource cts;
        private volatile LiveState state = LiveState.Disconnected;

        public event Action<LiveState, string> StateChanged;
        public event Action<NetMessage> MessageReceived;

        public LiveState State
        {
            get { return state; }
        }

        public bool IsConnected
        {
            get { return state == LiveState.Connected; }
        }

        // ---------- connect ----------

        // Throws ArgumentException (bad address or port), TimeoutException, SocketException (refused, not found...).
        // The window shows NetErrors.FriendlyMessage(ex).
        public async Task ConnectAsync(string host, int port, string username, string role, string fullName)
        {
            host = (host ?? "").Trim();

            if (host.Length == 0 || Uri.CheckHostName(host) == UriHostNameType.Unknown)
                throw new ArgumentException("The server address is not valid.");

            if (port < 1 || port > 65535)
                throw new ArgumentException("The port must be a number from 1 to 65535.");

            lock (stateLock)
            {
                if (state != LiveState.Disconnected)
                    throw new InvalidOperationException("Already connected (or connecting).");

                state = LiveState.Connecting;
            }

            RaiseState(LiveState.Connecting, "Connecting to " + host + ":" + port + "...");

            TcpClient newTcp = new TcpClient();

            try
            {
                Task connect = newTcp.ConnectAsync(host, port);
                Task finished = await Task.WhenAny(connect, Task.Delay(5000));

                if (finished != connect)
                {
                    newTcp.Close();
                    throw new TimeoutException("The server did not answer within 5 seconds.");
                }

                await connect;                      // rethrows SocketException when the connection failed
            }
            catch (Exception)
            {
                newTcp.Close();
                lock (stateLock)
                {
                    state = LiveState.Disconnected;
                }

                RaiseState(LiveState.Disconnected, "Not connected.");
                throw;                              // the window explains it to the user
            }

            newTcp.NoDelay = true;
            NetworkStream newStream = newTcp.GetStream();
            CancellationTokenSource newCts = new CancellationTokenSource();

            lock (stateLock)
            {
                tcp = newTcp;
                stream = newStream;
                cts = newCts;
                state = LiveState.Connected;
            }

            RaiseState(LiveState.Connected, "Connected to " + host + ":" + port);

            CancellationToken token = newCts.Token;
            Task ignored = Task.Run(() => ReceiveLoopAsync(newTcp, newStream, token));

            try
            {
                await SendAsync(NetMessage.Build(Protocol.Hello, username, role, fullName));
            }
            catch (Exception)
            {
                FinishConnection(newTcp, "Could not introduce this user to the server.");
                throw;
            }
        }

        // ---------- sending ----------

        // Sends one line (the newline is added here). Throws InvalidOperationException when not connected.
        public async Task SendAsync(string line)
        {
            NetworkStream target = stream;

            if (target == null || state != LiveState.Connected)
                throw new InvalidOperationException("Not connected to the server.");

            await WriteAsync(target, line);
        }

        private async Task WriteAsync(NetworkStream target, string line)
        {
            byte[] data = Encoding.UTF8.GetBytes(line + "\n");

            await writeGate.WaitAsync().ConfigureAwait(false);

            try
            {
                await target.WriteAsync(data, 0, data.Length).ConfigureAwait(false);
            }
            finally
            {
                writeGate.Release();
            }
        }

        // ---------- receiving (background thread) ----------

        private async Task ReceiveLoopAsync(TcpClient myTcp, NetworkStream myStream, CancellationToken token)
        {
            LineFramer framer = new LineFramer();
            byte[] buffer = new byte[1024];
            string reason = "Disconnected.";
            string serverSaid = null;               // set when the server announces why it is leaving

            try
            {
                while (!token.IsCancellationRequested)
                {
                    int read = await myStream.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);

                    if (read == 0)
                    {
                        reason = serverSaid ?? "The server closed the connection.";    // zero bytes = the other side closed
                        break;
                    }

                    foreach (string line in framer.Append(buffer, read))
                    {
                        string error;
                        NetMessage message = NetMessage.Parse(line, out error);

                        if (message == null)
                            continue;               // ignore a line we cannot understand

                        if (message.Command == Protocol.ServerStopping)
                            serverSaid = "The server is stopping.";
                        else if (message.Command == Protocol.Kicked)
                            serverSaid = "The server disconnected you.";

                        Action<NetMessage> handler = MessageReceived;

                        if (handler != null)
                            handler(message);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // we are disconnecting on purpose: normal
            }
            catch (ObjectDisposedException)
            {
                // the connection was closed by DisconnectAsync: normal
            }
            catch (IOException ex)
            {
                reason = NetErrors.FriendlyMessage(ex);
            }
            catch (InvalidDataException ex)
            {
                reason = NetErrors.FriendlyMessage(ex);
            }
            catch (Exception ex)
            {
                reason = "Unexpected network error: " + ex.Message;
            }
            finally
            {
                FinishConnection(myTcp, reason);
            }
        }

        // The connection ended by itself (server closed, network lost). Does nothing when
        // DisconnectAsync already handled it, so the event is raised exactly once.
        private void FinishConnection(TcpClient ended, string reason)
        {
            lock (stateLock)
            {
                if (tcp != ended)
                    return;

                tcp = null;
                stream = null;
                state = LiveState.Disconnected;

                if (cts != null)
                {
                    cts.Cancel();
                    cts.Dispose();
                    cts = null;
                }
            }

            ended.Close();
            RaiseState(LiveState.Disconnected, reason);
        }

        // ---------- disconnect (the user clicked Disconnect, or logged out) ----------

        public async Task DisconnectAsync()
        {
            TcpClient oldTcp;
            NetworkStream oldStream;
            CancellationTokenSource oldCts;

            lock (stateLock)
            {
                if (tcp == null)
                    return;

                oldTcp = tcp;
                oldStream = stream;
                oldCts = cts;
                tcp = null;
                stream = null;
                cts = null;
                state = LiveState.Disconnected;
            }

            try
            {
                await WriteAsync(oldStream, Protocol.Bye);      // polite goodbye
            }
            catch (Exception)
            {
                // the connection is already broken: closing it below is all that is left to do
            }

            oldCts.Cancel();
            oldStream.Close();                      // wakes the receive loop: it ends quietly
            oldTcp.Close();
            oldCts.Dispose();

            RaiseState(LiveState.Disconnected, "Disconnected.");
        }

        private void RaiseState(LiveState newState, string text)
        {
            Action<LiveState, string> handler = StateChanged;

            if (handler != null)
                handler(newState, text);
        }
    }
}
