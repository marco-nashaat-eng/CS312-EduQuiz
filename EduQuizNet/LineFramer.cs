using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EduQuizNet
{
    // TCP is a stream of bytes with NO message borders: two sends can arrive as one read,
    // and one send can arrive in two reads. This class puts the borders back:
    // it keeps the bytes of an unfinished line and hands out each line when its '\n' arrives.
    public sealed class LineFramer
    {
        private readonly List<byte> pending = new List<byte>();

        // Feed it the bytes of one ReadAsync. Returns every COMPLETE line found (usually 0 or 1).
        // Throws InvalidDataException when a line grows beyond Protocol.MaxLineBytes.
        public List<string> Append(byte[] buffer, int count)
        {
            List<string> lines = new List<string>();

            for (int i = 0; i < count; i++)
            {
                byte b = buffer[i];

                if (b == (byte)'\n')
                {
                    lines.Add(Encoding.UTF8.GetString(pending.ToArray()).TrimEnd('\r'));
                    pending.Clear();
                }
                else
                {
                    pending.Add(b);

                    if (pending.Count > Protocol.MaxLineBytes)
                    {
                        pending.Clear();
                        throw new InvalidDataException("a line is longer than " + Protocol.MaxLineBytes + " bytes");
                    }
                }
            }

            return lines;
        }
    }
}
