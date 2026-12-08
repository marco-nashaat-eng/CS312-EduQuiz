using System;
using System.IO;
using System.Net.Sockets;

namespace EduQuizNet
{
    // Turns network exceptions into short sentences a user can understand
    // (the same idea as Db.FriendlyMessage for SqlException).
    public static class NetErrors
    {
        public static string FriendlyMessage(Exception ex)
        {
            SocketException socket = ex as SocketException;

            if (socket == null)
            {
                IOException io = ex as IOException;

                if (io != null)
                    socket = io.InnerException as SocketException;      // a broken read/write wraps the real error
            }

            if (socket != null)
                return FriendlySocketMessage(socket);

            if (ex is OperationCanceledException)
                return "The operation was cancelled.";

            if (ex is ObjectDisposedException)
                return "The connection was already closed.";

            if (ex is InvalidDataException)
                return "Invalid data received: " + ex.Message + ".";

            if (ex is IOException)
                return "The connection was lost: " + ex.Message;

            return ex.Message;
        }

        private static string FriendlySocketMessage(SocketException ex)
        {
            switch (ex.SocketErrorCode)
            {
                case SocketError.ConnectionRefused:
                    return "The server refused the connection. Is it running on this port?";
                case SocketError.TimedOut:
                    return "The connection timed out. The server did not answer.";

                case SocketError.HostNotFound:
                case SocketError.NoData:
                    return "The server address could not be found.";

                case SocketError.NetworkUnreachable:
                case SocketError.HostUnreachable:
                    return "The network or the server computer cannot be reached.";

                case SocketError.AddressAlreadyInUse:
                    return "This port is already used by another program. Choose a different port.";

                case SocketError.AccessDenied:
                    return "Access to this port was denied (firewall or permissions).";

                case SocketError.ConnectionReset:
                case SocketError.ConnectionAborted:
                case SocketError.Shutdown:
                    return "The connection was closed by the other side.";

                case SocketError.OperationAborted:
                case SocketError.Interrupted:
                    return "The operation was cancelled.";

                default:
                    return "Network error (" + ex.SocketErrorCode + "): " + ex.Message;
            }
        }
    }
}
