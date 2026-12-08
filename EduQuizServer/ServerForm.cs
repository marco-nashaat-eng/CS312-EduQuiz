using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net.Sockets;
using System.Windows.Forms;
using EduQuizNet;

namespace EduQuizServer
{
    // The window of the Live Hub: Start / Stop, status, connected clients, announcements and the log.
    public class ServerForm : Form
    {
        private readonly HubServer server = new HubServer();
        private readonly Timer refreshTimer = new Timer();      // keeps the message counters fresh

        private Label lblPort;
        private TextBox txtPort;
        private CheckBox chkLan;
        private Button btnStart;
        private Button btnStop;
        private Label lblStatus;
        private Label lblClients;
        private ListView lvClients;
        private Button btnDisconnect;
        private Label lblAnnounce;
        private TextBox txtAnnounce;
        private Button btnAnnounce;
        private Label lblLog;
        private ListBox lstLog;

        public ServerForm()
        {
            BuildControls();

            // These events come from background threads: the handlers use UiThread.Post
            server.LogMessage += OnLogMessage;
            server.ClientsChanged += OnClientsChanged;

            refreshTimer.Interval = 1000;
            refreshTimer.Tick += delegate { RefreshClients(); };
            refreshTimer.Start();

            UpdateButtons();
            SetStatus("Stopped", SystemColors.ControlText);
        }

        private void BuildControls()
        {
            Text = "EduQuiz Live Hub (server)";
            ClientSize = new Size(900, 660);
            MinimumSize = new Size(760, 560);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5F);
            FormClosing += ServerForm_FormClosing;

            lblPort = new Label();
            lblPort.Text = "Port:";
            lblPort.AutoSize = true;
            lblPort.Location = new Point(16, 18);

            txtPort = new TextBox();
            txtPort.Text = Protocol.DefaultPort.ToString();
            txtPort.Location = new Point(60, 14);
            txtPort.Size = new Size(70, 27);

            chkLan = new CheckBox();
            chkLan.Text = "Allow other computers (LAN)";
            chkLan.AutoSize = true;
            chkLan.Location = new Point(150, 16);

            btnStart = new Button();
            btnStart.Text = "Start server";
            btnStart.Location = new Point(400, 10);
            btnStart.Size = new Size(110, 34);
            btnStart.Click += btnStart_Click;

            btnStop = new Button();
            btnStop.Text = "Stop server";
            btnStop.Location = new Point(520, 10);
            btnStop.Size = new Size(110, 34);
            btnStop.Click += btnStop_Click;

            lblStatus = new Label();
            lblStatus.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblStatus.Location = new Point(16, 54);
            lblStatus.Size = new Size(868, 24);
            lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            lblClients = new Label();
            lblClients.Text = "Connected clients";
            lblClients.AutoSize = true;
            lblClients.Location = new Point(16, 88);

            lvClients = new ListView();
            lvClients.View = View.Details;
            lvClients.FullRowSelect = true;
            lvClients.GridLines = true;
            lvClients.MultiSelect = false;
            lvClients.HideSelection = false;
            lvClients.Location = new Point(16, 110);
            lvClients.Size = new Size(868, 200);
            lvClients.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lvClients.Columns.Add("User", 110);
            lvClients.Columns.Add("Role", 80);
            lvClients.Columns.Add("Full name", 170);
            lvClients.Columns.Add("Endpoint", 150);
            lvClients.Columns.Add("Connected since", 120);
            lvClients.Columns.Add("In", 60);
            lvClients.Columns.Add("Out", 60);

            btnDisconnect = new Button();
            btnDisconnect.Text = "Disconnect selected";
            btnDisconnect.Location = new Point(16, 318);
            btnDisconnect.Size = new Size(180, 32);
            btnDisconnect.Click += btnDisconnect_Click;

            lblAnnounce = new Label();
            lblAnnounce.Text = "Announcement to everyone";
            lblAnnounce.AutoSize = true;
            lblAnnounce.Location = new Point(16, 362);

            txtAnnounce = new TextBox();
            txtAnnounce.Location = new Point(16, 384);
            txtAnnounce.Size = new Size(700, 27);
            txtAnnounce.MaxLength = 200;
            txtAnnounce.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            btnAnnounce = new Button();
            btnAnnounce.Text = "Send to everyone";
            btnAnnounce.Location = new Point(726, 381);
            btnAnnounce.Size = new Size(158, 32);
            btnAnnounce.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAnnounce.Click += btnAnnounce_Click;

            lblLog = new Label();
            lblLog.Text = "Log";
            lblLog.AutoSize = true;
            lblLog.Location = new Point(16, 424);

