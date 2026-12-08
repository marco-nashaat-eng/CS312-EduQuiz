using System;
using System.Drawing;
using System.Net.Sockets;
using System.Windows.Forms;
using EduQuizNet;
using NetMessage = EduQuizNet.Message;

namespace QuizSystem
{
    // The window of the Live Hub client: server address, Connect / Disconnect, status,
    // a few test messages, and the list of everything sent and received.
    public class LiveConnectionForm : Form
    {
        private Label lblWho;
        private Label lblHost;
        private TextBox txtHost;
        private Label lblPort;
        private TextBox txtPort;
        private ModernButton btnConnect;
        private ModernButton btnDisconnect;
        private Label lblState;
        private ModernButton btnPing;
        private ModernButton btnWho;
        private TextBox txtMessage;
        private ModernButton btnEcho;
        private ModernButton btnAnnounce;
        private Label lblHistory;
        private ListBox lstHistory;
        private ModernButton btnClear;
        private ModernButton btnClose;

        private string lastProblem = null;              // why the last Connect failed (kept on screen)

        public LiveConnectionForm()
        {
            BuildControls();

            foreach (string line in LiveLink.History)
                lstHistory.Items.Add(line);

            ScrollToEnd();

            // both events are raised on the UI thread by LiveLink
            LiveLink.HistoryAdded += OnHistoryAdded;
            LiveLink.StateUpdated += RefreshState;
            FormClosed += delegate
            {
                LiveLink.HistoryAdded -= OnHistoryAdded;
                LiveLink.StateUpdated -= RefreshState;
            };

            RefreshState();
        }

