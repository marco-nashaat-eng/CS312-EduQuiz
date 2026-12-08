using System;
using System.Windows.Forms;

namespace EduQuizServer
{
    // Lets background code (the receive loops) change a control safely.
    public static class UiThread
    {
        public static void Post(Control control, Action action)
        {
            if (control == null || control.IsDisposed || control.Disposing)
                return;

            try
            {
                if (control.InvokeRequired)
                    control.BeginInvoke(action);    // another thread: queue it for the UI thread
                else
                    action();                       // already on the UI thread
            }
            catch (ObjectDisposedException)
            {
                // the window closed between the check and the call: nothing left to update
            }
            catch (InvalidOperationException)
            {
                // the window handle is gone (form closing): nothing left to update
            }
        }
    }
}