            lstLog = new ListBox();
            lstLog.Location = new Point(16, 446);
            lstLog.Size = new Size(868, 194);
            lstLog.HorizontalScrollbar = true;
            lstLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            Controls.AddRange(new Control[]
            {
                lblPort, txtPort, chkLan, btnStart, btnStop, lblStatus, lblClients, lvClients,
                btnDisconnect, lblAnnounce, txtAnnounce, btnAnnounce, lblLog, lstLog
            });
        }

        // ---------- buttons ----------

        private void btnStart_Click(object sender, EventArgs e)
        {
            int port;

            if (!int.TryParse(txtPort.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                MessageBox.Show(this, "The port must be a whole number from 1 to 65535.", "Live Hub",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                server.Start(port, chkLan.Checked);
                SetStatus("Running - listening on " + server.ListeningOn, Color.ForestGreen);
            }
            catch (SocketException ex)
            {
                SetStatus("Could not start - " + NetErrors.FriendlyMessage(ex), Color.Firebrick);
            }
            catch (Exception ex)
            {
                SetStatus("Could not start - " + ex.Message, Color.Firebrick);
            }

            UpdateButtons();
        }

        private async void btnStop_Click(object sender, EventArgs e)
        {
            btnStop.Enabled = false;

            try
            {
                await server.StopAsync();
                SetStatus("Stopped", SystemColors.ControlText);
            }
            catch (Exception ex)
            {
                SetStatus("Stop problem - " + NetErrors.FriendlyMessage(ex), Color.Firebrick);
            }

            UpdateButtons();
            RefreshClients();
        }

        private async void btnDisconnect_Click(object sender, EventArgs e)
        {
            if (lvClients.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, "Select a client in the list first.", "Live Hub",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int id = (int)lvClients.SelectedItems[0].Tag;

            try
            {
                await server.DisconnectAsync(id);
            }
            catch (Exception ex)
            {
                SetStatus("Disconnect problem - " + NetErrors.FriendlyMessage(ex), Color.Firebrick);
            }
        }

        private async void btnAnnounce_Click(object sender, EventArgs e)
        {
            string text = txtAnnounce.Text.Trim();

            if (text.Length == 0)
                return;

            if (!server.IsRunning)
            {
                MessageBox.Show(this, "Start the server first.", "Live Hub", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                int delivered = await server.AnnounceAsync(text);
                OnLogMessage(DateTime.Now.ToString("HH:mm:ss") + "  Announcement delivered to " + delivered + " client(s).");
                txtAnnounce.Clear();
            }
            catch (Exception ex)
            {
                SetStatus("Announcement problem - " + NetErrors.FriendlyMessage(ex), Color.Firebrick);
            }
        }

        // closing the window stops the server first (tells the clients, closes the connections)
        private void ServerForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            refreshTimer.Stop();

            if (server.IsRunning)
                server.StopAsync().GetAwaiter().GetResult();     // safe: HubServer never waits for the UI thread
        }

        // ---------- updates coming from the server (background threads) ----------

        private void OnLogMessage(string text)
        {
            UiThread.Post(this, delegate
            {
                lstLog.Items.Add(text);

                if (lstLog.Items.Count > 1000)
                    lstLog.Items.RemoveAt(0);

                lstLog.TopIndex = lstLog.Items.Count - 1;
            });
        }

        private void OnClientsChanged()
        {
            UiThread.Post(this, RefreshClients);
        }

        // ---------- helpers (UI thread only) ----------

        private void RefreshClients()
        {
            List<ClientInfo> clients = server.GetClients();

            int selectedId = -1;

            if (lvClients.SelectedItems.Count > 0)
                selectedId = (int)lvClients.SelectedItems[0].Tag;

            lvClients.BeginUpdate();
            lvClients.Items.Clear();

            foreach (ClientInfo c in clients)
            {
                ListViewItem item = new ListViewItem(c.Username != null ? c.Username : "(not introduced)");
                item.SubItems.Add(c.Role != null ? c.Role : "-");
                item.SubItems.Add(c.FullName != null ? c.FullName : "-");
                item.SubItems.Add(c.Endpoint);
                item.SubItems.Add(c.ConnectedAt.ToString("HH:mm:ss"));
                item.SubItems.Add(c.MessagesIn.ToString());
                item.SubItems.Add(c.MessagesOut.ToString());
                item.Tag = c.Id;
                item.Selected = (c.Id == selectedId);
                lvClients.Items.Add(item);
            }

            lvClients.EndUpdate();
            lblClients.Text = "Connected clients: " + clients.Count;
        }

        private void SetStatus(string text, Color color)
        {
            lblStatus.Text = "Status: " + text;
            lblStatus.ForeColor = color;
        }

        private void UpdateButtons()
        {
            btnStart.Enabled = !server.IsRunning;
            btnStop.Enabled = server.IsRunning;
            txtPort.Enabled = !server.IsRunning;
            chkLan.Enabled = !server.IsRunning;
        }
    }
}
