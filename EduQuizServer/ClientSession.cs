using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EduQuizServer
{
    // Everything the server knows about ONE connected client.
    public sealed class ClientSession
    {
        private static int nextId = 0;

        // Only one send at a time per client: two tasks writing to the same stream
        // at once would mix their bytes. The gate makes them take turns.
        private readonly SemaphoreSlim writeGate = new SemaphoreSlim(1, 1);

        private int messagesIn = 0;
        private int messagesOut = 0;

        public int Id { get; private set; }
        public TcpClient Tcp { get; private set; }
        public NetworkStream Stream { get; private set; }
        public string Endpoint { get; private set; }
        public DateTime ConnectedAt { get; private set; }

        // filled by the HELLO message
        public string Username { get; private set; }
        public string Role { get; private set; }
        public string FullName { get; private set; }

        public bool IsIntroduced
        {
            get { return Username != null; }
        }

        public int MessagesIn
        {
            get { return Volatile.Read(ref messagesIn); }
        }

        public int MessagesOut
        {
            get { return Volatile.Read(ref messagesOut); }
        }

        public ClientSession(TcpClient tcp)
        {
            Tcp = tcp;
            tcp.NoDelay = true;                     // small messages are sent at once
            Stream = tcp.GetStream();
            Endpoint = tcp.Client.RemoteEndPoint.ToString();
            ConnectedAt = DateTime.Now;
            Id = Interlocked.Increment(ref nextId);
        }

        public void Introduce(string username, string role, string fullName)
        {
            Username = username;
            Role = role;
            FullName = fullName;
        }

        public void CountIn()
        {
            Interlocked.Increment(ref messagesIn);
        }

        // Sends one line (the newline is added here).
        public async Task SendAsync(string line)
        {
            byte[] data = Encoding.UTF8.GetBytes(line + "\n");

            await writeGate.WaitAsync().ConfigureAwait(false);

            try
            {
                await Stream.WriteAsync(data, 0, data.Length).ConfigureAwait(false);
                Interlocked.Increment(ref messagesOut);
            }
            finally
            {
                writeGate.Release();
            }
        }

        // Closing the stream also wakes up a ReadAsync that is waiting for data (it throws), which ends the receive loop.
        public void Close()
        {
            try
            {
                Stream.Close();
                Tcp.Close();
            }
            catch (Exception)
            {
                // the connection was already broken or closed: there is nothing more to release
            }
        }
    }
}
