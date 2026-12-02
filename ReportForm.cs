using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // Reports screen: the answer of a GROUP BY query shown in a DataGridView.
    //   admin   : new ReportForm(null)        -> every result, plus the "By teacher" report
    //   teacher : new ReportForm("username")  -> only the results of that teacher's quizzes
    public class ReportForm : Form
    {
        private const string BySubject = "Per subject";
        private const string ByStudent = "Per student";
        private const string ByTeacher = "Per teacher";

        private readonly string teacher;          // null = admin view

        private ComboBox cmbReport;
        private NumericUpDown nudMin;
        private Label lblMin;
        private DataGridView grid;
        private Label lblSummary;
        private Label lblNote;

        public ReportForm(string teacherUsername)
        {
            teacher = teacherUsername;
            BuildForm();
            this.Load += ReportForm_Load;
        }

        // ---------- building the window (all in code) ----------

        private void BuildForm()
        {
            this.Text = "Reports";
            this.Icon = Theme.AppIcon;
            this.ClientSize = new Size(900, 560);
            this.MinimumSize = new Size(760, 440);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Theme.Background;
            this.Font = Theme.BodyFont;
            this.KeyPreview = true;
            this.KeyDown += ReportForm_KeyDown;

            // ----- toolbar -----
            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 60;
            toolbar.BackColor = Theme.Background;

            Label lblReport = new Label();
            lblReport.Text = "Report";
            lblReport.ForeColor = Theme.TextMuted;
            lblReport.AutoSize = true;
            lblReport.Location = new Point(24, 21);
            toolbar.Controls.Add(lblReport);

            cmbReport = new ComboBox();
            cmbReport.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbReport.Font = Theme.BodyFont;
            cmbReport.SetBounds(84, 17, 170, 28);
            cmbReport.Items.Add(BySubject);
            cmbReport.Items.Add(ByStudent);

            if (teacher == null)
                cmbReport.Items.Add(ByTeacher);         // only the admin sees every teacher

            cmbReport.SelectedIndex = 0;
            cmbReport.SelectedIndexChanged += Reload;
            toolbar.Controls.Add(cmbReport);

            lblMin = new Label();
            lblMin.Text = "Min. attempts";
            lblMin.ForeColor = Theme.TextMuted;
            lblMin.AutoSize = true;
            lblMin.Location = new Point(280, 21);
            toolbar.Controls.Add(lblMin);

            nudMin = new NumericUpDown();
            nudMin.Minimum = 1;
            nudMin.Maximum = 50;
            nudMin.Value = 1;
            nudMin.Font = Theme.BodyFont;
            nudMin.SetBounds(380, 17, 70, 28);
            nudMin.ValueChanged += Reload;
            toolbar.Controls.Add(nudMin);

            ModernButton btnRefresh = new ModernButton();
            btnRefresh.Text = "Refresh";
            btnRefresh.Kind = ButtonKind.Secondary;
            btnRefresh.Size = new Size(110, 38);
            btnRefresh.Location = new Point(470, 11);
            btnRefresh.Click += Reload;
            toolbar.Controls.Add(btnRefresh);

            ModernButton btnClose = new ModernButton();
            btnClose.Text = "Close";
            btnClose.Size = new Size(100, 38);
            btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClose.Location = new Point(this.ClientSize.Width - 124, 11);
            btnClose.Click += delegate { this.Close(); };
            toolbar.Controls.Add(btnClose);

            // ----- bottom: totals and a note -----
            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 70;
            bottom.BackColor = Color.White;
            bottom.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen line = new Pen(Theme.Border))
                    e.Graphics.DrawLine(line, 0, 0, bottom.Width, 0);
            };

            lblSummary = new Label();
            lblSummary.AutoSize = false;
            lblSummary.Font = Theme.BodyBoldFont;
            lblSummary.ForeColor = Theme.TextDark;
            lblSummary.SetBounds(24, 8, 852, 28);
            lblSummary.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblSummary.TextAlign = ContentAlignment.MiddleLeft;
            bottom.Controls.Add(lblSummary);

            lblNote = new Label();
            lblNote.AutoSize = false;
            lblNote.Font = Theme.SmallFont;
            lblNote.ForeColor = Theme.TextMuted;
            lblNote.SetBounds(24, 36, 852, 26);
            lblNote.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblNote.TextAlign = ContentAlignment.MiddleLeft;
            bottom.Controls.Add(lblNote);

            // ----- grid -----
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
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

            // the grid first, then the bars (docking order: the last added is docked first)
            this.Controls.Add(grid);
            this.Controls.Add(bottom);
            this.Controls.Add(toolbar);
        }

        // ---------- loading ----------

        private void ReportForm_Load(object sender, EventArgs e)
        {
            LoadReport();
        }

        private void Reload(object sender, EventArgs e)
        {
            LoadReport();
        }

        private void ReportForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
                this.Close();
        }

        private string SelectedKind()
        {
            string name = Convert.ToString(cmbReport.SelectedItem);

            if (name == ByStudent)
                return AppData.ReportByStudent;

            if (name == ByTeacher)
                return AppData.ReportByTeacher;

            return AppData.ReportBySubject;
        }

        private void LoadReport()
        {
            string kind = SelectedKind();

            // the "minimum attempts" filter only exists for the student report
            lblMin.Visible = (kind == AppData.ReportByStudent);
            nudMin.Visible = (kind == AppData.ReportByStudent);

            DataTable table;

            try
            {
                table = AppData.GetReport(kind, teacher, (int)nudMin.Value);
            }
            catch (SqlException ex)
            {
                MessageBox.Show(Db.FriendlyMessage(ex), "Reports",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            grid.DataSource = table;            // the grid makes one column per column of the query
            FormatColumns();
            ShowSummary(table.Rows.Count, kind);
        }

        // Percent columns get a "%" sign; a NULL (no results) is shown as a dash.
        private void FormatColumns()
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                column.SortMode = DataGridViewColumnSortMode.Automatic;

                if (column.HeaderText.EndsWith("%"))
                {
                    column.DefaultCellStyle.Format = "0.0\"%\"";
                    column.DefaultCellStyle.NullValue = "-";
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                else if (column.ValueType == typeof(int))
                {
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
            }
        }

        // The totals come from two other SQL queries (ExecuteScalar), not from the grid.
        private void ShowSummary(int rows, string kind)
        {
            try
            {
                int attempts = AppData.CountResults(teacher, null);
                double? average = AppData.AverageResultPercent(teacher);

                string averageText = (average == null) ? "no results yet" : average.Value.ToString("F1") + "%";

                lblSummary.Text = "All results: " + attempts + " attempts, average " + averageText +
                                  "      |      " + rows + (rows == 1 ? " row" : " rows") + " in this report";
            }
            catch (SqlException ex)
            {
                lblSummary.Text = Db.FriendlyMessage(ex);
            }

            if (kind == AppData.ReportByStudent)
                lblNote.Text = "GROUP BY student, HAVING at least " + nudMin.Value + " attempt(s). Click a header to sort.";
            else if (kind == AppData.ReportByTeacher)
                lblNote.Text = "LEFT JOIN: a teacher without results is listed too (average shown as -). Click a header to sort.";
            else
                lblNote.Text = "GROUP BY subject: COUNT, AVG, SUM, MAX and MIN calculated by SQL Server. Click a header to sort.";
        }
    }
}
