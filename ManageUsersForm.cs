using System;
using System.Data;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Admin screen: every user of the database in a DataGridView.
    //
    //   SQL Server --SqlDataAdapter.Fill--> DataSet/DataTable --BindingSource--> DataGridView + text boxes
    //
    // The DataSet is a copy of the rows kept in memory ("disconnected"). The user edits the copy,
    // then SqlDataAdapter.Update sends only the changed rows back to SQL Server.
    public class ManageUsersForm : Form
    {
        private const string AllRoles = "All roles";

        private readonly DataSet dataSet = new DataSet("EduQuiz");
        private readonly BindingSource binding = new BindingSource();
        private bool bound = false;

        private DataGridView grid;
        private TextBox txtSearch;
        private ComboBox cmbRole;
        private Label lblCount;

        private Label lblUsername;
        private Label lblRole;
        private Label lblCreated;
        private Label lblLastLogin;
        private TextBox txtFullName;
        private TextBox txtEmail;
        private ModernButton btnSave;
        private ModernButton btnDelete;
        private ModernButton btnRefresh;
        private ModernButton btnDemo;
        private Label lblMessage;

        public ManageUsersForm()
        {
            BuildForm();
            this.Load += ManageUsersForm_Load;
        }

        // ---------- building the window (all in code, no Designer) ----------

        private void BuildForm()
        {
            this.Text = "Manage users";
            this.Icon = Theme.AppIcon;
            this.ClientSize = new Size(1060, 660);
            this.MinimumSize = new Size(900, 600);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Theme.Background;
            this.Font = Theme.BodyFont;

            // ----- grid (fills the middle) -----
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.AutoGenerateColumns = false;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.RowHeadersVisible = false;
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Theme.Border;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Navy;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.BodyBoldFont;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Navy;
            grid.ColumnHeadersHeight = 38;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.RowTemplate.Height = 34;
            grid.DefaultCellStyle.Font = Theme.BodyFont;
            grid.DefaultCellStyle.ForeColor = Theme.TextDark;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(224, 231, 255);
            grid.DefaultCellStyle.SelectionForeColor = Theme.TextDark;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            AddColumn("Username", "Username", 14, null);
            AddColumn("FullName", "Full name", 24, null);
            AddColumn("Email", "Email", 26, null);
            AddColumn("Role", "Role", 10, null);
            AddColumn("CreatedAt", "Created", 13, "dd MMM yyyy");
            AddColumn("LastLoginAt", "Last login", 16, "dd MMM yyyy HH:mm");

            // a NULL LastLoginAt (never signed in) is shown as the word "never"
            grid.Columns["LastLoginAt"].DefaultCellStyle.NullValue = "never";

            // ----- editor (bottom) -----
            Panel editor = new Panel();
            editor.Dock = DockStyle.Bottom;
            editor.Height = 196;
            editor.BackColor = Color.White;
            editor.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen line = new Pen(Theme.Border))
                    e.Graphics.DrawLine(line, 0, 0, editor.Width, 0);
            };

            AddCaption(editor, "Username", 24, 18);
            lblUsername = AddValue(editor, 120, 18, 200);
            AddCaption(editor, "Role", 340, 18);
            lblRole = AddValue(editor, 420, 18, 160);

            AddCaption(editor, "Created", 24, 48);
            lblCreated = AddValue(editor, 120, 48, 200);
            AddCaption(editor, "Last login", 340, 48);
            lblLastLogin = AddValue(editor, 420, 48, 200);

            AddCaption(editor, "Full name", 24, 92);
            txtFullName = new TextBox();
            txtFullName.SetBounds(120, 88, 300, 28);
            txtFullName.MaxLength = 100;
            txtFullName.Font = Theme.BodyFont;
            editor.Controls.Add(txtFullName);

            AddCaption(editor, "Email", 440, 92);
            txtEmail = new TextBox();
            txtEmail.SetBounds(500, 88, 330, 28);
            txtEmail.MaxLength = 100;
            txtEmail.Font = Theme.BodyFont;
            editor.Controls.Add(txtEmail);

            btnSave = new ModernButton();
            btnSave.Text = "Save changes";
            btnSave.Size = new Size(160, 42);
            btnSave.Location = new Point(24, 136);
            btnSave.Click += btnSave_Click;
            editor.Controls.Add(btnSave);

            btnDelete = new ModernButton();
            btnDelete.Text = "Delete user";
            btnDelete.Kind = ButtonKind.Danger;
            btnDelete.Size = new Size(160, 42);
            btnDelete.Location = new Point(196, 136);
            btnDelete.Click += btnDelete_Click;
            editor.Controls.Add(btnDelete);

            lblMessage = new Label();
            lblMessage.AutoSize = false;
            lblMessage.SetBounds(376, 136, 640, 42);
            lblMessage.TextAlign = ContentAlignment.MiddleLeft;
            lblMessage.Font = Theme.BodyBoldFont;
            editor.Controls.Add(lblMessage);

            // ----- toolbar (search, role filter, refresh) -----
            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 60;
            toolbar.BackColor = Theme.Background;

            Label lblSearch = new Label();
            lblSearch.Text = "Search";
            lblSearch.ForeColor = Theme.TextMuted;
            lblSearch.AutoSize = true;
            lblSearch.Location = new Point(24, 21);
            toolbar.Controls.Add(lblSearch);

            txtSearch = new TextBox();
            txtSearch.SetBounds(84, 17, 280, 28);
            txtSearch.Font = Theme.BodyFont;
            txtSearch.TextChanged += txtSearch_TextChanged;
            toolbar.Controls.Add(txtSearch);

            cmbRole = new ComboBox();
            cmbRole.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRole.Font = Theme.BodyFont;
            cmbRole.SetBounds(384, 17, 160, 28);
            cmbRole.Items.AddRange(new object[] { AllRoles, "Admin", "Teacher", "Student" });
            cmbRole.SelectedIndex = 0;
            cmbRole.SelectedIndexChanged += cmbRole_SelectedIndexChanged;
            toolbar.Controls.Add(cmbRole);

            btnRefresh = new ModernButton();
            btnRefresh.Text = "Refresh";
            btnRefresh.Kind = ButtonKind.Secondary;
            btnRefresh.Size = new Size(110, 38);
            btnRefresh.Location = new Point(564, 11);
            btnRefresh.Click += btnRefresh_Click;
            toolbar.Controls.Add(btnRefresh);

            btnDemo = new ModernButton();
            btnDemo.Text = "Transaction demo";
            btnDemo.Kind = ButtonKind.Secondary;
            btnDemo.Size = new Size(160, 38);
            btnDemo.Location = new Point(684, 11);
            btnDemo.Click += btnDemo_Click;
            toolbar.Controls.Add(btnDemo);

            lblCount = new Label();
            lblCount.AutoSize = false;
            lblCount.TextAlign = ContentAlignment.MiddleRight;
            lblCount.ForeColor = Theme.TextMuted;
            lblCount.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblCount.SetBounds(852, 17, 184, 28);
            toolbar.Controls.Add(lblCount);

            // ----- header (top) -----
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 78;
            header.BackColor = Color.White;

            Label title = new Label();
            title.Text = "Manage users";
            title.Font = Theme.TitleFont;
            title.ForeColor = Theme.TextDark;
            title.AutoSize = true;
            title.Location = new Point(22, 8);
            header.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "Select a user in the table, change the name or email below, then Save. Data comes from SQL Server.";
            sub.Font = Theme.SmallFont;
            sub.ForeColor = Theme.TextMuted;
            sub.AutoSize = true;
            sub.Location = new Point(26, 50);
            header.Controls.Add(sub);

            // Docking: the control added FIRST (the grid, Fill) gets what is left over;
            // the ones added later are placed at the edges.
            this.Controls.Add(grid);
            this.Controls.Add(editor);
            this.Controls.Add(toolbar);
            this.Controls.Add(header);
        }

        private void AddColumn(string property, string header, float weight, string format)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.Name = property;
            column.DataPropertyName = property;       // the DataTable column this grid column shows
            column.HeaderText = header;
            column.FillWeight = weight;
            column.SortMode = DataGridViewColumnSortMode.Automatic;

            if (format != null)
                column.DefaultCellStyle.Format = format;

            grid.Columns.Add(column);
        }

        private void AddCaption(Panel parent, string text, int x, int y)
        {
            Label caption = new Label();
            caption.Text = text;
            caption.ForeColor = Theme.TextMuted;
            caption.AutoSize = true;
            caption.Location = new Point(x, y);
            parent.Controls.Add(caption);
        }

        private Label AddValue(Panel parent, int x, int y, int width)
        {
            Label value = new Label();
            value.AutoSize = false;
            value.SetBounds(x, y, width, 24);
            value.Font = Theme.BodyBoldFont;
            value.ForeColor = Theme.TextDark;
            parent.Controls.Add(value);
            return value;
        }

        // ---------- loading (SELECT -> DataSet) ----------

        private void ManageUsersForm_Load(object sender, EventArgs e)
        {
            LoadUsers(null);
        }

        private string RoleFilter()
        {
            if (cmbRole.SelectedIndex <= 0)
                return null;

            return cmbRole.SelectedItem.ToString();
        }

        // Fills the DataSet from the database using the current search text and role filter.
        // keepUsername = the row to select again afterwards (null = none).
        private void LoadUsers(string keepUsername)
        {
            int total;

            try
            {
                using (SqlConnection con = Db.CreateConnection())
                using (SqlDataAdapter adapter = AppData.CreateUserAdapter(con, txtSearch.Text.Trim(), RoleFilter()))
                {
                    DataTable old = dataSet.Tables["Users"];

                    if (old != null)
                        old.Clear();                   // throw away the old copy of the rows

                    adapter.Fill(dataSet, "Users");    // opens the connection, runs the SELECT, closes it
                }

                total = AppData.CountUsers();
            }
            catch (SqlException ex)
            {
                ShowMessage(Db.FriendlyMessage(ex), true);
                return;
            }

            if (!bound)
                BindControls();

            int shown = dataSet.Tables["Users"].Rows.Count;
            lblCount.Text = "Showing " + shown + " of " + total + " users";

            if (keepUsername != null)
            {
                int position = binding.Find("Username", keepUsername);

                if (position >= 0)
                    binding.Position = position;
            }

            btnSave.Enabled = (shown > 0);
            btnDelete.Enabled = (shown > 0);
        }

        // Done once, after the first successful Fill (the table must exist before it can be bound).
        private void BindControls()
        {
            binding.DataSource = dataSet;
            binding.DataMember = "Users";
            grid.DataSource = binding;

            // data binding: these controls always show the CURRENT row of the binding source
            lblUsername.DataBindings.Add("Text", binding, "Username");
            lblRole.DataBindings.Add("Text", binding, "Role");

            Binding created = new Binding("Text", binding, "CreatedAt", true);
            created.FormatString = "dd MMM yyyy HH:mm";
            lblCreated.DataBindings.Add(created);

            Binding last = new Binding("Text", binding, "LastLoginAt", true);
            last.FormatString = "dd MMM yyyy HH:mm";
            last.NullValue = "never signed in";          // the database value NULL
            lblLastLogin.DataBindings.Add(last);

            // two-way: typing in the text box changes the DataRow at once
            txtFullName.DataBindings.Add("Text", binding, "FullName", true, DataSourceUpdateMode.OnPropertyChanged);
            txtEmail.DataBindings.Add("Text", binding, "Email", true, DataSourceUpdateMode.OnPropertyChanged);

            bound = true;
        }

        // ---------- search and filter (run again in SQL: WHERE ... LIKE, WHERE Role = ...) ----------

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadUsers(null);
        }

        private void cmbRole_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadUsers(null);
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            DataRowView current = binding.Current as DataRowView;
            string keep = null;

            if (current != null)
                keep = Convert.ToString(current["Username"]);

            LoadUsers(keep);
            ShowMessage("Refreshed from the database.", false);
        }

        // ---------- UPDATE ----------

        // null = fine, otherwise the sentence that explains what is wrong
        private static string Problem(string fullName, string email)
        {
            if (fullName.Length < 3)
                return "Full name must have at least 3 characters.";

            if (fullName.Length > 100)
                return "Full name is too long (100 characters at most).";

            if (email.Length > 100)
                return "The email is too long (100 characters at most).";

            if (!Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                return "Please enter a valid email address.";

            return null;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            DataRowView current = binding.Current as DataRowView;

            if (current == null)
            {
                ShowMessage("Select a user in the table first.", true);
                return;
            }

            string username = Convert.ToString(current["Username"]);

            // 1. check what is typed
            string problem = Problem(txtFullName.Text.Trim(), txtEmail.Text.Trim());

            if (problem != null)
            {
                ShowMessage(problem, true);
                return;
            }

            // 2. write the typed text into the DataRow (still only in memory)
            txtFullName.Text = txtFullName.Text.Trim();
            txtEmail.Text = txtEmail.Text.Trim();
            binding.EndEdit();

            if (!dataSet.HasChanges())
            {
                ShowMessage("Nothing to save: no value was changed.", false);
                return;
            }

            // 3. every row that was edited must be valid before anything is sent
            foreach (DataRow row in dataSet.Tables["Users"].Rows)
            {
                if (row.RowState != DataRowState.Modified)
                    continue;

                string rowProblem = Problem(Convert.ToString(row["FullName"]).Trim(),
                                            Convert.ToString(row["Email"]).Trim());

                if (rowProblem != null)
                {
                    dataSet.RejectChanges();
                    ShowMessage("User \"" + row["Username"] + "\": " + rowProblem + " Changes undone.", true);
                    return;
                }
            }

            // 4. send the changed rows to SQL Server  (UPDATE ... WHERE Username = @username)
            try
            {
                using (SqlConnection con = Db.CreateConnection())
                using (SqlDataAdapter adapter = AppData.CreateUserAdapter(con, "", null))
                {
                    adapter.Update(dataSet, "Users");
                }
            }
            catch (DBConcurrencyException)
            {
                // the UPDATE changed 0 rows: somebody deleted this user in the meantime
                dataSet.RejectChanges();
                LoadUsers(null);
                ShowMessage("That user no longer exists. The list was refreshed.", true);
                return;
            }
            catch (SqlException ex)
            {
                dataSet.RejectChanges();              // forget the edit, show the old values again
                ShowMessage(Db.FriendlyMessage(ex), true);
                return;
            }

            AppData.ClearNameCache();

            // 5. refresh: read the rows again from the database
            LoadUsers(username);
            ShowMessage("User \"" + username + "\" updated.", false);
        }

        // ---------- DELETE (one transaction) ----------

        private void btnDelete_Click(object sender, EventArgs e)
        {
            DataRowView current = binding.Current as DataRowView;

            if (current == null)
            {
                ShowMessage("Select a user in the table first.", true);
                return;
            }

            string username = Convert.ToString(current["Username"]);

            if (Convert.ToString(current["Role"]) == "Admin")
            {
                ShowMessage("Admin accounts cannot be deleted.", true);
                return;
            }

            string records;

            try
            {
                records = AppData.DescribeUserRecords(username);
            }
            catch (SqlException ex)
            {
                ShowMessage(Db.FriendlyMessage(ex), true);
                return;
            }

            DialogResult answer = MessageBox.Show(
                "Delete the user \"" + username + "\"?\n\n" +
                "This also deletes everything linked to this user:\n" + records + "\n\n" +
                "It all happens in ONE transaction: everything is deleted, or nothing is.\n" +
                "This cannot be undone.",
                "Delete user", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (answer != DialogResult.Yes)
                return;

            bool deleted;

            try
            {
                deleted = AppData.DeleteUser(username);      // Begin ... Commit (or Rollback on error)
            }
            catch (InvalidOperationException ex)
            {
                ShowMessage(ex.Message, true);
                return;
            }
            catch (SqlException ex)
            {
                ShowMessage(Db.FriendlyMessage(ex) + " Nothing was deleted.", true);
                return;
            }

            LoadUsers(null);

            if (deleted)
                ShowMessage("User \"" + username + "\" and all linked records deleted.", false);
            else
                ShowMessage("That user was already deleted. The list was refreshed.", true);
        }

        // ---------- TRANSACTION DEMO ----------

        private void btnDemo_Click(object sender, EventArgs e)
        {
            string report;

            try
            {
                report = AppData.RunTransactionDemo();
            }
            catch (SqlException ex)
            {
                ShowMessage(Db.FriendlyMessage(ex), true);
                return;
            }

            LoadUsers(null);
            MessageBox.Show(report, "Transaction demo: Commit and Rollback",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            ShowMessage("Demo finished. The users demo_commit_1 and demo_commit_2 were saved.", false);
        }

        // ---------- small helper ----------

        private void ShowMessage(string text, bool error)
        {
            lblMessage.Text = text;

            if (error)
                lblMessage.ForeColor = Theme.Danger;
            else
                lblMessage.ForeColor = Theme.Success;
        }
    }
}