        private void BuildControls()
        {
            Text = "Live hub";
            ClientSize = new Size(680, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.Background;
            Font = Theme.BodyFont;

            UserAccount me = LiveLink.CurrentUser;

            lblWho = new Label();
            lblWho.Font = Theme.HeadingFont;
            lblWho.ForeColor = Theme.TextDark;
            lblWho.AutoSize = true;
            lblWho.Location = new Point(20, 12);
            lblWho.Text = me == null ? "Live hub" : "Live hub - " + me.Username + " (" + me.Role + ")";

            lblHost = new Label();
            lblHost.Text = "Server:";
            lblHost.AutoSize = true;
            lblHost.Location = new Point(20, 56);

            txtHost = new TextBox();
            txtHost.Text = "127.0.0.1";
            txtHost.Location = new Point(80, 52);
            txtHost.Size = new Size(200, 28);

            lblPort = new Label();
            lblPort.Text = "Port:";
            lblPort.AutoSize = true;
            lblPort.Location = new Point(294, 56);

            txtPort = new TextBox();
            txtPort.Text = Protocol.DefaultPort.ToString();
            txtPort.Location = new Point(336, 52);
            txtPort.Size = new Size(70, 28);

            btnConnect = new ModernButton();
            btnConnect.Text = "Connect";
            btnConnect.Size = new Size(110, 34);
            btnConnect.Location = new Point(420, 49);
            btnConnect.Click += btnConnect_Click;

            btnDisconnect = new ModernButton();
            btnDisconnect.Text = "Disconnect";
            btnDisconnect.Kind = ButtonKind.Secondary;
            btnDisconnect.Size = new Size(120, 34);
            btnDisconnect.Location = new Point(540, 49);
            btnDisconnect.Click += btnDisconnect_Click;

            lblState = new Label();
            lblState.Font = Theme.BodyBoldFont;
            lblState.AutoSize = false;
            lblState.Location = new Point(20, 94);
            lblState.Size = new Size(640, 24);

            btnPing = new ModernButton();
            btnPing.Text = "Ping";
            btnPing.Kind = ButtonKind.Secondary;
            btnPing.Size = new Size(100, 34);
            btnPing.Location = new Point(20, 128);
            btnPing.Click += btnPing_Click;

            btnWho = new ModernButton();
            btnWho.Text = "Who is online";
            btnWho.Kind = ButtonKind.Secondary;
            btnWho.Size = new Size(150, 34);
            btnWho.Location = new Point(130, 128);
            btnWho.Click += btnWho_Click;

            txtMessage = new TextBox();
            txtMessage.MaxLength = 200;
            txtMessage.Location = new Point(20, 176);
            txtMessage.Size = new Size(420, 28);

            btnEcho = new ModernButton();
            btnEcho.Text = "Send echo";
            btnEcho.Size = new Size(110, 34);
            btnEcho.Location = new Point(450, 173);
            btnEcho.Click += btnEcho_Click;

            btnAnnounce = new ModernButton();
            btnAnnounce.Text = "Announce";
            btnAnnounce.Size = new Size(100, 34);
            btnAnnounce.Location = new Point(570, 173);
            btnAnnounce.Visible = (me != null && me.Role == Protocol.RoleAdmin);     // only admins may announce
            btnAnnounce.Click += btnAnnounce_Click;

            lblHistory = new Label();
            lblHistory.Text = "Messages  ( > sent   < received   * status   ! problem )";
            lblHistory.Font = Theme.SmallFont;
            lblHistory.ForeColor = Theme.TextMuted;
            lblHistory.AutoSize = true;
            lblHistory.Location = new Point(20, 216);

            lstHistory = new ListBox();
            lstHistory.Location = new Point(20, 238);
            lstHistory.Size = new Size(640, 258);
            lstHistory.HorizontalScrollbar = true;

            btnClear = new ModernButton();
            btnClear.Text = "Clear";
            btnClear.Kind = ButtonKind.Secondary;
            btnClear.Size = new Size(100, 34);
            btnClear.Location = new Point(20, 508);
            btnClear.Click += delegate { lstHistory.Items.Clear(); };

            btnClose = new ModernButton();
            btnClose.Text = "Close";
            btnClose.Kind = ButtonKind.Secondary;
            btnClose.Size = new Size(100, 34);
            btnClose.Location = new Point(560, 508);
            btnClose.Click += delegate { Close(); };

            Controls.AddRange(new Control[]
            {
                lblWho, lblHost, txtHost, lblPort, txtPort, btnConnect, btnDisconnect, lblState,
                btnPing, btnWho, txtMessage, btnEcho, btnAnnounce, lblHistory, lstHistory, btnClear, btnClose
            });
        }

        // ---------- buttons ----------

        private async void btnConnect_Click(object sender, EventArgs e)
        {
            int port;

            if (!int.TryParse(txtPort.Text.Trim(), out port))
            {
                lastProblem = "The port must be a number from 1 to 65535.";
                RefreshState();
                return;
            }

            lastProblem = null;
            btnConnect.Enabled = false;             // no second click while connecting

            try
            {
                await LiveLink.ConnectAsync(txtHost.Text, port);
            }
            catch (Exception ex)
            {
                // ArgumentException (bad address or port), TimeoutException, SocketException (refused...), ...
                lastProblem = NetErrors.FriendlyMessage(ex);
                LiveLink.AddHistory("! Could not connect: " + lastProblem);
            }
            finally
            {
                if (!IsDisposed)
                    RefreshState();
            }
        }

        private async void btnDisconnect_Click(object sender, EventArgs e)
        {
            lastProblem = null;
            await LiveLink.Client.DisconnectAsync();
        }

        private async void btnPing_Click(object sender, EventArgs e)
        {
            await LiveLink.SendAsync(NetMessage.Build(Protocol.Ping, "hello from " + Environment.MachineName));
        }

        private async void btnWho_Click(object sender, EventArgs e)
        {
            await LiveLink.SendAsync(NetMessage.Build(Protocol.Who));
        }

        private async void btnEcho_Click(object sender, EventArgs e)
        {
            string text = NetMessage.Clean(txtMessage.Text);

            if (text.Length == 0)
            {
                txtMessage.Focus();
                return;
            }

            if (await LiveLink.SendAsync(NetMessage.Build(Protocol.Echo, text)))
                txtMessage.Clear();
        }

        private async void btnAnnounce_Click(object sender, EventArgs e)
        {
            string text = NetMessage.Clean(txtMessage.Text);

            if (text.Length == 0)
            {
                txtMessage.Focus();
                return;
            }

            if (await LiveLink.SendAsync(NetMessage.Build(Protocol.Announce, text)))
                txtMessage.Clear();
        }

        // ---------- updates (UI thread) ----------

        private void OnHistoryAdded(string line)
        {
            lstHistory.Items.Add(line);

            if (lstHistory.Items.Count > 500)
                lstHistory.Items.RemoveAt(0);

            ScrollToEnd();
        }

        private void ScrollToEnd()
        {
            if (lstHistory.Items.Count > 0)
                lstHistory.TopIndex = lstHistory.Items.Count - 1;
        }

        private void RefreshState()
        {
            LiveState state = LiveLink.Client.State;

            if (state == LiveState.Connected)
            {
                lblState.Text = "Status: Connected";
                lblState.ForeColor = Theme.Success;
            }
            else if (state == LiveState.Connecting)
            {
                lblState.Text = "Status: Connecting...";
                lblState.ForeColor = Theme.Warning;
            }
            else if (lastProblem != null)
            {
                lblState.Text = "Status: Not connected - " + lastProblem;
                lblState.ForeColor = Theme.Danger;
            }
            else
            {
                lblState.Text = "Status: Disconnected";
                lblState.ForeColor = Theme.TextMuted;
            }

            bool connected = (state == LiveState.Connected);
            bool idle = (state == LiveState.Disconnected);

            btnConnect.Enabled = idle;
            txtHost.Enabled = idle;
            txtPort.Enabled = idle;
            btnDisconnect.Enabled = connected;
            btnPing.Enabled = connected;
            btnWho.Enabled = connected;
            btnEcho.Enabled = connected;
            btnAnnounce.Enabled = connected;
        }
    }
}
