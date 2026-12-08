using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    public partial class LoginForm : Form
    {
        public LoginForm()
        {
            InitializeComponent();
            this.ClientSize = new Size(900, 540);
            lnkSignUp.Click += lnkSignUp_Click;
            this.Icon = Theme.AppIcon;
        }

        private void LoginForm_Load(object sender, EventArgs e)
        {
            lblError.Text = "";
            ShowDatabaseStatus();
            txtUsername.Focus();
        }

        // Proves the database connection as soon as the app opens (Db.TestConnection runs a real query).
        private void ShowDatabaseStatus()
        {
            string message;
            bool connected = Db.TestConnection(out message);

            Label status = new Label();
            status.AutoSize = false;
            status.SetBounds(36, pnlBrand.Height - 52, 340, 40);
            status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            status.BackColor = Color.Transparent;
            status.Font = Theme.SmallFont;
            status.TextAlign = ContentAlignment.BottomLeft;

            if (connected)
            {
                status.ForeColor = Color.FromArgb(187, 247, 208);
                status.Text = "\u25CF " + message;
            }
            else
            {
                status.ForeColor = Color.FromArgb(254, 202, 202);
                status.Text = "\u25CB " + message;
            }

            pnlBrand.Controls.Add(status);
            status.BringToFront();
        }

        private void pnlBrand_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush soft = new SolidBrush(Color.FromArgb(35, 255, 255, 255)))
            {
                e.Graphics.FillEllipse(soft, -80, 380, 300, 300);
                e.Graphics.FillEllipse(soft, 230, -90, 240, 240);
            }
        }

        private void chkShowPassword_CheckedChanged(object sender, EventArgs e)
        {
            txtPassword.UseSystemPasswordChar = !chkShowPassword.Checked;
        }

        private void btnLogin_Click(object sender, EventArgs e)
        {
            lblError.ForeColor = Theme.Danger;
            lblError.Text = "";
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (username == "" || password == "")
            {
                lblError.Text = "Please enter your username and password.";

                if (username == "")
                    txtUsername.Focus();
                else
                    txtPassword.Focus();

                return;
            }

            UserAccount account = null;

            try
            {
                account = AppData.FindUser(username);

                // the password is compared here in C# (SQL Server ignores upper/lower case)
                if (account != null && account.Password == password)
                    AppData.RecordLogin(account.Username);
            }
            catch (SqlException ex)
            {
                lblError.Text = Db.FriendlyMessage(ex);
                return;
            }

            if (account == null || account.Password != password)
            {
                lblError.Text = "Incorrect username or password.";
                txtPassword.Clear();
                txtPassword.Focus();
                return;
            }

            LiveLink.CurrentUser = account;
            if (account.Role == "Admin")
            {
                MainForm main = new MainForm(this);
                main.Show();
                this.Hide();
            }
            else if (account.Role == "Teacher")
            {
                TeacherForm dashboard = new TeacherForm(this, account);
                dashboard.Show();
                this.Hide();
            }
            else
            {
              
                StudentForm studentHome = new StudentForm(this, account);
                studentHome.Show();
                this.Hide();
            }
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show("Do you want to exit?", "Exit Confirmation",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
                Application.Exit();
        }
        private void lnkSignUp_Click(object sender, EventArgs e)
        {
            SignUpForm signUp = new SignUpForm(this);
            signUp.Show();
            this.Hide();
        }

        // Called by the Sign Up form after an account was created
        public void ShowAfterSignUp(string username)
        {
            ResetForNewLogin();
            txtUsername.Text = username;
            lblError.ForeColor = Theme.Success;
            lblError.Text = "Account created. Please sign in.";
            Show();
            txtPassword.Focus();
        }
        public void ResetForNewLogin()
        {
            txtUsername.Clear();
            txtPassword.Clear();
            chkShowPassword.Checked = false;
            lblError.Text = "";
            txtUsername.Focus();
        }
    }
}