using System;
using System.Windows.Forms;

namespace QuizSystem
{
    // Lets background code (a Task, a network loop) change a control safely.
    // Controls may only be touched by the UI thread, so a worker thread hands the
    // work over with BeginInvoke and the UI thread runs it when it is free.
    public static class UiThread
    {
        public static void Post(Control control, Action action)
        {
            if (control == null || control.IsDisposed || control.Disposing)
                return;

            try
            {
                if (control.InvokeRequired)
                    control.BeginInvoke(action);    // called from another thread: queue it for the UI thread
                else
                    action();                       // already on the UI thread: run it now
            }
            catch (ObjectDisposedException)
            {
                // the window closed between the check above and the call: nothing left to update
            }
            catch (InvalidOperationException)
            {
                // the window handle is gone (form closing): nothing left to update
            }
        }
    }
}