using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace QuizSystem
{
    // The window of the background import: pick a CSV file, Start, watch the progress, Cancel if needed.
    public class ImportResultsForm : Form
    {
        private readonly string teacherFilter;          // null = admin (every teacher), otherwise one teacher
        private CancellationTokenSource cts;            // exists only while an import is running
        private bool importedSomething = false;

        private Label lblTitle;
        private Label lblHint;
        private TextBox txtFile;
        private ModernButton btnBrowse;
        private ModernButton btnStart;
        private ModernButton btnCancel;
        private ModernButton btnClose;
        private ProgressBar progressBar;
        private Label lblPercent;
        private Label lblStatus;
        private Label lblCounts;
        private Label lblSkippedTitle;
        private ListBox lstSkipped;

        // True when at least one row was saved, so the Results screen knows to refresh itself
        public bool ImportedAnything
        {
            get { return importedSomething; }
        }

        public ImportResultsForm(string teacherFilter)
        {
            this.teacherFilter = teacherFilter;
            BuildControls();
            SetStatus("Ready", Theme.TextMuted);
            ShowRunning(false);
        }

        private void BuildControls()
        {
            Text = "Import results";
            ClientSize = new Size(640, 520);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.Background;
            Font = Theme.BodyFont;
            FormClosing += ImportResultsForm_FormClosing;

            lblTitle = new Label();
            lblTitle.Text = "Import results from a CSV file";
            lblTitle.Font = Theme.HeadingFont;
            lblTitle.ForeColor = Theme.TextDark;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(20, 16);

            lblHint = new Label();
            lblHint.Text = "Columns: student, teacher, subject, score, total, passPercent, takenAt";
            lblHint.Font = Theme.SmallFont;
            lblHint.ForeColor = Theme.TextMuted;
            lblHint.AutoSize = true;
            lblHint.Location = new Point(20, 48);

            txtFile = new TextBox();
            txtFile.ReadOnly = true;
            txtFile.Location = new Point(20, 80);
            txtFile.Size = new Size(480, 28);

            btnBrowse = new ModernButton();
            btnBrowse.Text = "Browse...";
            btnBrowse.Kind = ButtonKind.Secondary;
            btnBrowse.Size = new Size(110, 34);
            btnBrowse.Location = new Point(510, 77);
            btnBrowse.Click += btnBrowse_Click;

            btnStart = new ModernButton();
            btnStart.Text = "Start import";
            btnStart.Size = new Size(150, 42);
            btnStart.Location = new Point(20, 124);
            btnStart.Click += btnStart_Click;

            btnCancel = new ModernButton();
            btnCancel.Text = "Cancel";
            btnCancel.Kind = ButtonKind.Danger;
            btnCancel.Size = new Size(120, 42);
            btnCancel.Location = new Point(180, 124);
            btnCancel.Click += btnCancel_Click;

            progressBar = new ProgressBar();
            progressBar.Minimum = 0;
            progressBar.Maximum = 100;
            progressBar.Location = new Point(20, 186);
            progressBar.Size = new Size(540, 24);

            lblPercent = new Label();
            lblPercent.Text = "0 %";
            lblPercent.Font = Theme.BodyBoldFont;
            lblPercent.AutoSize = false;
            lblPercent.TextAlign = ContentAlignment.MiddleRight;
            lblPercent.Location = new Point(566, 186);
            lblPercent.Size = new Size(54, 24);

            lblStatus = new Label();
            lblStatus.Font = Theme.BodyBoldFont;
            lblStatus.AutoSize = false;
            lblStatus.Location = new Point(20, 220);
            lblStatus.Size = new Size(600, 24);

            lblCounts = new Label();
            lblCounts.Text = "Imported: 0     Skipped: 0";
            lblCounts.ForeColor = Theme.TextMuted;
            lblCounts.AutoSize = false;
            lblCounts.Location = new Point(20, 246);
            lblCounts.Size = new Size(600, 24);

            lblSkippedTitle = new Label();
            lblSkippedTitle.Text = "Skipped lines (the first 100 are listed):";
            lblSkippedTitle.Font = Theme.SmallFont;
            lblSkippedTitle.ForeColor = Theme.TextMuted;
            lblSkippedTitle.AutoSize = true;
            lblSkippedTitle.Location = new Point(20, 282);

            lstSkipped = new ListBox();
            lstSkipped.Location = new Point(20, 304);
            lstSkipped.Size = new Size(600, 150);
            lstSkipped.HorizontalScrollbar = true;

            btnClose = new ModernButton();
            btnClose.Text = "Close";
            btnClose.Kind = ButtonKind.Secondary;
            btnClose.Size = new Size(120, 42);
            btnClose.Location = new Point(500, 466);
            btnClose.Click += btnClose_Click;

            Controls.AddRange(new Control[]
            {
                lblTitle, lblHint, txtFile, btnBrowse, btnStart, btnCancel, progressBar,
                lblPercent, lblStatus, lblCounts, lblSkippedTitle, lstSkipped, btnClose
            });
        }

        // ---------- buttons ----------

        private void btnBrowse_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose the results file";
                dialog.Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*";

                if (dialog.ShowDialog(this) == DialogResult.OK)
                    txtFile.Text = dialog.FileName;
            }
        }

        // async void is correct here: this is an event handler. Every exception is caught below.
        private async void btnStart_Click(object sender, EventArgs e)
        {
            string path = txtFile.Text.Trim();

            if (path.Length == 0 || !File.Exists(path))
            {
                MessageBox.Show(this, "Choose an existing CSV file first.", "Import results",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            cts = new CancellationTokenSource();            // a NEW source for every run
            CancellationToken token = cts.Token;
            string teacher = teacherFilter;

            lstSkipped.Items.Clear();
            progressBar.Value = 0;
            lblPercent.Text = "0 %";
            lblCounts.Text = "Imported: 0     Skipped: 0";
            ShowRunning(true);
            SetStatus("Processing - reading the file...", Theme.TextMuted);

            // created here, on the UI thread, so its callback also runs on the UI thread
            Progress<ImportProgress> progress = new Progress<ImportProgress>(OnProgress);

            // called from the worker thread, so it goes through UiThread.Post
            Action<string> onSkipped = text => UiThread.Post(this, () => lstSkipped.Items.Add(text));

            try
            {
                string[] lines = await Task.Run(() => File.ReadAllLines(path), token);

                ImportSummary summary = await Task.Run(
                    () => AppData.ImportResults(lines, teacher, progress, onSkipped, token), token);

                progressBar.Value = 100;
                lblPercent.Text = "100 %";
                lblCounts.Text = "Imported: " + summary.Imported + "     Skipped: " + summary.Skipped;
                importedSomething = summary.Imported > 0;
                SetStatus("Completed - " + summary.Imported + " results imported, " + summary.Skipped + " lines skipped.", Theme.Success);
            }
            catch (OperationCanceledException)
            {
                progressBar.Value = 0;
                lblPercent.Text = "0 %";
                SetStatus("Cancelled - nothing from this run was saved.", Theme.Warning);
            }
            catch (SqlException ex)
            {
                SetStatus("Failed - " + Db.FriendlyMessage(ex), Theme.Danger);
            }
            catch (IOException ex)
            {
                SetStatus("Failed - the file could not be read: " + ex.Message, Theme.Danger);
            }
            catch (UnauthorizedAccessException ex)
            {
                SetStatus("Failed - the file is not accessible: " + ex.Message, Theme.Danger);
            }
            catch (Exception ex)
            {
                SetStatus("Failed - " + ex.Message, Theme.Danger);
            }
            finally
            {
                if (cts != null)
                {
                    cts.Dispose();
                    cts = null;
                }

                if (!IsDisposed)
                    ShowRunning(false);                     // always give the buttons back
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            if (cts != null)
            {
                cts.Cancel();                               // only a signal: the worker stops at its next line
                btnCancel.Enabled = false;
                SetStatus("Cancelling...", Theme.Warning);
            }
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            Close();
        }

        // closing the window while an import runs asks it to stop first
        private void ImportResultsForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (cts != null)
                cts.Cancel();
        }

        // ---------- helpers ----------

        // runs on the UI thread (Progress<T> takes care of that)
        private void OnProgress(ImportProgress p)
        {
            progressBar.Value = p.Percent;
            lblPercent.Text = p.Percent + " %";
            lblCounts.Text = "Imported: " + p.Imported + "     Skipped: " + p.Skipped;
            SetStatus("In Progress - line " + p.LinesDone + " of " + p.LinesTotal, Theme.Primary);
        }

        private void SetStatus(string text, Color color)
        {
            lblStatus.Text = "Status: " + text;
            lblStatus.ForeColor = color;
        }

        private void ShowRunning(bool running)
        {
            btnStart.Enabled = !running;
            btnBrowse.Enabled = !running;
            btnClose.Enabled = !running;
            btnCancel.Enabled = running;
        }
    }
}